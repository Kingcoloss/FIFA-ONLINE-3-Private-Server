"""Read-only PE/marker inventory for the supplied Xigncode folder."""
import collections
import hashlib
import json
import math
from pathlib import Path
import re
import struct

ROOT = Path(__file__).resolve().parents[2]
OUT = Path(__file__).resolve().parent


def entropy(data):
    return round(-sum(n / len(data) * math.log2(n / len(data))
                      for n in collections.Counter(data).values()), 4) if data else 0


def inspect(path):
    data = path.read_bytes()
    result = {"file": path.name, "size": len(data),
              "sha256": hashlib.sha256(data).hexdigest(), "markers": {}}
    for marker in ("current.rev", ".rev", "patchreal", "goplay", "xigncode"):
        for encoding in ("ascii", "utf-16le"):
            result["markers"][marker + ":" + encoding] = [
                hex(m.start()) for m in re.finditer(
                    re.escape(marker.encode(encoding)), data, re.I)]
    if data[:2] != b"MZ":
        result["format"] = "not a DOS/PE image"
        return result
    pe = struct.unpack_from("<I", data, 0x3C)[0]
    if data[pe:pe + 4] != b"PE\0\0":
        raise ValueError("Invalid PE signature: " + path.name)
    machine, count = struct.unpack_from("<HH", data, pe + 4)
    optsize = struct.unpack_from("<H", data, pe + 20)[0]
    opt = pe + 24
    is64 = struct.unpack_from("<H", data, opt)[0] == 0x20B
    base = struct.unpack_from("<Q" if is64 else "<I", data, opt + (24 if is64 else 28))[0]
    result.update(format="PE32+" if is64 else "PE32", machine=hex(machine),
                  image_base=hex(base), entry_rva=hex(struct.unpack_from("<I", data, opt + 16)[0]))
    sections = []
    for i in range(count):
        name, vs, va, size, raw = struct.unpack_from("<8sIIII", data, opt + optsize + 40 * i)
        sections.append(dict(name=name.rstrip(b"\0").decode("ascii"), rva=va,
                             virtual_size=vs, raw_offset=raw, raw_size=size,
                             entropy=entropy(data[raw:raw + size])))
    result["sections"] = sections

    def offset(rva):
        for s in sections:
            if s["rva"] <= rva < s["rva"] + max(s["virtual_size"], s["raw_size"]):
                return rva - s["rva"] + s["raw_offset"]
        raise ValueError("Unmapped RVA: " + hex(rva))

    def string(rva):
        at = offset(rva)
        return data[at:data.index(b"\0", at)].decode("ascii", errors="replace")

    dd = opt + (112 if is64 else 96)
    exports, exportsize = struct.unpack_from("<II", data, dd)
    result["exports"] = []
    if exports:
        directory = offset(exports)
        ordinalbase, functions, names, eat, nameptr, ordptr = struct.unpack_from("<IIIIII", data, directory + 16)
        labels = {}
        for i in range(names):
            rva = struct.unpack_from("<I", data, offset(nameptr) + 4 * i)[0]
            ordinal = struct.unpack_from("<H", data, offset(ordptr) + 2 * i)[0]
            labels[ordinal] = string(rva)
        for i in range(functions):
            rva = struct.unpack_from("<I", data, offset(eat) + 4 * i)[0]
            if rva:
                result["exports"].append(dict(ordinal=ordinalbase + i, name=labels.get(i),
                                               rva=hex(rva), va=hex(base + rva),
                                               forwarder=string(rva) if exports <= rva < exports + exportsize else None))
    certificate_offset, certificate_size = struct.unpack_from("<II", data, dd + 32)
    result["certificate_table"] = dict(file_offset=hex(certificate_offset), size=certificate_size)
    return result


if __name__ == "__main__":
    result = [inspect(p) for p in sorted((ROOT / "Xigncode").glob("*.xem"))]
    target = OUT / "inventory.json"
    target.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    for item in result:
        print(item["file"], item["format"], item["sha256"], "exports", item.get("exports", []))
    print("Saved", target)
