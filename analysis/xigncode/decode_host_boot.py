"""Reproduce the host's first decompression layer as data processing only.

Ghidra entry 0x00b8b058 and setup 0x00b8b1a8 select a stream at
0x00b8b1ef and destination 0x007a3000, then jump to 0x007e8e36.
No instructions from the supplied executable are executed by this script.
"""
import hashlib
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
SOURCE = HERE / "runtime" / "corona-resources" / "BINS_155_1033.bin"
STREAM_OFFSET = 0x3917EF
DESTINATION = 0x7A3000
NEXT_ENTRY = 0x7E8E36
OUTPUT_LIMIT = 0x3E8000


def depack(data):
    at = 0
    tag = 0
    output = bytearray()

    def byte():
        nonlocal at
        if at >= len(data):
            raise ValueError("Compressed input exhausted")
        value = data[at]
        at += 1
        return value

    def bit():
        nonlocal tag
        carry = tag >> 7
        tag = (tag << 1) & 0xFF
        if not tag:
            value = byte()
            carry = value >> 7
            tag = ((value << 1) | 1) & 0xFF
        return carry

    def gamma():
        value = 1
        while True:
            value = (value << 1) | bit()
            if value > OUTPUT_LIMIT:
                raise ValueError("Gamma exceeds section bound")
            if not bit():
                return value

    def copy(distance, count):
        if not 0 < distance <= len(output) or len(output) + count > OUTPUT_LIMIT:
            raise ValueError(f"Invalid back-reference: distance={distance}, count={count}, output={len(output)}")
        for _ in range(count):
            output.append(output[-distance])

    output.append(byte())
    last_distance = 0
    after_match = False
    while True:
        if not bit():
            if len(output) >= OUTPUT_LIMIT:
                raise ValueError("Literal exceeds output section bound")
            output.append(byte())
            after_match = False
        elif not bit():
            distance = gamma() - (1 if after_match else 2)
            if distance == 0:
                copy(last_distance, gamma())
            else:
                distance = ((distance - 1) << 8) | byte()
                count = gamma()
                if distance >= 32000 or distance < 128:
                    count += 2
                elif distance >= 1280:
                    count += 1
                copy(distance, count)
                last_distance = distance
            after_match = True
        elif not bit():
            value = byte()
            distance = value >> 1
            if not distance:
                return bytes(output), at
            copy(distance, 2 + (value & 1))
            last_distance = distance
            after_match = True
        else:
            distance = 0
            for _ in range(4):
                distance = (distance << 1) | bit()
            if distance:
                copy(distance, 1)
            else:
                if len(output) >= OUTPUT_LIMIT:
                    raise ValueError("Zero byte exceeds output section bound")
                output.append(0)
            after_match = False


if __name__ == "__main__":
    source = SOURCE.read_bytes()
    if hashlib.sha256(source).hexdigest() != "a52cadd0909aa0a9ff3434d187857c0c53b21e209d7df0a5a9802e4191ba84b2":
        raise ValueError("Unexpected host sample")
    stage, consumed = depack(source[STREAM_OFFSET:0x5E9600])
    target = HERE / "runtime" / "host-themida-stage1.bin"
    target.write_bytes(stage)
    markers = {}
    for name in ("current.rev", ".rev", "wininet", "winhttp", "GetProcAddress", "LoadLibrary", "http://", "https://"):
        for encoding in ("ascii", "utf-16le"):
            markers[name + ":" + encoding] = [hex(m.start() + DESTINATION) for m in re.finditer(
                re.escape(name.encode(encoding)), stage, re.I)]
    result = dict(source_sha256=hashlib.sha256(source).hexdigest(), stream_file_offset=hex(STREAM_OFFSET),
                  stream_va="0xb8b1ef", compressed_bytes_consumed=consumed, decoded_size=len(stage),
                  output_base=hex(DESTINATION), next_entry=hex(NEXT_ENTRY),
                  next_entry_in_output=DESTINATION <= NEXT_ENTRY < DESTINATION + len(stage),
                  sha256=hashlib.sha256(stage).hexdigest(), markers=markers)
    (HERE / "proof" / "host-stage1.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result))
