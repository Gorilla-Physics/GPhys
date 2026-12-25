"""Adds the Gonarch's particles and sprites to the particle pack that rides in the gphys bundle.

Run it after Tests/SourceMaps/PackParticles.py, which only knows about Half-Life 2 and starts the pack from nothing.

python Tests/Gonarch/pack_effects.py SourceParticles.bytes out.bytes
"""
import pathlib
import re
import sys
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / ".claude/skills/gmod-npc-port/scripts"), str(ROOT / "Tools/GModPlayer")]
import gma
import srcmdl

ADDON = "1934774464"  # Lawrence's XEN NPC
PCFS = ["particles/npc_gonarch.pcf", "particles/npc_houndeye.pcf"]  # her mortar borrows its flash from the houndeyes
# nobody ships this one, not even the addon. it's the same goo as the other trail.
MISSING = {"particle/antlion_goop3/antlion_goop3_trail2": "particle/antlion_goop3/antlion_goop3_trail"}
MANIFEST = "particles/particles_manifest.txt"


def need(name):
    data = srcmdl.get(name)
    if not data:
        sys.exit("not found: " + name)
    return bytes(data)


def main():
    source, target = sys.argv[1:3]
    srcmdl._packs = [gma.Pack(ADDON)] + srcmdl.packs()
    with zipfile.ZipFile(source) as archive:
        pack = {name: archive.read(name) for name in archive.namelist()}
    before = dict(pack)
    for name in PCFS:
        pack[name] = need(name)
    waiting = sorted({m.decode().replace("\\", "/").lower()[:-4] for n in PCFS for m in re.findall(rb"[\w/\\]+\.vmt", pack[n])})
    while waiting:
        name = waiting.pop()
        vmt = f"materials/{name}.vmt"
        if vmt in before:
            continue
        found = srcmdl.get(f"materials/{MISSING.get(name, name)}.vmt")
        if not found:
            print("nobody has", vmt)
            continue
        pack[vmt] = bytes(found)
        # a Subrect is a cut-out of another material.
        whole = re.search(rb'(?i)"\$material"\s+"([^"]+)"', pack[vmt])
        if whole:
            waiting.append(whole.group(1).decode().replace("\\", "/").lower())
            continue
        for key in (rb"basetexture", rb"ramptexture"):
            image = re.search(rb'(?i)"?\$' + key + rb'"?\s+"?([^"\r\n]+)', pack[vmt])
            if not image:
                continue
            path = "materials/" + image.group(1).decode().strip().replace("\\", "/").lower().removesuffix(".vtf") + ".vtf"
            texture = srcmdl.get(path)
            if texture:
                pack.setdefault(path, bytes(texture))
            else:
                print("nobody has", path)
    # a later file wins a name fight, so the addon goes first and never gets to touch valve's.
    listed = [n for n in re.findall(r'"file"\s+"([^"]+)"', pack[MANIFEST].decode()) if n not in PCFS]
    pack[MANIFEST] = ("particles_manifest\n{\n" + "".join(f'\t"file"\t"{n}"\n' for n in PCFS + listed) + "}\n").encode()
    lost = [n for n in before if n not in (MANIFEST, *PCFS) and pack.get(n) != before[n]]
    if lost:
        sys.exit("this would change: " + ", ".join(lost))
    with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for name in sorted(pack):
            entry = zipfile.ZipInfo(name, (2007, 10, 10, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(entry, pack[name], compresslevel=9)
    print(f"{len(before)} files before, {len(pack)} now, {pathlib.Path(target).stat().st_size / 1e6:.2f} MB")
    print("added:", *sorted(set(pack) - set(before)), sep="\n  ")


main()
