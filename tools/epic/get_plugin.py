"""Downloads the Epic Online Services plugin (EOSG) into game/addons/.

It contains the SDK of Epic, which must not be in the public repository. So everyone who builds the game runs this once:

    python tools/epic/get_plugin.py                  only what this system needs
    python tools/epic/get_plugin.py windows linux    for an export for Windows on Linux
"""

import hashlib
import pathlib
import shutil
import sys
import tempfile
import time
import urllib.request
import zipfile

VERSION = "3.1.0"
COMMIT = "705827e9978e97994f90c3cf7cd3923047fa6a50"
SOURCE = f"https://github.com/3ddelano/epic-online-services-godot/releases/download/{VERSION}"
CHECKSUMS = {
    "windows": "4059b3ae3f79ab3db425205dec127d8f0fbe09b568a6cb9fceb9e10a426db8b6",
    "linux": "34954f30b6eade4c021f19e702ceb1589a134becdb8f80bba68dd1857c5c526c",
}
NAME = "epic-online-services-godot"
INNER_FOLDER = f"{NAME}/addons/{NAME}/"
TARGET = pathlib.Path(__file__).resolve().parents[2] / "game" / "addons" / NAME
MARKER = "installed.txt"
ATTEMPTS = 3


def download(system: str, folder: pathlib.Path) -> pathlib.Path:
    file_name = f"{NAME}-{system}-{COMMIT}.zip"
    archive = folder / file_name
    for attempt in range(1, ATTEMPTS + 1):
        try:
            with urllib.request.urlopen(f"{SOURCE}/{file_name}", timeout=60) as answer, archive.open("wb") as file:
                shutil.copyfileobj(answer, file)
            break
        except OSError as error:
            if attempt == ATTEMPTS:
                sys.exit(f"The download of {file_name} failed: {error}")
            time.sleep(5 * attempt)

    checksum = hashlib.sha256(archive.read_bytes()).hexdigest()
    if checksum != CHECKSUMS[system]:
        sys.exit(f"{file_name} is not the expected file, its checksum is {checksum}")
    return archive


def unpack(archive: pathlib.Path, target: pathlib.Path) -> None:
    root = target.resolve()
    with zipfile.ZipFile(archive) as content:
        for entry in content.infolist():
            if entry.is_dir() or not entry.filename.startswith(INNER_FOLDER):
                continue
            path = (root / entry.filename[len(INNER_FOLDER):]).resolve()
            if not path.is_relative_to(root):
                sys.exit(f"{archive.name} contains a file outside of its folder: {entry.filename}")
            path.parent.mkdir(parents=True, exist_ok=True)
            with content.open(entry) as source, path.open("wb") as file:
                shutil.copyfileobj(source, file)


def main() -> None:
    systems = sorted(set(sys.argv[1:])) or ["windows" if sys.platform == "win32" else "linux"]
    unknown = [system for system in systems if system not in CHECKSUMS]
    if unknown:
        sys.exit(f"Unknown system: {', '.join(unknown)}. Possible are {', '.join(CHECKSUMS)}.")

    state = f"{VERSION} {' '.join(systems)}\n"
    marker = TARGET / MARKER
    if marker.exists() and marker.read_text(encoding="utf-8") == state:
        print(f"The Epic plugin {VERSION} is already there.")
        return

    with tempfile.TemporaryDirectory() as temporary:
        folder = pathlib.Path(temporary)
        unpacked = folder / "plugin"
        unpacked.mkdir()
        for system in systems:
            unpack(download(system, folder), unpacked)
        if not (unpacked / "eosg.gdextension").exists():
            sys.exit("The archive does not contain the plugin.")
        (unpacked / MARKER).write_text(state, encoding="utf-8", newline="\n")

        # Only replaces the old plugin after everything was downloaded and checked.
        if TARGET.exists():
            shutil.rmtree(TARGET)
        TARGET.parent.mkdir(parents=True, exist_ok=True)
        shutil.move(unpacked, TARGET)
    print(f"The Epic plugin {VERSION} for {' and '.join(systems)} is in {TARGET}")


if __name__ == "__main__":
    main()
