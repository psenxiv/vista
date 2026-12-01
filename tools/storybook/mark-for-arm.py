"""Marks every x64 .NET library in a folder as built for arm64. Only for libraries that hold no native code."""

import pathlib
import struct
import sys

X64, ARM64 = 0x8664, 0xAA64

for path in pathlib.Path(sys.argv[1]).glob("*.dll"):
    data = bytearray(path.read_bytes())
    header = struct.unpack_from("<I", data, 0x3C)[0]
    if struct.unpack_from("<H", data, header + 4)[0] == X64:
        struct.pack_into("<H", data, header + 4, ARM64)
        path.write_bytes(data)
