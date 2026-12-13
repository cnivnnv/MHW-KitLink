#requires -Version 7.0
param([switch]$Test, [switch]$Package, [string]$NuGetSource)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$base = "$PWD\dev\stracker"
$env:DOTNET_ROOT = (Get-Item -LiteralPath (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source).DirectoryName
$env:DOTNET_CLI_HOME = "$PWD\dev\home"
if (!$env:NUGET_PACKAGES) { $env:NUGET_PACKAGES = "$PWD\dev\nuget" }
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
$env:UseSharedCompilation = 'false'
$env:MSBUILDDISABLENODEREUSE = '1'
$env:TEMP = (New-Item -ItemType Directory -Force "$base\temp").FullName
$env:TMP = $env:TEMP
$env:KITLINK_ISOLATED = $null
$env:KITLINK_TEST_LIBRARY_BASE = $null
$flags = @('-c','Release','-v:q','--disable-build-servers','-p:DebugType=None','-p:DebugSymbols=false',
    '-p:Deterministic=true','-p:IncludeSourceRevisionInInformationalVersion=false',
    '-p:EnableSourceControlManagerQueries=false',"-p:PathMap=$PWD=/_/kitlink/")
if ($NuGetSource) { $flags += "-p:RestoreSources=$NuGetSource" }
function Invoke-KitVerification {
    $exe = $args[0]
    $options = @($args | Select-Object -Skip 1)
    & $exe @options
    if ($LASTEXITCODE) { throw "Failed: $exe, code $LASTEXITCODE" }
}
$sdk = (& dotnet --version).Trim()
$compiler = Join-Path $env:DOTNET_ROOT "sdk\$sdk\Roslyn\bincore\csc.dll"
if (!(Test-Path -LiteralPath $compiler)) { throw 'Install the x64 .NET SDK and check PATH.' }
Invoke-KitVerification python -X utf8 tools\fetch_catalog.py
Invoke-KitVerification python -X utf8 tools\catalog.py
if ((Get-FileHash src\Catalog.tsv).Hash -ne '9c6d87d8b0292fada4bd23ddcab0b759cdf59d9ed6fbf965b54c4620b43b3fc5') {
    throw 'Unexpected catalog content'
}
& "$PWD\tools\Fetch-Ocr.ps1"
Invoke-KitVerification dotnet publish stracker\panel @flags -o "$base\app"
Invoke-KitVerification dotnet publish stracker\panel @flags '-p:SelfContained=false' -o "$base\lite\app"
Invoke-KitVerification python -X utf8 stracker\manifest.py
& "$PSScriptRoot\build-native.ps1" plugin -Lite
& "$PSScriptRoot\build-native.ps1" plugin
Invoke-KitVerification python -X utf8 stracker\manifest.py --checker
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms' | ForEach-Object { "/reference:$framework\$_.dll" }
Invoke-KitVerification dotnet $compiler /noconfig /nostdlib+ /nologo /target:winexe /langversion:5 /platform:x64 /optimize+ /deterministic+ /codepage:65001 @refs "/out:$base\KitLink-Check.exe" stracker\Check.cs src\SteamFolders.cs "$base\Manifest.cs"
if ($Test) {
    foreach ($target in 'gates','host','roundtrip','probe','smoke') { & "$PSScriptRoot\build-native.ps1" $target }
    Invoke-KitVerification python -X utf8 stracker\tests\check_install.py
    Invoke-KitVerification dotnet publish stracker\panel '-p:KitTest=true' @flags -o "$base\check"
    $render = (New-Item -ItemType Directory -Force "$base\ocr-check").FullName
    Push-Location $base
    try {
        Invoke-KitVerification .\gates.exe
        Invoke-KitVerification .\probe.exe
        & "$PSScriptRoot\build-native.ps1" probe -Lite
        Set-Location "$base\lite"
        Invoke-KitVerification .\probe.exe
        Set-Location "$base\check"
        Invoke-KitVerification ..\host.exe
        Set-Location $render
        Invoke-KitVerification dotnet ..\check\KitLink.Panel.dll --test-render example tutorial.png
        Invoke-KitVerification dotnet ..\check\KitLink.Panel.dll --test-render example tutorial-import.png
        Invoke-KitVerification dotnet ..\check\KitLink.Panel.dll --test-ocr $render
        Get-Content ocr.log | Where-Object { $_ -like '*PASS*' }
    } finally { Pop-Location }
}
if ($Package) { Invoke-KitVerification python -X utf8 stracker\release.py }
