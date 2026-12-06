"""Decode extracted Lomx samples using x3.xem routines found in Ghidra.

100b2147: reverse transforms (2 then 4 key words), then raw LZMA1.
10013b78 / 10013af3: descending byte XOR/swap operations.
The synthetic DOS header is for static analysis only, not a runnable patch.
"""
import hashlib
import json
import lzma
from pathlib import Path
import struct

HERE = Path(__file__).resolve().parent
EXTRACTED = HERE / "runtime" / "extracted"


def decode(path):
    data = path.read_bytes()
    if data[:4] != b"Lomx":
        raise ValueError("Not Lomx")
    size = struct.unpack_from("<I", data, 0x10)[0]
    if size != len(data) - 0x2D:
        raise ValueError("Unexpected compressed size")
    payload = bytearray(data[0x2D:])
    keys = struct.unpack_from("<4H", data, 0x20)
    for count in (2, 4):
        for i in range(len(payload) - 1, -1, -1):
            key = keys[i % count]
            kind = key & 0xF000
            if kind == 0x2000:
                payload[i] ^= key & 0xFF
            elif kind == 0x1000:
                other = i + (key & 0xFFF) % len(payload)
                if other < len(payload):
                    payload[i], payload[other] = payload[other], payload[i]
    prop = data[0x28]
    lc = prop % 9
    lp = (prop // 9) % 5
    pb = prop // 45
    dictionary = struct.unpack_from("<I", data, 0x29)[0]
    expected = sum(struct.unpack_from("<2I", data, 8))
    decoder = lzma.LZMADecompressor(lzma.FORMAT_RAW, filters=[dict(
        id=lzma.FILTER_LZMA1, dict_size=dictionary, lc=lc, lp=lp, pb=pb)])
    # The native caller supplies this exact output limit to the LZMA decoder.
    decoded = decoder.decompress(payload, max_length=expected)
    if len(decoded) != expected or decoded[:4] != b"PE\0\0":
        raise ValueError(f"Decoded PE/size mismatch: size={len(decoded)}, expected={expected}, head={decoded[:8].hex()}")
    stubsize = 0x2D - struct.unpack_from("<i", data, 0x14)[0]
    if not 64 <= stubsize <= 4096:
        raise ValueError("Unexpected stripped DOS header size")
    stub = bytearray(stubsize)
    stub[:2] = b"MZ"
    struct.pack_into("<I", stub, 0x3C, stubsize)
    image = stub + decoded
    section_count = struct.unpack_from("<H", decoded, 6)[0]
    optional_size = struct.unpack_from("<H", decoded, 20)[0]
    for i in range(section_count):
        at = 24 + optional_size + i * 40
        raw_size, raw_at = struct.unpack_from("<II", decoded, at + 16)
        if raw_at + raw_size > len(image):
            raise ValueError("Decoded PE section exceeds file bounds")
    target = EXTRACTED / (path.name + ".analysis.pe")
    target.write_bytes(image)
    return dict(file=path.name, decoded_size=len(decoded), expected_size=expected,
                synthetic_dos_size=stubsize, lzma_eof=decoder.eof,
                all_sections_in_bounds=True,
                analysis_pe_sha256=hashlib.sha256(image).hexdigest())


if __name__ == "__main__":
    result = [decode(EXTRACTED / name) for name in ("xup.xem", "xst.xem")]
    (HERE / "lomx-decoded.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    for item in result:
        print(item["file"], "decoded PE", item["decoded_size"], "bytes")
