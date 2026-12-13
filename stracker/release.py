"""Build both single-root installation archives using explicit paths, independent of previous releases."""
import os
from pathlib import Path
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

from manifest import approved, check, root, work

VERSION = "0.4.0-beta6"
PANEL = "KitLink/Stracker/"
PLUGIN = "plugins/KitLink.Stracker.dll"
VENDOR = root / "src" / "vendor"


def notices():
    yield "KitLink-LICENSE.txt", root / "LICENSE"
    for item in ("NOTICE.md", "SOURCES.md", "MHWCrypto.LICENSE.txt",
                 "MHWMasterDataUtils.LICENSE.txt", "MHWorldData.LICENSE.txt",
                 "SharpPluginLoader.LICENSE.txt"):
        yield item, VENDOR / item
    dotnet = Path(os.environ["DOTNET_ROOT"])
    yield "DotNet-Windows-LICENSE.txt", dotnet / "LICENSE.txt"
    yield "DotNet-ThirdPartyNotices.txt", dotnet / "ThirdPartyNotices.txt"
    nuget = Path(os.environ["NUGET_PACKAGES"])
    for name, version, license_file, notes in (
        ("microsoft.ml.onnxruntime", "1.22.1", "LICENSE", "ThirdPartyNotices.txt"),
        ("microsoft.ml.onnxruntime.managed", "1.22.1", "LICENSE.txt", "ThirdPartyNotices.txt"),
        ("microsoft.netcore.app.runtime.win-x64", "8.0.34", "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"),
        ("microsoft.windowsdesktop.app.runtime.win-x64", "8.0.34", "LICENSE", None),
        ("system.numerics.tensors", "9.0.0", "LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"),
    ):
        folder = nuget / name / version
        yield name + "-LICENSE.txt", folder / license_file
        if notes:
            yield name + "-" + Path(notes).stem + ".txt", folder / notes


def inputs(lite=False):
    data = {PANEL + k: v for k, v in approved(lite=lite).items()}
    location = work / "lite" if lite else work
    data[PLUGIN] = (location / "KitLink.Stracker.dll").read_bytes()
    if any(check(raw).encode() not in data[PLUGIN] for name, raw in data.items() if name != PLUGIN):
        raise ValueError("Plugin disagrees with panel manifest")
    for name, path in notices():
        data[PANEL + "Notices/" + name] = path.read_bytes()
    if len(data) != (31 if lite else 320) or any(not value for value in data.values()):
        raise ValueError("Incomplete package")
    return data


def archive(path, data):
    prefix = "nativePC/"
    temp = path.with_suffix(".zip.tmp")
    with ZipFile(temp, "w") as output:
        for name in sorted(data):
            entry = ZipInfo(prefix + name, (2000, 1, 1, 0, 0, 0))
            entry.create_system = 0
            entry.external_attr = 32
            output.writestr(entry, data[name], compress_type=ZIP_DEFLATED, compresslevel=6)
    with ZipFile(temp) as result:
        if result.namelist() != [prefix + k for k in sorted(data)]:
            raise ValueError("Wrong archive structure")
        for name, value in data.items():
            if result.read(prefix + name) != value:
                raise ValueError("Archive mismatch: " + name)
    temp.replace(path)


def main():
    dist = root / "dist"
    dist.mkdir(exist_ok=True)
    files = []
    for lite, edition in ((False, "完整版"), (True, "精简版")):
        data = inputs(lite)
        path = dist / f"KitLink-{VERSION}-{edition}.zip"
        archive(path, data)
        files.append(path)
        print("PASS verified", edition, len(data), "files. Output: dist/")
    for item in (work / "KitLink-Check.exe", root / "stracker" / "先看这里.txt", root / "LICENSE"):
        path = dist / item.name
        path.write_bytes(item.read_bytes())
        files.append(path)
    (dist / "SHA256SUMS.txt").write_text(
        "".join(f"{check(p.read_bytes())}  {p.name}\n" for p in files), encoding="utf-8", newline="\n")



if __name__ == "__main__":
    main()
