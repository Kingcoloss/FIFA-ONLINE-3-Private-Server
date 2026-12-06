# ผลวิเคราะห์ XIGNCODE สำหรับ VMware และ Windows x64 / ARM64

วันที่ 25 พฤศจิกายน 2026 (Asia/Bangkok)

วิเคราะห์จากไฟล์ FO3 ที่ผู้ใช้คัดลอกไว้ โดยใช้ Ghidra 12.2 และตรวจโครงสร้างไบนารี เป้าหมายคือประเมินการแก้ให้ใช้ใน VMware Workstation/Fusion และรักษางานเดิมเรื่อง `Current.rev` ไว้ด้วย

**ผล: ยังไม่พบจุดปฏิเสธ VM ที่ยืนยันได้ จึงยังไม่มีแพตช์ที่ผ่านการพิสูจน์ ผู้ใช้รายงานว่าเคยรันได้ใน UTM / Windows ARM64 ด้วย XIGNCODE ที่แพตช์แล้ว จึงต้องตรวจพฤติกรรมของแต่ละเวอร์ชันก่อนสรุปเรื่อง VM หรือการบังคับใช้ไดรเวอร์**

## ข้อมูลเพิ่มเติมจากผู้ใช้: ชุดแพตช์เคยรันได้บน ARM64

ผู้ใช้ยืนยันว่า OS ใน UTM เป็น Windows ARM64 และ XIGNCODE ที่ใช้ขณะรันได้เป็นเวอร์ชันที่แพตช์แล้ว ต่อมาผู้ใช้แจ้งว่า Bitdefender Endpoint Security Tools (BEST) ลบไฟล์ชุดแพตช์ไปแล้วและไม่มีสำเนาสำหรับเทียบ ข้อมูลนี้เป็นรายงานจากผู้ใช้ ยังไม่มีไฟล์หรือ runtime trace ให้ตรวจซ้ำ

| สภาพแวดล้อม | XIGNCODE | สถานะหลักฐาน |
|---|---|---|
| UTM / Windows ARM64 | เวอร์ชันแพตช์ | ผู้ใช้รายงานว่าเคยรันเกมได้; สำเนาถูก BEST ลบแล้ว |
| UTM / Windows ARM64 | ชุดต้นฉบับในโครงการนี้ | ยังไม่ทดสอบ |
| VMware Fusion / Windows ARM64 | ทั้งสองชุด | ยังไม่ทดสอบ |

ผลที่รายงานสนับสนุนว่ามีชุดซอฟต์แวร์ที่เคยรันได้บน UTM / ARM64 แต่ยังแยกผลของแพตช์ออกจากผลของสภาพแวดล้อม UTM ไม่ได้ จึงไม่ใช่ผลทดสอบผ่านของ XIGNCODE ต้นฉบับ และไม่ยืนยันว่า VMware ใช้ค่า configure ใดแล้วจะผ่าน

สมมติฐานที่ยังเปิดอยู่: ชุดแพตช์อาจเปลี่ยนเส้นทางอัปเดต การตรวจ VM การเริ่มไดรเวอร์ หรือสัญญาการเรียกโมดูล รวมถึงอาจต่าง build จากชุดที่วิเคราะห์ การพบชื่ออุปกรณ์ xhunter ในต้นฉบับเพียงอย่างเดียวยังไม่พิสูจน์ว่าเป็นข้อบังคับก่อนเข้าเกม ข้อความว่าถูก BEST ตรวจจับก็ยังไม่ระบุว่าตรวจจากการแพตช์ ลายเซ็น พฤติกรรม หรือโค้ดส่วนอื่น

เมื่อไม่มีสำเนาชุดแพตช์ การพิสูจน์ต่อใช้ static analysis ของชุดต้นฉบับและผลรันของไคลเอนต์ที่หาได้ภายหลัง ไม่สามารถทำ binary diff กับชุดที่เคยใช้งานได้ในตอนนี้

## หลักฐานจาก Ghidra

Addresses ด้านล่างเป็น VA ในโปรแกรมที่ระบุ ไม่ใช่ file offset; ไฟล์ PE32 ใช้ image base `0x10000000`

| หลักฐาน | ตำแหน่ง | ผลที่พิสูจน์ได้ |
|---|---|---|
| `CPUID` ในส่วน `.text` ของ `xcorona.xem` | `1000823d`, `10008278`, `100082f0` | อยู่ใน `___isa_available_init` ของ Visual C++; เลือกคุณสมบัติ CPU ไม่มีการคืนข้อผิดพลาด VM ในฟังก์ชันนี้ |
| `CPUID` ใน `xcorona_x64.xem` | `__isa_available_init`, `__acrt_initialize_fma3` | เลือกชุดคำสั่ง CPU และ FMA ของ runtime |
| `CPUID` ใน `.text` ของ `x3`, `xst`, `xup` | รายละเอียดใน `*.vm-indicators.txt` | ทั้ง 3 จุดของแต่ละโมดูลอยู่ใน `___isa_available_init` |
| ชื่อ VMware และ Parallels | ตาราง `x3:1028f6e0`, `xst:1027d128` | ตารางจับคู่รหัสผู้ผลิตกับชื่อ 10,978 รายการ เรียงรหัสเพิ่มขึ้นและจบด้วยรหัส 0 |
| ผู้ใช้ตารางชื่อใน `x3` | `FUN_100d6830`; เรียก `FUN_10028a21` | ค้นหารหัสอุปกรณ์ แล้วแปลงชื่อ ASCII เป็น Unicode เพื่อประกอบข้อมูลอุปกรณ์ ไม่พบการปฏิเสธ VMware ในฟังก์ชันนี้ |
| สตริงชื่ออุปกรณ์ไดรเวอร์ที่เข้ารหัส | `x3:FUN_10025f1f`, `xst:FUN_1004641f` | ถอดได้ `\Device\xhunter1` และ `\\.\xhunter1`; โค้ดพยายามเปิดผ่าน native API และ `CreateFileW/A` |
| การสื่อสารกับ handle อุปกรณ์ | `x3:FUN_10024ec6` | มี `WriteFile` และตรวจผลตอบกลับใน assembly; decompiler อนุมาน return type ไม่ครบ จึงใช้อ้างอิงควบคู่กับ assembly |
| ผู้เรียกเปิดอุปกรณ์หนึ่งเส้นทาง | `x3:FUN_10033c23`, reference ที่ `10033ec4` | หลังเรียก `FUN_10025f1f` ยังสอบถามข้อมูล process/architecture และสร้าง context ต่อ ไม่พบการคืนข้อผิดพลาดทันทีจากผลเปิดอุปกรณ์ในฟังก์ชันนี้ |
| รหัสปัญหาอัปเดต | `xup:100043f5`, `10008331` | พบ `0xE0191009` ในโมดูลอัปเดต ไม่ใช่หลักฐานการปฏิเสธ VM |

ตารางผู้ผลิตมี `0x0e0f = VMWare, Inc.`, `0x203a = Parallels, Inc.` และ `0x1d74 = LG Innotek Co., Ltd.` คำว่า Innotek ในจุดนี้จึงเป็นชื่อ LG ไม่ใช่หลักฐาน VirtualBox

การนับ raw bytes `0f a2` ใน `.text` ตรงกับจำนวน CPUID ที่ Ghidra ระบุในทุกโมดูลที่กล่าวถึง ส่วน pattern ใน `.vlizer` หรือ resource อาจเป็นข้อมูลที่เข้ารหัส/บีบอัด ไม่สามารถนับเป็นคำสั่งตรวจ VM ที่ทำงานจริงได้

## การค้นหาสตริงที่ประกอบขณะทำงาน

ใช้ `FindRevisionStrings.java` ตรวจ byte/word stores ใน Ghidra โดย constant propagation และลอง XOR/ADD แบบคีย์คงที่หรือเพิ่ม/ลดทีละ 1 ครอบคลุมชื่อ VMware, VirtualBox, Parallels, Microsoft Hv, QEMU, KVM, VMXh, รหัส E0191003 และ xhunter

Positive controls ยังค้นพบ `x3b:: iex` และ `IsWow64Process`; รอบนี้พบชื่ออุปกรณ์ xhunter ที่เข้ารหัสเพิ่ม จึงไม่อาศัยเพียงการค้น raw strings

พบ candidate `QEMU` ใน `xst:FUN_10048440` แต่เมื่อตรวจ decoder จริงแล้วเป็น false positive: bytes `5f 53 5b 63` ตรงกับ QEMU เมื่อสมมติ ADD14 แต่โค้ดจริงใช้ XOR `0x30` ได้ `ockS` ซึ่งเป็นส่วนหนึ่งของ `ReleaseSRWLockShared` ไม่มีหลักฐานตรวจ QEMU จากจุดนี้

ยังไม่พบสตริง VM ที่ตรวจยืนยันได้หรือ constant `0xE0191003` ในขอบเขตที่อ่านได้ การค้นนี้ไม่ครอบคลุมการเข้ารหัสทุกแบบ โค้ดที่ยังไม่คลาย หรือค่าที่ได้จากไดรเวอร์

## ความเป็นไปได้ตามแพลตฟอร์ม

| เป้าหมาย | สิ่งที่ต้องแก้หรือพิสูจน์ | สถานะ |
|---|---|---|
| Workstation บน Intel/AMD + Windows x64 | หากเกิด VM rejection ต้องตามเส้นทางตรวจจนถึงผู้คืน error; ต้องผ่านอัปเดตและไดรเวอร์ด้วย | ยังไม่พบ branch ที่แพตช์แล้วพิสูจน์ผลได้ |
| Fusion บน Intel Mac + Windows x64 | ตรวจตามเกณฑ์เดียวกับ x64 ข้างต้น | ยังไม่ได้ทดสอบจริง |
| Fusion บน Apple Silicon + Windows 11 ARM64 | ตรวจ user-mode emulation และ interface ของ xhunter; หากต้องโหลดไดรเวอร์ จำเป็นต้องมีไดรเวอร์ ARM64 ที่เข้ากันได้ | การแก้ allow-VM อย่างเดียวไม่เพียงพอที่จะรับรองรองรับ ARM64 |

Broadcom ระบุว่า Fusion บน Apple Silicon ใช้ guest OS แบบ ARM64 ไม่สามารถเปลี่ยนให้รัน Windows x64 guest ได้ด้วยแพตช์เกม ส่วน Microsoft ระบุว่า Windows 11 ARM64 จำลองแอป x86/x64 ใน user mode ได้ แต่ไม่จำลอง kernel driver

ไฟล์ที่ตรวจมี PE machine `0x014c` (x86) และ `0x8664` (x64) ไม่พบ PE ARM64 ที่ระบุได้จาก headers ที่อ่านได้ ทั้ง `xcorona` รุ่น x86 และ x64 ฝัง host executable รุ่น x86 เหมือนกัน ข้อสังเกตนี้ไม่ได้ห้าม user-mode emulation บน ARM64

ยังไม่มี `xhunter1.sys` ที่ถอดออกมาและยืนยัน machine type ได้ จึงยังไม่สรุปสถาปัตยกรรมไดรเวอร์หรือสรุปว่าทุกเส้นทางจำเป็นต้องโหลดมัน การเปิด device ที่พบพิสูจน์ว่ามี kernel interface ให้ตรวจต่อ ไม่ใช่หลักฐานว่าได้โหลดไดรเวอร์สำเร็จแล้ว

ตรวจผู้เรียกเพิ่มเติมหลังผู้ใช้ยืนยันเรื่องชุดแพตช์: `FUN_10033c23` เตรียม pointer ของ Windows API หลายตัว เช่น `NtQueryInformationProcess`, `NtReadVirtualMemory` และ `NtOpenProcess` จากนั้นเก็บผล `FUN_10025f1f` ก่อนสอบถามข้อมูล process/architecture และสร้าง context ขนาด `0x70` bytes ต่อ ยังไม่พบเงื่อนไขหยุดทันทีจากผลเปิดอุปกรณ์ในฟังก์ชันนี้ อย่างไรก็ดี ยังไม่ได้ยืนยันว่า context ที่สร้างได้จะทำให้ initialization และเกมเพลย์ผ่านครบทุกขั้น

หลักฐานอยู่ใน `driver-callers/x3.xem.ghidra.txt` ข้อความ `CALLER` ใน script รุ่นนี้เป็นรายการ cross-reference ซึ่งอาจรวมการเก็บ function pointer เช่นใน `FUN_1000a4c2` ไม่ใช่คำสั่ง CALL ทุกจุด ชนิดคืนค่าที่ decompiler แสดงของฟังก์ชันเปิดอุปกรณ์ก็ยังไม่สอดคล้องกันระหว่างรายงาน จึงยังไม่ใช้เป็นหลักฐานว่ามี driver fallback ที่ใช้งานได้จริงหรือเป็นจุดแพตช์

## ความสัมพันธ์กับ Current.rev

Wellbia แยก `0xE0191003` เป็นปัญหาการรันใน virtual environment และ `0xE0191009` เป็นปัญหาอัปเดต จึงไม่อาจถือว่าการยอมให้ VM จะทำให้ปัญหา `Current.rev` หายไป

ผลก่อนหน้านี้ยืนยันว่า `xcorona` ตรวจและเขียน `xcoronahost.xem` จาก resource แล้วสั่งเปิด process; host ยังมีชั้นโค้ดป้องกันที่คลายได้ไม่ครบ ส่วน `.vlizer`/`.themida` เป็นหลักฐานของการป้องกันโค้ด ไม่ใช่หลักฐานว่ามี branch ห้าม hardware VM อยู่ตรงนั้น

การจำลอง CPU แบบ offline ก่อนหน้านี้หยุดที่ imported `GetModuleHandleA("kernel32.dll")` โดยไม่ได้เรียก Windows API จริง ยังไม่พิสูจน์ผู้ส่ง HTTP `Current.rev` หรือผู้ตัดสินปฏิเสธ VM ดู `../proof/PROOF_RESULTS_TH.md`

## สิ่งที่จำเป็นสำหรับการพิสูจน์ต่อ

งาน static analysis ต่อได้จากต้นฉบับที่มีอยู่ ส่วนการทดสอบจริงต้องนำไคลเอนต์ FO3 กลับมาให้มี `fifazf.exe`, DLL/launcher ที่เกี่ยวข้อง, โฟลเดอร์ XIGNCODE ครบชุด และไฟล์ไดรเวอร์หากมี แล้วบันทึกว่า build ตรงกับชุดที่วิเคราะห์หรือไม่ ไม่ต้องติดตั้ง Ghidra เพิ่ม และปัจจุบันไม่มีชุดแพตช์เก่าให้ทำ binary diff

1. เก็บ hash และเวอร์ชันของชุดที่รันจริง แล้วบันทึก error/log ใน Windows x64 guest ก่อน เพื่อแยก update failure, VM rejection และ driver failure
2. ถ้าเกิด `0xE0191003` จริง ให้ตาม call stack และโมดูลที่คืน error จนเชื่อม detector → decision → failure ได้ การพบชื่อ VMware หรือ CPUID เพียงอย่างเดียวยังไม่เป็นเกณฑ์แพตช์
3. ประเมิน ARM64 จากไดรเวอร์จริงและ interface ที่เกมจำเป็นต้องใช้ ก่อนเลือกว่าจะใช้ส่วน user mode เดิมผ่าน emulation ได้เพียงใด
4. ยืนยันผลแยกแต่ละเป้าหมายจนผ่านอัปเดต การเริ่ม XIGNCODE และการเข้าเซิร์ฟเวอร์ local; ยังไม่ถือว่าผ่านจากการปิด popup หรือเปลี่ยนค่ารหัส error อย่างเดียว

รอบนี้ไม่แก้ไบนารีต้นฉบับ ไม่สร้างแพตช์ ไม่เปิดเกม/ไดรเวอร์จริง และไม่เปลี่ยนการตั้งค่าป้องกันของเครื่อง หลักฐาน hash และผลตรวจอยู่ใน `validation.json`

## หลักฐานและการทำซ้ำ

- `*.vm-indicators.txt`: instruction context, CPUID functions และ decompilation
- `vendor-report/x3.xem.ghidra.txt`: ผู้ใช้ตารางชื่อผู้ผลิตและ helper
- `driver-report/x3.xem.ghidra.txt`: การเปิด/สื่อสารกับ device
- `driver-callers/x3.xem.ghidra.txt`: ผู้เรียกเปิดอุปกรณ์และการเตรียม context
- `encoded-strings/*.revision-search.txt`: candidates และ functions ที่ประกอบสตริง
- `vendor-tables.json`, `vendor-references.json`, `decoded-candidates.json`: ตารางและผลตรวจ candidate
- `raw-cpuid.json`, `architecture-scan.json`, `string-scan.json`, `raw-markers.json`: ผลสแกนไบนารี

สแกน instruction listing ซ้ำจาก repository root ด้วย project เดิม:

```powershell
& .\analysis\xigncode\run_ghidra.ps1 -process -noanalysis `
  -scriptPath "$PWD\analysis\xigncode" `
  -postScript VmIndicators.java "$PWD\analysis\xigncode\vm-analysis"
```

รอบ encoded strings ใช้ script เดิมที่เพิ่ม optional target arguments; รายการ target และคำสั่งจริงบันทึกใน `encoded-strings/ghidra.log` ข้อความ ERROR จากการลอง `-process '*'` ครั้งแรกอยู่ใน log เก่า; รอบที่ใช้ `-process` โดยไม่มี filename และรอบ targeted reports สำเร็จแล้ว

## เอกสารผู้ผลิตที่ตรวจวันที่ 25 พฤศจิกายน 2026

- Wellbia: [XIGNCODE FAQ](https://faq.wellbia.com/index_en.html) — ความหมายรหัส VM/update และ xhunter1.sys
- Microsoft: [How emulation works on Arm](https://learn.microsoft.com/en-us/windows/arm/apps-on-arm-x86-emulation) — user mode emulation และข้อกำหนด ARM64 สำหรับ kernel components
- Broadcom: [Features of Windows 11 VM on Mac with Intel vs. Apple silicon](https://knowledge.broadcom.com/external/article/315609/features-of-windows-11-vm-on-vmware-fusi.html) — guest architecture ของ Fusion
- Microsoft: [Feature and Interface Discovery](https://learn.microsoft.com/en-us/virtualization/hyper-v-on-windows/tlfs/feature-discovery) — CPUID leaf 1 ECX bit 31 และ hypervisor leaves; ใช้เป็นเกณฑ์แยกการตรวจ hypervisor จาก CPU feature dispatch ไม่ใช่หลักฐานว่าชุดนี้ใช้วิธีดังกล่าว
