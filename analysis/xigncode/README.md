# Xigncode: Ghidra analysis, 24 November 2026

ผลพิสูจน์ต่อวันที่ 25 พฤศจิกายน 2026: [PROOF_RESULTS_TH.md](proof/PROOF_RESULTS_TH.md) และ [checkpoint สำหรับทำต่อ](proof/PROGRESS.md)

เป้าหมาย: ระบุจุดเรียก `Current.rev` และทำแพตช์เฉพาะเส้นทางอัปเดตสำหรับ FO3 Local Server

ผู้ใช้ยืนยันว่าไฟล์ใน `Xigncode` คัดลอกจาก FO3 ที่กำลังทดสอบ แม้ข้อมูลภายในจะระบุ `FIFAOnline4_VN.dna` จึงไม่ใช้ชื่อนี้สรุปว่าเป็นไฟล์ผิดชุด

อัปเดต: ผู้ใช้ระบุว่า `xcorona.xem` เป็นโมดูลที่เรียก `Current.rev` และลบตัวเกมไปแล้ว จึงขอสมมติฐานก่อนติดตั้งใหม่ ดูข้อเท็จจริง การจัดลำดับสมมติฐาน และเกณฑ์พิสูจน์ใน [HYPOTHESES_TH.md](HYPOTHESES_TH.md)

## หลักฐานไฟล์ต้นฉบับ

| ไฟล์ | ขนาด (bytes) | โครงสร้าง | Authenticode ที่ตรวจได้ |
|---|---:|---|---|
| x3.xem | 3,605,360 | PE32, .vlizer | Valid |
| xcorona.xem | 7,056,896 | PE32, .vlizer | Valid |
| xcorona_x64.xem | 7,481,576 | PE32+, .vlizer | Valid |
| xnina.xem | 1,417,216 | archive, decoded magic `Must` | ไม่ใช่ PE ที่ provider นี้ตรวจลายเซ็นได้ |

สามไฟล์ PE มี FileVersion `2023.3.27.94` ตาม version resource รายละเอียด SHA-256, PE sections และ exports อยู่ใน `inventory.json`; ผลลายเซ็นอยู่ใน `signatures.json`

ไม่พบ `Current.rev`, `.rev`, `patchreal` หรือ `goplay` แบบ ASCII/UTF-16LE ตรง ๆ ในไฟล์ต้นฉบับทั้งสี่ การไม่พบข้อความไม่ได้พิสูจน์ว่าไม่มีการเรียก เพราะโปรแกรมประกอบและถอดข้อความตอนรัน

## xnina.xem

ถอดส่วนหัวด้วย DWORD XOR: `word[n] ^ (0x7473754D + n)` พบ records 68 bytes และ allocation tables ที่ระบุ sectors ขนาด 4,096 bytes แยก payload ได้ครบและตรวจ MD5 กับค่าที่บันทึกใน archive ผ่านทุกไฟล์

ตรวจ DWORD checksum ของ header 0xa10 bytes ผ่านด้วย: `~sum(DWORDs) & 0xffffffff == 0` ตรงกับโค้ด `0x10016941` ที่ Ghidra decompile ได้

| Payload | ขนาด (bytes) | Allocation sector | Stored MD5 |
|---|---:|---:|---|
| xdna.xem | 5,513 | 2 | 8522d031031d57dcff8bb2d45f8317e8 |
| splash.xem | 106,419 | 5 | 1aabd2b91b55342d7696c1115683bbfd |
| xup.xem | 84,640 | 32 | 6cc8cba66c01bcc503b9b55bd8d4bbbc |
| xst.xem | 1,191,304 | 54 | e32ec95cc5fd0ad2c28f3d87e2656649 |

`xdna.xem` มีชื่อ `FIFAOnline4_VN.dna` ที่ต้นไฟล์; `splash.xem` เริ่มด้วย BMP magic ส่วน `xup.xem` และ `xst.xem` เริ่มด้วย `Lomx` รายละเอียด payload อยู่ใน `xnina-contents.json`

## Lomx: ขั้นตอนที่ยืนยันจาก Ghidra

Addresses ต่อไปนี้เป็น VA ของ `x3.xem` เมื่อ image base = `0x10000000`

| Address | หน้าที่ที่ตรวจพบ |
|---|---|
| 0x100b24ba | ตรวจ magic `Lomx` และเตรียมข้อมูล PE สำหรับโหลด |
| 0x100b2147 | ถอดข้อมูลด้วย key 2 words แล้ว 4 words ก่อนเรียก LZMA |
| 0x10013b78 | วนถอดข้อมูลจาก index ท้ายมาหาต้น |
| 0x10013af3 | word type 0x1000 สลับไบต์; type 0x2000 ทำ XOR |
| 0x1004fa8f | อ่าน/ถอดส่วนหัว archive และตรวจ checksum |
| 0x1004fc6e | เขียนส่วนหัว archive พร้อม checksum และ XOR |

ผลถอด LZMA และสร้าง DOS header จำลองสำหรับ static analysis:

| Payload | Decoded bytes | DOS header จำลอง | ตรวจขอบเขต PE sections |
|---|---:|---:|---|
| xup.xem | 201,472 | 256 | ผ่านทุก section |
| xst.xem | 2,920,656 | 304 | ผ่านทุก section |

ตัวอ่าน native กำหนด output limit จาก header จึงใช้ limit เดียวกันในการถอด ไม่ได้อาศัย LZMA EOF marker รายละเอียดอยู่ใน `lomx-decoded.json`

ไฟล์ `*.analysis.pe` เป็นตัวแทนสำหรับ Ghidra ซึ่งสร้าง DOS header จำลองขึ้นมา ไม่ใช่ไฟล์แพตช์สำหรับติดตั้งหรือรัน

## ขอบเขตการตรวจ

- ใช้ Ghidra 12.2 headless และ Java 27 วิเคราะห์ไฟล์ ไม่ได้รัน DLL, ติดตั้ง driver หรือเปิดเกม
- `x3.xem` auto-analysis รอบแรกชนเวลา 180 วินาที ข้อมูลนี้จึงไม่ใช่การวิเคราะห์ครบทุกเส้นทาง
- `xcorona`, `xcorona_x64`, `xup` และ `xst` auto-analysis จบโดยไม่ชนเวลา
- เก็บ decompile, imports, exports และ cross-references ใน `*.ghidra.txt`
- ตรวจข้อความที่ประกอบบน stack เพิ่มเติมด้วย `FindRevisionStrings.java` โดยใช้ constant propagation ของ Ghidra
- แยกและวิเคราะห์ host ที่ฝังใน `xcorona` แล้ว: `xcoronahost.xem` ขนาด 6,220,328 bytes, `.themida`/`.boot`, entry `0x00b8b058`; Ghidra พบ 3 functions ขณะยังอยู่ในรูปที่ถูกป้องกันโค้ด ดู `corona-host.json` และ `BINS_155_1033.bin.ghidra.txt`

## เครื่องมือและการทำซ้ำ

จาก repository root:

```powershell
python -I .\analysis\xigncode\inspect_xigncode.py
python -I .\analysis\xigncode\extract_xnina.py
python -I .\analysis\xigncode\decode_lomx.py
python -I .\analysis\xigncode\extract_corona_host.py
```

`run_ghidra.ps1` เป็น wrapper ของ Ghidra headless ในเครื่องนี้ ใช้ project ที่ `runtime\projects\Xigncode_20261124.gpr` และรับ headless arguments ต่อท้าย `runtime` เก็บข้อมูลที่สร้างซ้ำได้และถูก ignore จาก Git

## สถานะแพตช์

ยังไม่สร้างแพตช์: ต้องยืนยัน call site ของ `Current.rev` และเส้นทางที่ใช้ข้อมูล local ต่อได้ก่อน ไฟล์ต้นฉบับยังไม่มีการเปลี่ยนแปลง
