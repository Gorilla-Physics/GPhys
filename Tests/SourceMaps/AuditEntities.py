"""Inventory Source SDK registrations and class names in installed BSP maps.

Literals in the GPhys loader are review leads. Behavioral support is verified
by the Unity fixtures, not by a source-text match.
"""

import argparse
from collections import defaultdict
import csv
import lzma
from pathlib import Path
import re
import struct
import sys


REGISTRATION = re.compile(r"\bLINK_ENTITY_TO_CLASS\s*\(\s*(\w+)\s*,\s*(\w+)\s*\)")
COMMENTS = re.compile(r'//[^\n]*|/\*.*?\*/|"(?:\\.|[^"\\])*"', re.DOTALL)
ENTITY_TOKEN = re.compile(rb'"((?:\\.|[^"\\])*)"|([{}])', re.DOTALL)
MAX_LUMP_BYTES = 16 * 1024 * 1024


def without_comments(text):
    return COMMENTS.sub(lambda match: match[0] if match[0][0] == '"' else " ", text)


def sdk_entities(root):
    for directory in ("server", "shared", "client"):
        for file in sorted((root / "src" / "game" / directory).rglob("*")):
            if file.suffix.lower() not in (".cpp", ".h", ".inl"):
                continue
            text = without_comments(file.read_text(encoding="utf-8", errors="replace"))
            for name, implementation in REGISTRATION.findall(text):
                yield name, f"{file.relative_to(root).as_posix()} ({implementation})"


def entity_bytes(file):
    with file.open("rb") as stream:
        header = stream.read(24)
        if len(header) != 24 or header[:4] != b"VBSP":
            raise ValueError("invalid VBSP header")
        offset, size, _, unpacked = struct.unpack_from("<4I", header, 8)
        if not offset or not 0 < size <= MAX_LUMP_BYTES or unpacked > MAX_LUMP_BYTES:
            raise ValueError("invalid entity lump size")
        stream.seek(offset)
        data = stream.read(size)
    if len(data) != size:
        raise ValueError("truncated entity lump")
    if data[:4] == b"LZMA":
        if len(data) < 17:
            raise ValueError("truncated LZMA header")
        expected, compressed, prop, dictionary = struct.unpack_from("<IIBI", data, 4)
        if expected > MAX_LUMP_BYTES or dictionary > 128 * 1024 * 1024 or compressed != len(data) - 17:
            raise ValueError("invalid LZMA entity lump")
        decoder = lzma.LZMADecompressor(format=lzma.FORMAT_RAW, filters=[
            {"id": lzma.FILTER_LZMA1, "dict_size": dictionary, "lc": prop % 9,
             "lp": (prop // 9) % 5, "pb": prop // 45},
        ])
        data = decoder.decompress(data[17:], max_length=expected + 1)
        if len(data) != expected:
            raise ValueError("wrong decoded entity lump size")
    return data


def entity_fields(file):
    key = None
    fields = []
    for string, brace in ENTITY_TOKEN.findall(entity_bytes(file)):
        if brace:
            key = None
            if brace == b"}" and fields:
                yield fields
                fields = []
        elif key is None:
            key = string.decode("utf-8", errors="replace").lower()
        else:
            fields.append((key, string.decode("utf-8", errors="replace")))
            key = None


def map_entities(file):
    entities = []
    targets = defaultdict(set)
    for fields in entity_fields(file):
        keys = dict(fields)
        name = keys.get("classname", "").lower()
        if not name:
            continue
        entities.append((name, fields))
        target = keys.get("targetname", "").lower()
        if target:
            targets[target].add(name)

    inputs = defaultdict(set)
    for name, fields in entities:
        for key, value in fields:
            if not key.startswith(("on", "out")):
                continue
            parts = value.split("\x1b" if "\x1b" in value else ",", maxsplit=2)
            if len(parts) != 3:
                continue
            target, command, _ = parts
            target = target.strip().lower()
            if target in ("!self", "!caller"):
                inputs[name].add(command)
            elif target.endswith("*"):
                for target_name, classes in targets.items():
                    if target_name.startswith(target[:-1]):
                        for target_class in classes:
                            inputs[target_class].add(command)
            else:
                for target_class in targets.get(target, ()):
                    inputs[target_class].add(command)
    return {name for name, _ in entities}, inputs


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sdk", type=Path, required=True, help="Valve Source SDK 2013 checkout")
    parser.add_argument("--map-root", type=Path, action="append", default=[], help="Map folder or BSP, repeatable")
    parser.add_argument("--output", type=Path, required=True, help="Report CSV")
    args = parser.parse_args()
    sdk = defaultdict(set)
    for name, path in sdk_entities(args.sdk):
        sdk[name].add(path)
    if not sdk:
        parser.error("No SDK registrations found.")

    maps = defaultdict(set)
    map_inputs = defaultdict(set)
    paths = set()
    for root in args.map_root:
        if not root.exists():
            parser.error(f"Map path does not exist: {root}")
        paths.update([root.resolve()] if root.is_file() else (file.resolve() for file in root.rglob("*.bsp")))
    failures = 0
    for file in sorted(paths):
        try:
            classes, inputs = map_entities(file)
            for name in classes:
                maps[name].add(str(file))
            for name, commands in inputs.items():
                map_inputs[name].update(command for command in commands if command)
        except (ValueError, OSError, lzma.LZMAError) as error:
            print(f"{file}: {error}", file=sys.stderr)
            failures += 1

    loader = Path(__file__).resolve().parents[2] / "GPhys" / "Types" / "Maps" / "Source"
    references = defaultdict(set)
    for file in loader.glob("*.cs"):
        for name in re.findall(r'"([a-z][a-z0-9_]*)"', without_comments(file.read_text(encoding="utf-8-sig"))):
            references[name].add(file.name)

    with args.output.open("w", encoding="utf-8", newline="") as stream:
        report = csv.writer(stream)
        report.writerow(("Class", "MapCount", "Source SDK Registrations", "GPhys Literal References", "Authored Inputs", "Maps"))
        for name in sorted(sdk.keys() | maps.keys(), key=lambda name: (-len(maps.get(name, ())), name)):
            report.writerow((name, len(maps.get(name, ())), " | ".join(sorted(sdk.get(name, ()))),
                             " | ".join(sorted(references.get(name, ()))), " | ".join(sorted(map_inputs.get(name, ()))),
                             " | ".join(sorted(maps.get(name, ())))))

    print(f"{len(sdk)} SDK class names, {len(maps)} map classes in {len(paths) - failures} maps, "
          f"{len(sdk.keys() - references.keys())} SDK names without a literal loader reference.")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
