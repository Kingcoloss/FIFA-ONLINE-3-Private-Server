# ผลพิสูจน์ XIGNCODE — 25 พฤศจิกายน 2026

## ผลที่ได้

ข้ามจุดที่ static analysis เดิมหยุดได้แล้ว และติดตามโค้ด host ด้วย CPU model ไปถึงการเตรียมเรียก `GetModuleHandleA("kernel32.dll")` ได้ แต่ยังไม่ถึงส่วนสร้างหรือส่ง `Current.rev` จึงยังไม่ยืนยันผู้ส่ง HTTP และยังไม่สร้างแพตช์

ผลนี้มาจากการอ่านไฟล์และจำลอง CPU ใน Ghidra ไม่มีการเปิดเกม รัน native XIGNCODE หรือเรียก Windows API จากโมดูลจริง ไฟล์ต้นฉบับทั้งสี่มี SHA-256 ตรงกับ baseline

## ข้อเท็จจริงที่มีหลักฐาน

| ประเด็น | ผลและหลักฐาน |
|---|---|
| DLL เตรียมและเปิด host | `xcorona.xem` เลือก resource, ตรวจ/เขียน `xcoronahost.xem` และเรียก `CreateProcessW` ที่ DLL RVA `0x4f1c` |
| มีการสื่อสารกับ host | เส้นทางเริ่มต้นที่ `FUN_100058b0` เปิด host แล้วเรียก `ConnectNamedPipe`; `FUN_10005150` ส่งข้อมูลเริ่มต้นผ่านอินเทอร์เฟซการสื่อสาร |
| host ภายนอกถูกตรวจเทียบ resource | `FUN_10004820` ตรวจทั้งขนาดและเนื้อหา; เส้นทาง `FUN_10004cb0` เขียน host ใหม่เมื่อผลเปรียบเทียบไม่ตรง ดังนั้นการแก้ host ภายนอกเพียงไฟล์เดียวจะถูกเขียนทับเมื่อผ่านเส้นทางนี้ |
| ถอดข้อมูล host ชั้นแรก | ได้ 4,096,000 bytes ตามขนาด `.themida`; SHA-256 `03cb966fbbedbff1fd5f40e459bea58f62a8a10e956b21a85faf8570ca5c643e` |
| จุดหยุด static เดิม | ไล่ได้ 15 functions แล้วถึง `0x00946949: JMP dword ptr [EAX]` |
| คำนวณ jump ใน CPU model | ทั้งสองชุดให้ `EAX=0x00957821` และปลายทาง `0x007a4f57` หลัง 58,647 instructions |
| จุดอ่านเวลา CPU | โมเดลที่ไม่กำหนดนาฬิกาหยุดก่อน `RDTSC` ที่ `0x007baf3d` หลัง 313,777 instructions เหมือนกันทั้งสองชุด |
| ผลจากนาฬิกาจำลอง | เมื่อกำหนดนาฬิกาสองแบบ ทั้งสองชุดผ่านถึง import `GetModuleHandleA`, อ่าน argument ได้ `kernel32.dll` และมี return address `0x00a68540` หลัง 730,742 instructions |

การพบเส้นทาง DLL → host และ Named Pipe ยังไม่เท่ากับพิสูจน์ว่า host เป็นผู้ส่ง `Current.rev` จริง

## วิธีทดสอบและข้อจำกัดของแบบจำลอง

ใช้ `EmulateHostDispatch.java` กับ Ghidra project copy ที่ overlay ข้อมูลคลี่แล้วไว้ที่ VA `0x007a3000` โดยเริ่มที่ `0x007e8e36`

| Input | ชุด 0 | ชุด 1 |
|---|---|---|
| Stack base | `0x20000000` | `0x21000000` |
| General registers เริ่มต้น | ศูนย์ | synthetic constants ต่างกันแต่ละ register |
| Return marker | `0x0badf00d` | `0x0defaced` |
| นาฬิกาในรอบ model-clock | base `0x100000000`, เพิ่ม 1 ต่อ modeled instruction | base `0x900000000`, เพิ่ม 100 ต่อ modeled instruction |
| Marker ของ GetModuleHandleA import | `0x70001000` | `0x71001000` |

- โมเดลทำงานแบบ single thread: จัดการเฉพาะ LOCK/UNLOCK markers เป็น no-op โดยยังจำลองผล memory/register ของ instruction จริงต่อ
- ตั้ง flags ไว้ชัดเจน และหยุดเมื่ออ่าน memory/register ที่ไม่ได้กำหนดหรือพบ dependency ที่ยังไม่จำลอง
- โหมด strict หยุดก่อนคำสั่งเวลา/CPU/OS dependency โหมด model-clock กำหนดเฉพาะค่าคืนของ RDTSC ตามตาราง ไม่ได้อ้างว่าเป็นเวลาของเครื่องจริง
- การให้ import marker มีไว้ทดสอบการไหลของ address และหยุดที่ขอบเขต API เท่านั้น ไม่มี stub ที่คืนค่าแทน GetModuleHandleA
- ค่าใน IAT ที่ VA `0x007a1048` ถูกเปลี่ยนใน emulator memory เป็น marker คนละค่าในแต่ละชุด โค้ดจบที่ marker ที่สัมพันธ์กันและมี argument `kernel32.dll` ตรงกัน จึงแยกได้ว่าขอบเขตนี้คือ import ดังกล่าว ไม่ใช่แค่ address ที่บังเอิญตรงกับข้อมูล import
- ค่าทั้งสองชุดที่ให้ผลตรงกันรองรับเฉพาะเส้นทางและ inputs ที่ทดสอบ ไม่ได้พิสูจน์ว่าโค้ดไม่มี branch ที่ขึ้นกับ process/environment อื่น

## ส่วนที่ยังไม่พิสูจน์

1. PID และ module ที่ส่ง HTTP request `Current.rev` จริง
2. module RVA ของคำสั่งเรียกหรือ branch ที่ควรแพตช์
3. ข้อมูล revision/local state ที่ caller ต้องใช้ต่อหลังการตรวจอัปเดต
4. ผลต่อการเริ่มเกมเมื่อข้าม request

จุดปัจจุบันต้องอาศัยข้อมูล Windows module ที่โหลดอยู่เพื่อดำเนินต่ออย่างตรงกับ process จริง การสร้างแบบจำลอง Windows API/loader เพิ่มยังไม่เป็นหลักฐานว่าเกิด HTTP request ในเกมจริง

## ขั้นพิสูจน์กับไคลเอนต์จริง

ใช้ FO3 build เดิมที่ผู้ใช้เคยทดสอบ พร้อมเก็บชุด XIGNCODE ต้นฉบับไว้เปรียบเทียบ SHA-256 แล้วเก็บข้อมูลต่อไปนี้ก่อนเลือกจุดแพตช์:

1. พาธและ version/hash ของ `fifazf.exe`, ชุด XIGNCODE และ host ที่ถูกแยกออกมา
2. PID, parent PID, module load addresses และ command line ของ host ตอน DLL เรียก `CreateProcessW`
3. Call stack และ module RVA ตอนสร้าง/ส่ง URL ที่มี `Current.rev`; การจับ packet อย่างเดียวไม่บอก call site ในไบนารี
4. เงื่อนไขและข้อมูลที่ caller ใช้หลัง request เพื่อแยก optional update check ออกจาก required initialization

จุดอ้างอิงต่อไปนี้ใช้กับ sample ที่วิเคราะห์ โดยคำนวณ address ตอนรันจาก module base + RVA:

| Module | RVA | จุดตรวจ |
|---|---|---|
| xcorona.xem | `0x4f1c` | ก่อนเรียก CreateProcessW เพื่อบันทึก command line/host |
| xcoronahost.xem | `0x3e8e36` | จุดเข้าหลังคลี่ชั้นแรก |
| xcoronahost.xem | `0x546949` | computed dispatch ที่แบบจำลองคำนวณปลายทางได้ |
| xcoronahost.xem | `0x3baf3d` | RDTSC ที่โมเดล strict หยุด |
| xcoronahost.xem | `0x668540` | return address ที่อ่านได้ตรงกันตอนถึง GetModuleHandleA ในโมเดล |

ตารางนี้เป็นจุดตรวจเพื่อพิสูจน์ลำดับการทำงาน ไม่ใช่รายการจุดแพตช์

## ทำซ้ำ

จาก repository root หลังสร้าง project/overlay ตามไฟล์เดิมแล้ว:

```powershell
.\analysis\xigncode\run_ghidra.ps1 -process host-full-stage1-view.bin -noanalysis -scriptPath "$PWD\analysis\xigncode" -postScript EmulateHostDispatch.java "$PWD\analysis\xigncode\proof"
.\analysis\xigncode\run_ghidra.ps1 -process host-full-stage1-view.bin -noanalysis -scriptPath "$PWD\analysis\xigncode" -postScript EmulateHostDispatch.java "$PWD\analysis\xigncode\proof" model-clock
```

หลักฐาน: `host-first-dispatch-emulation.txt`, `host-stage1-emulation.txt`, `host-stage1-clock-model.txt`, `host-stage1-reachable.txt`, `host-stage1.json`, `xcorona.xem.ghidra.txt` และ `corona-imports.json`
