# สมมติฐาน Current.rev จากการวิเคราะห์ XIGNCODE

อัปเดต 25 พฤศจิกายน 2026: ข้าม computed jump เดิมได้ด้วย CPU model และไปถึง `GetModuleHandleA("kernel32.dll")` โดยยังไม่พบผู้ส่ง HTTP จริง ดู [ผลพิสูจน์ล่าสุด](proof/PROOF_RESULTS_TH.md)

วันที่ 24 พฤศจิกายน 2026 — ผู้ใช้ระบุว่า `xcorona.xem` เป็นโมดูลที่เรียก และตัวเกมเดิมถูกลบแล้ว เป้าหมายรอบนี้คือเสนอสมมติฐานที่ตรวจสอบได้ก่อนติดตั้งเกมกลับมา

## ข้อเท็จจริงที่ตรวจแล้ว

1. Ghidra พบใน `xcorona.xem` ที่ VA `0x10004cb0` ว่ามีการสร้างพาธ `\\xcoronahost.xem`, เรียกตัวช่วยเตรียมไฟล์ และเรียก `CreateProcessW` ด้วย command line รูปแบบ `"%ls" %u` จึงมีทั้งชั้น DLL และโปรเซส host ให้ตรวจ
2. Resource `BINS/155/1033` ใน `xcorona.xem` อยู่ที่ file offset `0x2e524`, ขนาด 6,220,328 bytes และเป็น PE32 executable (COFF flags `0x102`)
3. Version resource ของ executable ภายในระบุ `OriginalFilename=xcoronahost.xem`, FileVersion `2023.3.27.94` และตรวจ Authenticode ได้ Valid
4. SHA-256 ของ host คือ `a52cadd0909aa0a9ff3434d187857c0c53b21e209d7df0a5a9802e4191ba84b2` ตัว `xcorona_x64.xem` ฝัง host ที่มี bytes ตรงกันทุก byte ที่ offset `0x38b24`
5. Host มี sections `.themida` และ `.boot`; entry VA `0x00b8b058` อยู่ใน `.boot` และมีโค้ดคลี่ข้อมูล Ghidra auto-analysis จบแต่พบเพียง 3 functions และ import ที่อ่านได้คือ `GetModuleHandleA` ลักษณะนี้บ่งชี้ว่าผล static ณ จุดนี้ยังเป็นชั้นตัวคลี่/ป้องกันโค้ด ไม่ใช่โค้ดแอปพลิเคชันครบถ้วน
6. ไม่พบ `Current.rev` หรือ `.rev` แบบ ASCII/UTF-16LE ตรง ๆ ใน DLL หรือ host ที่ยังถูกแพ็ก ไม่ใช่หลักฐานว่าไม่มีการเรียก
7. การค้น UTF-16 ที่ประกอบด้วย immediate/register constants แล้ว XOR แบบ key คงที่หรือ key เพิ่มทีละหนึ่ง ยังไม่พบชื่อ revision ใน functions ที่วิเคราะห์ได้ เครื่องมือผ่าน positive control โดยกู้ `x3b:: iex` จาก function `0x10002130` ของ `x3.xem` ได้ ขอบเขตการค้นนี้ไม่ครอบคลุมการสร้างข้อความทุกแบบ

## สมมติฐาน เรียงตามน้ำหนักหลักฐาน

| ข้อ | สมมติฐาน | เหตุผลจากไฟล์ | เกณฑ์ยืนยัน/ตัดออก |
|---|---|---|---|
| H1 — น้ำหนักมากที่สุด | `xcorona.xem` ส่งงานอัปเดตให้ `xcoronahost.xem` และชื่อ revision/เส้นทาง HTTP อยู่ในโค้ดที่คลี่ตอนรัน | ยืนยันว่ามี host ฝังอยู่และมีเส้นทางเปิดโปรเซส; host ยังอยู่ในชั้นป้องกันโค้ด | เมื่อเกิดคำขอ ให้จับ PID และ call stack ถ้าเป็น host และ stack กลับเข้าช่วงโค้ดของ host จะสนับสนุน H1; ถ้าคำขอเกิดก่อน host เริ่มหรืออยู่ใน DLL จะลดน้ำหนัก H1 |
| H2 — ยังเป็นไปได้ | DLL `xcorona.xem` ส่งคำขอเองผ่าน API ที่ resolve ตอนรันหรือส่วน `.vlizer`; host ทำหน้าที่อื่น | DLL มี `.vlizer` และกลไกเรียกฟังก์ชันทางอ้อม; static import list เพียงอย่างเดียวตัดเส้นทางนี้ไม่ได้ | Call stack ของคำขออยู่ในโปรเซสเกมและมี `xcorona.xem+offset` เป็น caller ก่อนเข้า network API |
| H3 — ต้องตรวจคู่กับ H1/H2 | `Current.rev` เป็นขั้นตอนที่สร้างสถานะ revision/รายชื่อไฟล์ก่อนโหลดโมดูล; ข้าม HTTP อย่างเดียวอาจยังเริ่มระบบไม่ได้ | ชุดไฟล์มี archive, payload หลายโมดูล, metadata/MD5 และลำดับ initialization หลายขั้น แต่ยังไม่พบ caller ของ revision จึงยังไม่รู้เงื่อนไขจริง | ตรวจค่าที่ caller ใช้หลัง request และ branch ที่เลือก local data; ต้องแยกว่าเป็น optional check หรือ required initialization |

H3 อาจเกิดร่วมกับ H1 หรือ H2 ได้ ตารางนี้ไม่ใช่ข้อสรุปว่า host เป็นผู้ส่งคำขอจริง

## เป้าหมายแพตช์เมื่อยืนยัน call site

ต้องระบุ module, RVA ของ call/branch, bytes เดิม และสถานะ local ที่ caller ต้องใช้ต่อให้ครบ แล้วเปลี่ยนเฉพาะเส้นทางตรวจ revision ที่จำเป็น พร้อมสร้างสำเนาสำหรับทดสอบ

เกณฑ์ผ่านคือไม่เกิดคำขอ `Current.rev` และ initialization ดำเนินต่อด้วยข้อมูล local ได้ การเปลี่ยนชื่อไฟล์ใน string หรือบังคับให้ downloader คืน success อย่างเดียว ยังไม่ผ่านเกณฑ์นี้

## ต้องดาวน์โหลดตัวเกมกลับมาตอนไหน

ยังไม่จำเป็นสำหรับสมมติฐานและการแกะตัวคลี่ข้อมูลแบบ offline เพิ่มเติม ไฟล์ DLL และ host ที่แยกไว้ยังพอสำหรับงานส่วนนั้น

การพิสูจน์ว่าใครเป็นผู้ส่งคำขอจริง รวมถึงทดสอบว่าแพตช์ยังเริ่มเกมได้ จำเป็นต้องมีไคลเอนต์ FO3 build เดียวกับที่ใช้ชุด XIGNCODE นี้ หรือหลักฐานจากการรันครั้งเดิมที่มี process/module/call stack หรือ memory dump หากกลับมาติดตั้ง ควรเก็บโฟลเดอร์ XIGNCODE เดิมทั้งชุดไว้สำหรับเปรียบเทียบ ไม่ผสม revision ระหว่างการทดสอบ

ขั้นทดสอบที่ให้ข้อมูลชี้ขาดที่สุดคือบันทึกการเริ่มโปรเซสและ request, หยุดที่ network send ของคำขอเป้าหมาย, เก็บ call stack/module RVA และตรวจ branch ของ caller แล้วจึงเลือกจุดแพตช์

## สถานะ

ยังไม่สร้างไฟล์แพตช์ เนื่องจากยังไม่มี call site ของ `Current.rev` ที่ยืนยันแล้ว ไฟล์ต้นฉบับทั้งสี่ยังมี SHA-256 ตรงกับ baseline และไม่ได้โหลด/รันโมดูลเหล่านี้

หลักฐานประกอบ: `xcorona.xem.ghidra.txt`, `BINS_155_1033.bin.ghidra.txt`, `corona-host.json`, `inventory.json`, `signatures.json` และ `*.revision-search.txt`
