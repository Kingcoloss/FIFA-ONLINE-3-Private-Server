"""Extract the host resource from this exact xcorona sample, without loading it."""
import hashlib
import json
from pathlib import Path
import runpy

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
source = (ROOT / "Xigncode" / "xcorona.xem").read_bytes()
if hashlib.sha256(source).hexdigest() != "4aa8e4c0ecd44e075ec6db02425a936059e78436b1feace6c8534f23fd11cb48":
    raise ValueError("Extractor offsets are verified only for the supplied xcorona.xem")
# Resource tree: BINS / 155 / 1033, RVA 0x31124, 6,220,328 bytes.
payload = source[0x2E524:0x2E524 + 6220328]
if payload[:2] != b"MZ" or len(payload) != 6220328:
    raise ValueError("Host resource mismatch")
target = HERE / "runtime" / "corona-resources" / "BINS_155_1033.bin"
target.parent.mkdir(parents=True, exist_ok=True)
target.write_bytes(payload)
inspect = runpy.run_path(str(HERE / "inspect_xigncode.py"))["inspect"]
result = inspect(target)
result.update(resource_path="BINS/155/1033", outer_file_offset="0x2e524",
              original_filename_from_version_resource="xcoronahost.xem")
(HERE / "corona-host.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
print("Host resource extracted:", len(payload), "bytes; SHA256:", result["sha256"])
