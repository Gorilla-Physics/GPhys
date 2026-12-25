"""Decompile the guard's v48 studio IK timing into QC frame ranges."""
import struct
import sys
from pathlib import Path


def dump(model):
    mdl = model.read_bytes()
    ani = model.with_suffix(".ani").read_bytes()

    def integer(offset):
        return struct.unpack_from("<i", mdl, offset)[0]

    def name(offset, field=0):
        start = offset + integer(offset + field)
        return mdl[start:mdl.index(b"\0", start)].decode("ascii")

    def records(header, stride):
        count, start = struct.unpack_from("<ii", mdl, header)
        return [start + i * stride for i in range(count)]

    if mdl[:4] != b"IDST" or integer(4) != 48:
        raise ValueError("Expected a Source v48 studio model")
    chains = [name(row) for row in records(284, 16)]
    blocks = records(352, 8)
    for anim in records(180, 100):
        count, local, external = struct.unpack_from("<iii", mdl, anim + 60)
        if not count:
            continue
        last = integer(anim + 16) - 1
        block = integer(anim + 52)
        data, first = (mdl, anim + local) if local else (ani, integer(blocks[block]) + external)
        if not local and first + count * 152 > integer(blocks[block] + 4):
            raise ValueError(f"Truncated IK block for {name(anim, 4)}")
        print(f"// {name(anim, 4).lstrip('@')}  frames 0..{last}")
        for j in range(count):
            rule = first + 152 * j
            kind, chain = struct.unpack_from("<ii", data, rule + 4)
            start, peak, tail, end, _, contact = struct.unpack_from("<6f", data, rule + 76)
            frames = [round(x * last) for x in (start, peak, tail, end, contact)]
            if any(abs(x * last - f) > .0001 for x, f in zip((start, peak, tail, end, contact), frames)):
                raise ValueError("Sub-frame rule needs fractional output")
            print("ikrule", chains[chain], {3: "ground", 4: "release"}[kind],
                  "range", *frames[:4], "contact", frames[4])


if __name__ == "__main__":
    dump(Path(sys.argv[1]))
