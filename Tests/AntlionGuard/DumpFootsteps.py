"""Read compiled Source v48 sequence events, including the SDK's light shove step."""
import struct
import sys
from pathlib import Path


def footsteps(model):
    data = model.read_bytes()
    if data[:4] != b"IDST" or struct.unpack_from("<i", data, 4)[0] != 48:
        raise ValueError("Expected a Source v48 studio model")

    def string(base, field):
        start = base + struct.unpack_from("<i", data, base + field)[0]
        return data[start:data.index(b"\0", start)].decode("ascii")

    count, first = struct.unpack_from("<ii", data, 188)
    for index in range(count):
        seq = first + index * 212
        size, offset = struct.unpack_from("<ii", data, seq + 24)
        steps = []
        for j in range(size):
            event = seq + offset + j * 80
            if not struct.unpack_from("<i", data, event + 76)[0]:
                continue
            name = string(event, 76)
            if name.startswith("AE_ANTLIONGUARD_FOOTSTEP_") or name == "AE_ANTLIONGUARD_SHOVE":
                steps.append((struct.unpack_from("<f", data, event)[0], name))
        if steps:
            yield string(seq, 4), sorted(steps, key=lambda step: step[0])


if __name__ == "__main__":
    for sequence, steps in footsteps(Path(sys.argv[1])):
        for cycle, name in steps:
            print(sequence, f"{cycle:.9g}", name)
