"""Packs every .pcf in the installed Half-Life 2 depot, plus the materials and textures they use, into one zip.

The zip goes into the gphys bundle as SourceParticles.bytes, so effects work without the game installed.
Reads the depot, never writes to it.

python Tests/SourceMaps/PackParticles.py --game "C:/Program Files (x86)/Steam/steamapps/common/Half-Life 2" --out SourceParticles.bytes
"""
import argparse
import pathlib
import re
import struct
import zipfile

# later chapters repack the earlier files with fixes, so they get asked first.
ORDER = ["ep2", "episodic", "hl2"]
TEXTURES = {"$basetexture", "$ramptexture", "$normalmap", "$bumpmap", "$texture2", "$detail"}
MANIFEST = "particles/particles_manifest.txt"


class Depot:
    def __init__(self, game):
        self.files = {}
        self.manifests = []
        for folder in ORDER:
            for path in sorted((game / folder).glob("*_dir.vpk")):
                for name, place in entries(path):
                    if name == MANIFEST:
                        self.manifests.append(place)
                    self.files.setdefault(name, place)

    def read(self, name):
        return fetch(self.files[name]) if name in self.files else None


def entries(path):
    data = path.read_bytes()
    signature, version, tree = struct.unpack_from("<III", data)
    if signature != 0x55AA1234:
        raise ValueError(f"{path.name} is not a vpk")
    at = start = 12 if version == 1 else 28

    def text():
        nonlocal at
        end = data.index(b"\0", at)
        value = data[at:end].decode("latin1")
        at = end + 1
        return value

    while extension := text():
        while folder := text():
            while name := text():
                _, extra, archive, offset, length, _ = struct.unpack_from("<IHHIIH", data, at)
                at += 18
                head = data[at:at + extra]
                at += extra
                full = f"{name}.{extension}" if folder == " " else f"{folder}/{name}.{extension}"
                source = path if archive == 0x7FFF else path.with_name(path.name.replace("_dir.vpk", f"_{archive:03d}.vpk"))
                yield full.lower(), (source, offset + (start + tree if archive == 0x7FFF else 0), length, head)


def fetch(place):
    source, offset, length, head = place
    if length == 0:
        return head
    with source.open("rb") as stream:
        stream.seek(offset)
        return head + stream.read(length)


def clean(path, folder, extension):
    path = path.replace("\\", "/").strip().lower().lstrip("/")
    if not path.startswith(folder):
        path = folder + path
    return path if path.endswith(extension) else path + extension


def main():
    options = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    options.add_argument("--game", type=pathlib.Path, required=True)
    options.add_argument("--out", type=pathlib.Path, required=True)
    options = options.parse_args()
    depot = Depot(options.game)
    pack = {name: depot.read(name) for name in depot.files if name.startswith("particles/") and name.endswith(".pcf")}
    if not pack:
        raise SystemExit("no particle files in there. wrong folder?")

    # a later file wins a name fight, so the game's own order goes last and strays go first.
    listed = []
    for place in reversed(depot.manifests):
        for name in re.findall(r'"file"\s+"!?([^"]+)"', fetch(place).decode("latin1"), re.I):
            name = name.replace("\\", "/").lower()
            if name in pack:
                if name in listed:
                    listed.remove(name)
                listed.append(name)
    order = sorted(set(pack) - set(listed)) + listed

    waiting = {clean(found.decode("latin1"), "materials/", ".vmt")
               for data in pack.values() for found in re.findall(rb"[\w\\/ \-.()]+\.vmt", data)}
    effects, seen, textures, missing = len(pack), set(), set(), []
    while waiting:
        name = waiting.pop()
        if name in seen:
            continue
        seen.add(name)
        data = depot.read(name)
        if data is None:
            missing.append(name)
            continue
        pack[name] = data
        for key, value in re.findall(r'"?(\$\w+|include)"?[ \t]+"?([^"\r\n]*)"?', data.decode("latin1"), re.I):
            key = key.lower()
            if not value.strip():
                continue
            if key in TEXTURES:
                textures.add(clean(value, "materials/", ".vtf"))
            elif key in ("$fallbackmaterial", "include"):
                waiting.add(clean(value, "materials/", ".vmt"))
    materials = len(pack) - effects
    for name in sorted(textures):
        data = depot.read(name)
        if data is None:
            missing.append(name)
        else:
            pack[name] = data
    pack[MANIFEST] = ("particles_manifest\n{\n" + "".join(f'\t"file"\t"{name}"\n' for name in order) + "}\n").encode()

    with zipfile.ZipFile(options.out, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name in sorted(pack):
            # a fixed date keeps the same input the same file.
            entry = zipfile.ZipInfo(name, (2007, 10, 10, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(entry, pack[name], compresslevel=9)
    print(f"{effects} particle files, {materials} materials, {len(pack) - effects - materials - 1} textures, "
          f"{options.out.stat().st_size / 1e6:.1f} MB")
    for name in sorted(missing):
        print("  not in the depot:", name)


if __name__ == "__main__":
    main()
