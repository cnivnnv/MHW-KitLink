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
        assert '重复' in out and 'enablePluginLoader' in out and '未安装' in out and '不匹配' in out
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
        assert '手动安装包' in report(game)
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
        assert '301 / 301' in valid and '咒灵' in valid and '未安装' not in valid and str(tmp) not in valid
        (panel/'ocr/det.onnx').unlink()
        (game/'winmm.dll').touch()
        old=plugin/'CSharp/KitLink/KitLink.dll'
        old.parent.mkdir(parents=True)
        old.touch()
        mismatch=report(game)
        assert 'det.onnx' in mismatch and '旧版' in mismatch and '300 / 301' in mismatch
        print('PASS standalone diagnostic: nested and shallow packages / missing / disabled / coexistence / incomplete OCR / Unicode')
if __name__=='__main__':tests()
