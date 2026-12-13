"""Fetch only the JSON files used by catalog.py. Never read game or save directories."""
from concurrent.futures import ThreadPoolExecutor
from hashlib import sha256
import json
from pathlib import Path
from time import sleep
from urllib.request import urlopen

HERE = Path(__file__).resolve().parent
CACHE = HERE.parent / "dev"
LIMIT = 32 * 1024 * 1024


def fetch(task):
    url, path, expected = task
    if path.exists():
        if sha256(path.read_bytes()).hexdigest() != expected:
            raise ValueError(f"Unexpected cached file: {path.name}")
        return
    path.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(3):
        try:
            with urlopen(url, timeout=40) as response:
                data = response.read(LIMIT + 1)
            break
        except OSError:
            if attempt == 2:
                raise
            sleep(2 ** attempt)
    if len(data) > LIMIT or sha256(data).hexdigest() != expected:
        raise ValueError(f"Checksum mismatch: {path.name}")
    with path.open("xb") as handle:
        handle.write(data)


def main():
    tasks = []
    for dep in json.loads((HERE / "catalog.lock.json").read_text("utf-8")):
        repo = dep["repository"]
        base = f"https://raw.githubusercontent.com/{repo}/{dep['revision']}/{dep['folder']}"
        folder = CACHE / (repo.split("/")[1] + "-master") / dep["folder"]
        for name, digest in dep["files"].items():
            path = folder / name
            if not path.resolve().is_relative_to(CACHE.resolve()):
                raise ValueError("Unexpected destination")
            tasks.append((base + "/" + name, path, digest))
    with ThreadPoolExecutor(max_workers=4) as pool:
        list(pool.map(fetch, tasks))
    print("Verified catalog inputs:", len(tasks))


if __name__ == "__main__":
    main()
