"""Extract this sample's four archive entries; verify every stored MD5 first."""
import hashlib
import json
from pathlib import Path
import struct

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / "Xigncode" / "xnina.xem"
SECTOR = 4096


def extract():
    data = SOURCE.read_bytes()
    if hashlib.sha256(data).hexdigest() != "00e7ef9b39996596022b1e365f14aa18a3c5a4e4819fad062eecb1c7dbf7fa09":
        raise ValueError("This extractor is verified only for the supplied xnina.xem")
    header = bytearray(data[:0x120])
    for at in range(0, len(header), 4):
        value = struct.unpack_from("<I", data, at)[0] ^ (0x7473754D + at // 4)
        struct.pack_into("<I", header, at, value)
    if header[:4] != b"Must":
        raise ValueError("Unexpected decoded archive magic")
    entries = []
    payloads = []
    for i in range(4):
        at = 0x10 + i * 68
        name = bytes(header[at:at + 12]).split(b"\0")[0].decode("ascii")
        if name not in ("xdna.xem", "splash.xem", "xup.xem", "xst.xem"):
            raise ValueError("Unexpected entry name")
        size, count, reserved, table = struct.unpack_from("<4I", header, at + 52)
        sectors = struct.unpack_from("<%dI" % count, data, table * SECTOR)
        if any((sector + 1) * SECTOR > len(data) for sector in sectors):
            raise ValueError("Archive sector out of bounds")
        payload = b"".join(data[s * SECTOR:(s + 1) * SECTOR] for s in sectors)[:size]
        expected = bytes(header[at + 32:at + 48]).hex()
        if len(payload) != size or hashlib.md5(payload).hexdigest() != expected:
            raise ValueError("MD5/size mismatch for " + name)
        entries.append(dict(name=name, size=size, sectors=count, allocation_sector=table,
                            stored_md5=expected, md5_verified=True,
                            sha256=hashlib.sha256(payload).hexdigest(),
                            magic_hex=payload[:4].hex()))
        payloads.append((name, payload))
    target = HERE / "runtime" / "extracted"
    target.mkdir(parents=True, exist_ok=True)
    for name, payload in payloads:
        (target / name).write_bytes(payload)
    (HERE / "xnina-contents.json").write_text(json.dumps(entries, indent=2) + "\n", encoding="utf-8")
    for item in entries:
        print(item["name"], item["size"], "stored MD5 verified")


if __name__ == "__main__":
    extract()
