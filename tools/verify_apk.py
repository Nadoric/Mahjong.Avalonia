"""Verify packaged Android native libraries and write a compact report."""
from pathlib import Path
import hashlib
import json
import struct
import sys
import zipfile

apk = Path(sys.argv[1]).resolve()
report_path = Path(sys.argv[2]).resolve()
native = []
problems = []
with zipfile.ZipFile(apk) as archive:
    names = archive.namelist()
    if "classes.dex" not in names or "AndroidManifest.xml" not in names:
        raise SystemExit("APK is missing DEX or manifest")
    for name in names:
        if not name.endswith(".so"):
            continue
        data = archive.read(name)
        if data[:4] != b"\x7fELF":
            problems.append(name + ": not ELF")
            continue
        endian = "<" if data[5] == 1 else ">"
        is64 = data[4] == 2
        phoff = struct.unpack_from(endian + ("Q" if is64 else "I"), data, 32 if is64 else 28)[0]
        entry_size, count = struct.unpack_from(endian + "HH", data, 54 if is64 else 42)
        alignments = []
        for index in range(count):
            start = phoff + index * entry_size
            kind = struct.unpack_from(endian + "I", data, start)[0]
            if kind != 1:
                continue
            offset = struct.unpack_from(endian + ("Q" if is64 else "I"), data, start + (8 if is64 else 4))[0]
            address = struct.unpack_from(endian + ("Q" if is64 else "I"), data, start + (16 if is64 else 8))[0]
            alignment = struct.unpack_from(endian + ("Q" if is64 else "I"), data, start + (48 if is64 else 28))[0]
            alignments.append(alignment)
            if alignment < 16384 or offset % 16384 != address % 16384:
                problems.append(name + ": PT_LOAD is not 16 KB compatible")
        native.append({"file": name, "loadAlignments": alignments})
    stores = [name for name in names if name.endswith("libassembly-store.so")]
    if not stores:
        problems.append("Missing packaged assembly store")

report = {
    "apk": str(apk),
    "bytes": apk.stat().st_size,
    "sha256": hashlib.sha256(apk.read_bytes()).hexdigest(),
    "nativeLibraryCount": len(native),
    "nativeLibraries": native,
    "issues": problems,
    "deviceTest": "Not performed: no Android device or emulator connected."
}
report_path.write_text(json.dumps(report, indent=4) + "\n", encoding="utf-8")
if problems:
    raise SystemExit("\n".join(problems))
print("PASS APK contents and", len(native), "native libraries with 16 KB ELF alignment")
print("SHA-256:", report["sha256"])
