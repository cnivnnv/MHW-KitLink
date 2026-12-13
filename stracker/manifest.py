"""Generate the plugin and diagnostic manifests from validated build inputs."""
from pathlib import Path
import hashlib,re,sys
root=Path(__file__).resolve().parents[1]
work=root/'dev'/'stracker'
app=work/'app'

def check(b):return hashlib.sha256(b).hexdigest()
def lite_files(full):
    # Keep the same panel, recognizer and OCR models. Only the host metadata differs.
    import json
    appdir=work/'lite'/'app'
    names=['KitLink.Panel.exe','KitLink.Panel.dll','KitLink.Panel.deps.json','KitLink.Panel.runtimeconfig.json',
           'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll',
           'ocr/rec.onnx','ocr/det.onnx','ocr/LICENSE-PaddleOCR.txt','ocr/LICENSE-RapidOCR.txt']
    data={key:(appdir/key).read_bytes() for key in sorted(names)}
    for name,content in data.items():
        if name.endswith('.json'):continue
        if content!=full[name]:raise ValueError('Unexpected lite file: '+name)
    options=json.loads(data['KitLink.Panel.runtimeconfig.json'])['runtimeOptions']
    if (options['tfm']!='net8.0' or 'includedFrameworks' in options or
        {f['name']:f['version'] for f in options['frameworks']}!=
        {'Microsoft.NETCore.App':'8.0.0','Microsoft.WindowsDesktop.App':'8.0.0'}):
        raise ValueError('Lite must use shared .NET 8 Desktop')
    deps=json.loads(data['KitLink.Panel.deps.json'])
    if deps['runtimeTarget']['name']!='.NETCoreApp,Version=v8.0/win-x64' or any(
            '.runtime.win-' in lib.lower() for lib in deps['libraries']):
        raise ValueError('Unexpected lite deployment')
    return data

def approved(lite=False):
    data={}
    for line in (root/'stracker/runtime.sha256').read_text('ascii').splitlines():
        h,rel=line.split('  ',1)
        if not re.fullmatch(r'[A-Za-z0-9_.-]+(?:/[A-Za-z0-9_.-]+)*',rel) or '..' in rel or rel in data:
            raise ValueError('Invalid runtime path: '+rel)
        raw=(app/rel).read_bytes()
        if check(raw)!=h:raise ValueError('Unexpected runtime file: '+rel)
        data[rel]=raw
    for ext in ('dll','exe','deps.json','runtimeconfig.json'):
        rel='KitLink.Panel.'+ext
        data[rel]=(app/rel).read_bytes()
    if len(data)!=301 or any(tag in data['KitLink.Panel.dll'] for tag in (b'SharpPluginLoader',b'TestPanel',b'RecognitionTests')):
        raise ValueError('Unexpected panel build or tests included')
    return lite_files(data) if lite else dict(sorted(data.items()))

def generate(lite=False):
    data=approved(lite)
    target=work/'lite' if lite else work
    records=[r'{L"'+k.replace('/','\\\\')+r'","'+check(b)+'"},' for k,b in data.items()]
    (target/'manifest.h').write_text('\n'.join(records)+'\n',encoding='ascii')
    print('Panel allowlist',len(data),sum(map(len,data.values())))
def checker():
    main={
        'MonsterHunterWorld.exe':'c2ebbbd2c49f216d484e31a5219bed419eb1e5e7d206d02cba040a3ab79d90ea',
        'dinput8.dll':'6e38baff0bddc5014046e3ba5a733814f95f65d5ca67e2fb15d18c5106d4e059',
        'loader.dll':'17ec93d9d57809e4968666961caf996f7d819c05b280fbb6d444b95920a801ee',
        r'nativePC\plugins\KitLink.Stracker.dll':check((work/'KitLink.Stracker.dll').read_bytes())}
    lite_plugin=check((work/'lite'/'KitLink.Stracker.dll').read_bytes())
    text='using System.Collections.Generic;\nstatic class Manifest {\n'
    text+='public const string LitePlugin="'+lite_plugin+'";\n'
    for name,items in [('Root',main),('Panel',{k:check(b) for k,b in approved().items()}),
                       ('Lite',{k:check(b) for k,b in approved(lite=True).items()})]:
        text+='public static readonly Dictionary<string,string> '+name+'=new Dictionary<string,string>{\n'
        for k,h in items.items():text+='{@"'+k.replace('/','\\')+'","'+h+'"},\n'
        text+='};\n'
    (work/'Manifest.cs').write_text(text+'}\n',encoding='utf8')
if __name__=='__main__':
    if '--checker' in sys.argv:checker()
    else:
        generate()
        generate(lite=True)
