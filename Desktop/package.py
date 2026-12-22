"""Build a clean, self-contained desktop archive with bundled dependency notices."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
PROJECT = HERE / "VibeController"
OUT = HERE.parent / "dist"


def collect_notices(folder):
    assets = json.loads((PROJECT / "obj/project.assets.json").read_text(encoding="utf-8-sig"))
    deps = json.loads((folder / "VibeController.deps.json").read_text(encoding="utf-8-sig"))
    for name, meta in deps["libraries"].items():
        if name.startswith("VibeController/"):
            continue
        ident = meta.get("path") or name.removeprefix("runtimepack.").lower()
        for root in assets["packageFolders"]:
            package = Path(root) / ident
            if not package.is_dir():
                continue
            to = folder / "Notices" / package.parent.name
            for file in package.iterdir():
                if file.is_file() and file.name.lower().startswith(("license", "third-party-notices", "notice")):
                    to.mkdir(parents=True, exist_ok=True)
                    shutil.copyfile(file, to / file.name)
                elif file.is_dir() and file.name.lower() == "licenses":
                    shutil.copytree(file, to / "licenses", dirs_exist_ok=True)
            break


def build(rid):
    OUT.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        folder = Path(tmp) / "VibeController"
        subprocess.run(["dotnet", "publish", str(PROJECT), "-c", "Release", "-r", rid,
                        "--self-contained", "true", "-p:DebugType=None", "-o", str(folder)],
                       check=True)
        shutil.copyfile(HERE / "README.md", folder / "README.md")
        collect_notices(folder)
        kind = "zip" if rid.startswith("win-") else "gztar"
        archive = shutil.make_archive(str(OUT / f"VibeController-{rid}"), kind, tmp, folder.name)
        print(archive)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("rid", choices=["win-x64", "linux-x64", "linux-arm64"])
    build(parser.parse_args().rid)
