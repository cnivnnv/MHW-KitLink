param([ValidateSet('gates','plugin','host','roundtrip','probe','smoke')][string]$Target='plugin',[switch]$Lite)
$ErrorActionPreference='Stop'
Set-Location (Split-Path -Parent $PSScriptRoot)
$dir=(New-Item -Force -ItemType Directory 'dev\stracker').FullName
$zig="$dir\compiler\zig-x86_64-windows-0.14.1\zig.exe"
if(!(Test-Path -LiteralPath $zig)){$zig=(Get-Command zig -CommandType Application | Select-Object -First 1).Source}
if($Lite){
    if($Target -notin 'plugin','probe'){throw 'Unsupported lite target'}
    $dir=Join-Path $dir 'lite'
}
$lib=Join-Path (Split-Path -Parent $zig) 'lib'
$env:ZIG_GLOBAL_CACHE_DIR="$dir\zig-cache"
$env:ZIG_LOCAL_CACHE_DIR="$dir\zig-local"
$env:TEMP=(New-Item -Type Directory -Force "$dir\temp").FullName
$env:TMP=$env:TEMP
function Invoke-ZigNative {
    & $zig @args
    if($LASTEXITCODE){ throw "Native build failed ($LASTEXITCODE)" }
}
$ccflags=@('-cc1','-triple','x86_64-unknown-windows-gnu','-emit-obj','-mms-bitfields','-fgnuc-version=4.2.1','-fms-extensions','-funwind-tables=2','-isystem',"$lib\include",'-isystem',"$lib\libc\include\any-windows-any",'-I',"$dir",'-D','__MSVCRT_VERSION__=0xE00','-D','_WIN32_WINNT=0x0a00','-D','__USE_MINGW_ANSI_STDIO=0','-ferror-limit','4','-O2','-Wall','-Wextra','-Werror','-x','c')
if($Lite){$ccflags+=@('-D','KITLINK_LITE=1')}
$imports=@{
    msvcrt='memcpy memset memcmp memmove strcmp strlen wcslen wcsrchr _wcsicmp wcsncmp wcscmp printf puts'
    kernel32='DisableThreadLibraryCalls CloseHandle GetModuleFileNameW GetModuleHandleW GetModuleHandleExW GetCurrentProcess GetCurrentProcessId GetCurrentThreadId GetTickCount64 CreateThread Sleep WaitForSingleObject CreateFileW GetFileSizeEx ReadFile WriteFile GetFileAttributesW GetLastError SetHandleInformation GetEnvironmentVariableW CreateDirectoryW CreatePipe CreateProcessW InitializeProcThreadAttributeList UpdateProcThreadAttribute DeleteProcThreadAttributeList HeapAlloc HeapFree GetProcessHeap VirtualQuery PeekNamedPipe GetExitCodeProcess MulDiv GetCurrentDirectoryW CreateMutexW GetProcAddress LoadLibraryW FreeLibrary GetSystemDirectoryW GetFileTime QueryFullProcessImageNameW GetProcessId GetStdHandle GetModuleHandleA GetFileInformationByHandle ReadProcessMemory CreateEventW SetEvent ResetEvent FlushFileBuffers LocalFree'
    user32='GetForegroundWindow GetWindowThreadProcessId GetWindow GetAsyncKeyState GetClientRect EnumWindows IsWindowVisible SetForegroundWindow ShowWindowAsync AllowSetForegroundWindow SetWindowsHookExW UnhookWindowsHookEx CallNextHookEx PostMessageW RegisterWindowMessageW IsWindow MessageBoxW RegisterClassW CreateWindowExW DestroyWindow DefWindowProcW PeekMessageW TranslateMessage DispatchMessageW PostQuitMessage GetMessageW SendMessageTimeoutW GetAncestor'
    bcrypt='BCryptOpenAlgorithmProvider BCryptHashData BCryptCreateHash BCryptFinishHash BCryptDestroyHash BCryptCloseAlgorithmProvider'
}
$libs=@()
foreach($dll in 'msvcrt','kernel32','bcrypt','user32'){
    $def="$dir\$dll.def"
    $content="LIBRARY $dll.dll" + [char]10 + 'EXPORTS' + [char]10 + ($imports[$dll].Split(' ') -join [char]10)
    if(!(Test-Path "$dir\$dll.lib") -or !(Test-Path $def) -or [IO.File]::ReadAllText($def) -cne $content){
        [IO.File]::WriteAllText($def,$content,[Text.Encoding]::ASCII)
        Invoke-ZigNative dlltool -m i386:x86-64 -d $def -l "$dir\$dll.lib"
    }
    $libs+="$dir\$dll.lib"
}
$source="stracker/tests/$Target.c"
$link=@('/nodefaultlib','/machine:x64','/timestamp:0','/nxcompat','/dynamicbase','/highentropyva','/opt:ref')
if($Target -eq 'plugin'){
    $source='stracker/native/plugin.c'
    $link+=@('/dll','/entry:DllMain',"/out:$dir\KitLink.Stracker.dll")
}else{$link+=@('/entry:test_entry','/subsystem:console',"/out:$dir\$Target.exe")}
Invoke-ZigNative @ccflags -o "$dir\$Target.obj" $source
Invoke-ZigNative lld-link @link "$dir\$Target.obj" @libs
