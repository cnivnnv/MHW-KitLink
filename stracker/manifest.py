"""Generate the plugin and diagnostic manifests from validated build inputs."""
from pathlib import Path
import hashlib,re,sys
root=Path(__file__).resolve().parents[1]
work=root/'dev'/'stracker'
app=work/'app'

def check(b):return hashlib.sha256(b).hexdigest()
def approved():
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
    return dict(sorted(data.items()))

def generate():
    data=approved()
    records=[r'{L"'+k.replace('/','\\\\')+r'","'+check(b)+'"},' for k,b in data.items()]
    (work/'manifest.h').write_text('\n'.join(records)+'\n',encoding='ascii')
    print('Panel allowlist',len(data),sum(map(len,data.values())))
def checker():
    main={
        'MonsterHunterWorld.exe':'c2ebbbd2c49f216d484e31a5219bed419eb1e5e7d206d02cba040a3ab79d90ea',
        'dinput8.dll':'6e38baff0bddc5014046e3ba5a733814f95f65d5ca67e2fb15d18c5106d4e059',
        'loader.dll':'17ec93d9d57809e4968666961caf996f7d819c05b280fbb6d444b95920a801ee',
        r'nativePC\plugins\KitLink.Stracker.dll':check((work/'KitLink.Stracker.dll').read_bytes())}
    text='using System.Collections.Generic;\nstatic class Manifest {\n'
    for name,items in [('Root',main),('Panel',{k:check(b) for k,b in approved().items()})]:
        text+='public static readonly Dictionary<string,string> '+name+'=new Dictionary<string,string>{\n'
        for k,h in items.items():text+='{@"'+k.replace('/','\\')+'","'+h+'"},\n'
        text+='};\n'
    (work/'Manifest.cs').write_text(text+'}\n',encoding='utf8')
if __name__=='__main__':
    if '--checker' in sys.argv:checker()
    else:generate()
