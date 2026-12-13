"""Run the public checker on synthetic directory layouts, never copy or alter an installed game."""
from pathlib import Path
import sys, subprocess, tempfile, os, shutil
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from manifest import work, approved, root
checker=work/'KitLink-Check.exe'
def report(folder):
    return subprocess.check_output([str(checker),'--report',str(folder)],timeout=20).decode('utf8')
def tests():
    assert checker.exists(),'Missing Stracker installation checker'
    with tempfile.TemporaryDirectory(dir=work/'temp') as tmp:
        game=Path(tmp)/'测试路径 中文'/ 'Monster Hunter World'
        game.mkdir(parents=True)
        (game/'MonsterHunterWorld.exe').write_bytes(b'empty test')
        (game/'loader-config.json').write_text('{"enablePluginLoader":false}',encoding='utf8')
        (game/'nativePC/nativePC').mkdir(parents=True)
        out=report(game)
        assert '目录重复' not in out and 'enablePluginLoader' in out and '未安装' in out and '不匹配' in out
        nested=game/'nativePC/nativePC/plugins/KitLink.Stracker.dll'
        nested.parent.mkdir()
        nested.touch()
        assert '停用装错的 KitLink' in report(game)
        nested.unlink()
        nested.parent.rmdir()
        (game/'nativePC/nativePC').rmdir()
        shallow=game/'KitLink/Stracker/KitLink.Panel.exe'
        shallow.parent.mkdir(parents=True)
        shallow.touch()
        assert '本体 ZIP' in report(game)
        shallow.unlink()
        (game/'loader-config.json').write_text('{"enablePluginLoader":true}',encoding='utf8')
        plugin=game/'nativePC/plugins'
        plugin.mkdir()
        shutil.copy2(work/'KitLink.Stracker.dll',plugin)
        panel=game/'nativePC/KitLink/Stracker'
        for item in approved():
            dest=panel/item;dest.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(work/'app'/item,dest)
        (plugin/'JureiSojutsu.dll').touch()
        valid=report(game)
        assert '完整版' in valid and '301 / 301' in valid and '咒灵' in valid and '未安装' not in valid and str(tmp) not in valid
        # The box can leave unrelated files here. Do not flag, move or load them.
        other=game/'nativePC/nativePC/KitLink/skin/other.txt'
        other.parent.mkdir(parents=True)
        other.write_bytes(b'other mod')
        nested.parent.mkdir()
        (nested.parent/'Other.dll').touch()
        assert report(game)==valid,'unrelated nested mod changed the report'
        nested.touch()
        assert '额外副本' in report(game) and '301 / 301' in report(game)
        nested.unlink()
        duplicate=game/'nativePC/nativePC/KitLink/Stracker/KitLink.Panel.exe'
        duplicate.parent.mkdir()
        duplicate.touch()
        assert '额外副本' in report(game)
        duplicate.unlink()
        assert report(game)==valid and other.read_bytes()==b'other mod'
        (panel/'ocr/det.onnx').unlink()
        (game/'winmm.dll').touch()
        old=plugin/'CSharp/KitLink/KitLink.dll'
        old.parent.mkdir(parents=True)
        old.touch()
        mismatch=report(game)
        assert 'det.onnx' in mismatch and '旧版' in mismatch and '300 / 301' in mismatch
        slim=Path(tmp)/'测试路径 中文'/'精简版'
        slim.mkdir()
        (slim/'MonsterHunterWorld.exe').touch()
        slim_dll=slim/'nativePC/plugins/KitLink.Stracker.dll'
        slim_dll.parent.mkdir(parents=True)
        shutil.copyfile(work/'lite/KitLink.Stracker.dll',slim_dll)
        dest=slim/'nativePC/KitLink/Stracker'
        for name,raw in approved(lite=True).items():
            item=dest/name
            item.parent.mkdir(parents=True,exist_ok=True)
            item.write_bytes(raw)
        check=report(slim)
        assert '已安装本体    精简版' in check and '12 / 12' in check and '混装' not in check
        assert '桌面运行库' in check and 'x64' in check
        assert not any((dest/f).exists() for f in ['coreclr.dll','hostfxr.dll','System.Private.CoreLib.dll'])
        for key in ['hostfxr.dll','System.Private.CoreLib.dll']:
            (dest/key).touch()
            assert '混装' in report(slim)
            (dest/key).unlink()
        shutil.copyfile(work/'KitLink.Stracker.dll',slim_dll)
        assert '混装' in report(slim)
        shutil.copyfile(work/'lite/KitLink.Stracker.dll',slim_dll)
        shutil.copyfile(work/'app/KitLink.Panel.runtimeconfig.json',dest/'KitLink.Panel.runtimeconfig.json')
        assert '混装' in report(slim) and '11 / 12' in report(slim)
        # Force the checker's runtime lookup into an isolated folder with no desktop runtime.
        env=dict(os.environ,DOTNET_ROOT_X64=str(slim))
        report8=subprocess.check_output([str(checker),'--report',str(slim)],env=env,timeout=20).decode('utf8')
        assert '未检测到' in report8 and '请用完整版' in report8 and str(tmp) not in report8
        print('PASS lite / wrong plugin / missing desktop runtime / mixed deployment')
        print('PASS standalone diagnostic: nested and shallow packages / missing / disabled / coexistence / incomplete OCR / Unicode')
if __name__=='__main__':tests()
