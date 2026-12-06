# Continuation checkpoint — 2026-11-25 (Asia/Bangkok)

Goal: prove which XIGNCODE code sends `Current.rev` before constructing a patch. User identified `xcorona.xem` as the calling module. The FO3 client was deleted; no live client/process trace is available. User authorized continuing offline proof and can download the client later if needed.

## Preserved evidence

- `../inventory.json`: hashes and PE inventory of the four original files. Their SHA-256 values remain unchanged.
- `../HYPOTHESES_TH.md`: hypotheses from the first analysis.
- `xcorona.xem.ghidra.txt`: expanded decompilation of resource selection, file comparison/writing, host creation, initialization and API resolvers.
- `corona-imports.json`: actual PE import/IAT references. No direct WinInet/WinHTTP/Winsock import; this does not exclude dynamically resolved networking.
- `xcorona.xem.revision-search.txt`: byte/word stack-constant search supports XOR and ADD; positive control `IsWow64Process` was recovered with ADD key 10. No revision string matched in that search.

## Proven static behavior

- `xcorona` selects embedded `BINS/155/1033`, whose bytes identify signed PE32 executable `xcoronahost.xem`.
- `FUN_10004820` checks existing host size and contents against the embedded bytes.
- `FUN_10004cb0` rewrites the host when that comparison fails, then calls `CreateProcessW` at DLL RVA `0x4f1c`.
- `FUN_100058b0` calls host preparation and `ConnectNamedPipe`. `FUN_10005c30` starts/waits for initialization through `FUN_10005bb0`, then sends initialization data through `FUN_10005150`.
- This proves the DLL/host relationship, not which process sends the HTTP request.

## Offline decoded host

`../decode_host_boot.py` reproduces the decompressor shown by Ghidra. It consumes 2,456,944 bytes at source offset `0x3917ef` and emits exactly `0x3e8000` bytes. Decoded stage SHA-256: `03cb966fbbedbff1fd5f40e459bea58f62a8a10e956b21a85faf8570ca5c643e`.

The decoded stage is at `../runtime/host-themida-stage1.bin`, mapped at VA `0x7a3000`; next entry is `0x7e8e36`. `../OverlayHostStage.java` overlays it in a separate Ghidra analysis copy (`host-full-stage1-view.bin`). No original binary is overwritten.

`host-stage1-reachable.txt` follows 15 statically identified functions, reaches `0x00946949: JMP dword ptr [EAX]`, and has no pending statically resolved functions. The dispatch table starts at `0x009575fd`; initialization relocates 0x50b DWORD entries by image base 0x400000. This stage has no literal ASCII/UTF-16LE `Current.rev`, `.rev` or common HTTP API names.

## Current continuation

`../EmulateHostDispatch.java` models the CPU from entry `0x7e8e36` toward the computed jump. It uses two explicitly synthetic register/stack scenarios. It does not invoke OS APIs, load a driver, or start a native XIGNCODE process.

The first attempt stopped because Ghidra's legacy emulator did not implement LOCK. The script handles only LOCK/UNLOCK markers as no-ops in its single-thread model while retaining memory/register instruction effects. All other unsupported operations remain errors. Flags are initialized explicitly.

Resolved first dispatch in both synthetic scenarios: after 58,647 instructions, `EAX=0x00957821`; the emulated DWORD at that address is `0x007a4f57`. Both scenarios use different initial general registers, return markers and stack addresses, but produce that same destination. Evidence is preserved in `host-first-dispatch-emulation.txt`. This proves the modeled first target, not a live request sender.

Next: inspect `host-stage1-emulation.txt` and the tail of `ghidra.log`. The current script continues past the first target, decodes instructions from emulator bytes as needed, and stops on unknown memory or an OS/CPU environment dependency. It does not fabricate OS API results. Record dependence on synthetic inputs rather than treating the result as a live trace.

## Latest completed result — 2026-11-25

Strict scenarios both stop at `0x007baf3d RDTSC` after 313,777 instructions. With the explicitly documented `model-clock` option, both scenarios reach imported `GetModuleHandleA("kernel32.dll")` after 730,742 instructions, with return address `0x00a68540`. IAT VA `0x007a1048` is bound to two distinct external stop markers; each scenario reaches the corresponding marker. No Windows API is executed or given a fabricated return value. The import marker represents the PE loader's import-resolution boundary, not a loaded Windows DLL.

Current endpoint: actual HTTP sender/call site remains unproven. Next useful live verification needs the same FO3 client build (the user deleted it and offered to download it if needed), process/module load information, and call stack for the actual Current.rev request. See `PROOF_RESULTS_TH.md` for scope, exact RVAs and model assumptions. Do not restart decoding or repeat completed passes without a new reason.

Ghidra wrapper: `../run_ghidra.ps1`; project `../runtime/projects/Xigncode_20261124.gpr`. Runtime products are ignored by Git. Analysis scripts and reports are under the repository, currently untracked. No patch exists yet; HTTP caller remains unproven.

## VM compatibility investigation - 2026-11-25

User additionally asked to analyze allowing VMware Workstation/Fusion and clarified that the goal includes Windows x64 and ARM64. Keep the Current.rev objective; VM acceptance is a separate issue.

Results and platform limitations: `../vm-analysis/VM_ANALYSIS_TH.md`. All CPUID opcodes in the readable `.text` sections map to CRT CPU-feature/FMA initialization, not a proven VM rejection. VMware/Parallels names belong to a sorted 10,978-entry device-vendor table; x3 function 100d6830 uses it to resolve names. Encoded-string search found xhunter device paths in x3 function 10025f1f and xst function 1004641f, with CreateFile/native open and device communication. A QEMU candidate was rejected after checking the actual decoder (it is part of ReleaseSRWLockShared).

No verified VM-rejection branch, ARM64 driver binary, or native VM test is available. Do not claim there is an allow-VM patch or ARM64 support. Further runtime proof needs the same full FO3 client, actual error/log, and driver files if present. Do not repeat completed decoding or raw scans unless a new input warrants it. Native XIGNCODE/driver/game execution and host security-setting changes have not been performed.

### User correction: prior UTM success used a patched build

The user reports that FO3 previously ran without issues under UTM with Windows ARM64, using an already patched XIGNCODE version. BEST (Bitdefender Endpoint Security Tools) deleted that copy; the user explicitly confirms there is no remaining comparison binary. This is user-reported success for that patched configuration, not a test of the original files currently in the repository. Do not ask again for that missing patched copy or infer that a VMware configuration alone will reproduce its behavior.

The ARM64 kernel-driver rule remains a platform constraint, but mandatory driver use in the relevant game path is unproven. Follow the original xhunter device-open callers to determine their role before treating them as an ARM64 launch blocker. Detection by BEST does not by itself establish why the file was detected or whether the verdict was a false positive. No security-product settings or quarantine contents have been changed.

Follow-up saved in `../vm-analysis/driver-callers/x3.xem.ghidra.txt`: direct caller FUN_10033c23 references the device-open function at 10033ec4, stores its result, queries process/architecture information and allocates a 0x70-byte context without an immediate failure return based on that device-open result. This does not prove full driver-free initialization. Other references in FUN_1000a4c2 are function-pointer assignments, not direct calls; the generic report's CALLER label includes all reference types. Decompiler return-type inconsistencies remain, so do not use these reports as patch bytes or a proven driver-optional path.
