$ErrorActionPreference='Stop'
$target=Join-Path (Split-Path -Parent $PSScriptRoot) 'dev\ocr'
New-Item -Path $target -ItemType Directory -Force | Out-Null
$hashes=@{det="4d97c44a20d30a81aad087d6a396b08f786c4635742afc391f6621f5c6ae78ae";rec="5825fc7ebf84ae7a412be049820b4d86d77620f204a041697b0494669b1742c5"}
foreach($part in $hashes.Keys){
 $file=Join-Path $target "$part.onnx"
 if(!(Test-Path -LiteralPath $file)){
    Invoke-WebRequest -Uri "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv5/$part/ch_PP-OCRv5_$($part)_mobile.onnx" -OutFile $file
 }
 if((Get-FileHash -LiteralPath $file).Hash -ne $hashes[$part]){throw "Model checksum failed: $file"}
}
$licenses=@{PaddleOCR="3840c5c0c61c294264d2dd77b8777be6ddd90121ef4e0e64abcd22edea581d6e";RapidOCR="3e0af25fdd06aa9586ae97adb00ea927ebe5a3805ac77d2d3a81ce5f55693333"}
foreach($name in $licenses.Keys){
 $file=Join-Path $target "LICENSE-$name.txt"
 if(!(Test-Path -LiteralPath $file)){
    $owner=if($name -eq 'RapidOCR'){'RapidAI'}else{'PaddlePaddle'}
    Invoke-WebRequest -Uri "https://raw.githubusercontent.com/$owner/$name/main/LICENSE" -OutFile $file
 }
 if((Get-FileHash -LiteralPath $file).Hash -ne $licenses[$name]){throw "License checksum failed: $file"}
}
