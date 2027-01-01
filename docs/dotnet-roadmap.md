# Roadmap: .NET 10 private server (plan item 4)

_Updated 2027-01-01. Status: **accepted by the user; phase A done except S3**, on the branch
`dotnet-version`: clean-out, solution, `compose.yaml` with PostgreSQL and CI are built and merged
(PR #3). Spikes answered yes: S1 identity, S2 TLS (section 2), S4 extra growth (section 4), S5 Docker
on CNNB886 (section 5). A Rank and a League match are recorded as golden data. The user put S3 =
M0 (two clients) off to the start of phase F ([phase-a-spikes.md](phase-a-spikes.md)). Phase B is
in progress ([phase-b.md](phase-b.md)). Written from
`develop` at `44d2217` (local PC, 2 docs commits ahead of GitHub at the time). Estimates in this
page are guesses, marked "(guess)". Every claim is marked either **seen** (in the code, logs or
client data, with the place) or **assumed** (not checked)._

Language note: the user reads Thai, so the review summary at the end is in Thai; the body stays
in English like the other pages in `docs/`, so any model can pick it up.

## 1. What is decided (user, 2026-12-26)

| Decision | Detail |
|---|---|
| Language | .NET 10 for both server and launcher (Rust considered and dropped) |
| Database | PostgreSQL through EF Core + Npgsql |
| Launcher | desktop app, MAUI Blazor, picks the client folder |
| Server | containerised |
| Architecture | Clean Architecture (Domain, Application, Infrastructure, hosts); no MediatR (licence) |
| Branch | a long-lived branch off `develop`; nothing of item 4 lands on `develop` |
| Python | none is called on the new branch: no YARP forward to `http_config.py`, no `prepare.py`, no Python tools. Python on `develop` stays as the **porting reference** and the source of golden data |
| `develop` | unchanged; the user keeps playing on `play.bat` there until the new branch passes the phase B check |
| Branch name | `dotnet-version` (user, 2026-12-26) |
| Deployment | one server, configured at deploy time as **Solo** (one player, virtual managers, as today) or **Private** (accounts, real players) (user, 2026-12-26) |
| Reach | Private mode over the LAN **and the Internet** (user, 2026-12-26) |
| Save | the current save moves to PostgreSQL (user, 2026-12-26): a one-time `state.json` importer |
| Story Mode in the game | the player is written into the client's own card data, so stats, height, body and name are the real ones in a match (user asked, 2026-12-26; section 4) |

Branch: `dotnet-version`, created 2026-12-26 from `develop` (`44d2217`) plus this roadmap. Work reaches it through small PRs from short
branches, Conventional Commits, and a `CHANGELOG.md` started on that branch.

## 2. Client protocol compatibility

| Channel | How the client finds it | Seen | .NET today | For a container / another PC |
|---|---|---|---|---|
| HTTPS REST, `APSEODESK172:443` | host name and port built into `fifazf.exe`; the hosts file maps the name | libcurl 7.48.0 with OpenSSL 1.0.1c built into the exe (read from its memory dump, 2026-12-26; this page said WinINet before), HTTP/1.1; it checks no certificate, so a self-signed one is accepted without being installed in a trust store; gzip request bodies (`http_config.py` `_respond`) | Kestrel TLS front reached the lobby (Phase 1, PR #1) | each player's PC needs `<server IP> APSEODESK172` in its hosts file; 443 cannot move |
| JSON shapes | — | wrong shapes crash the client (`[]` vs `{}`, missing keys inside native callbacks: comments in `http_config.py`); unknown GET answers `{}`, unknown POST `{"result": true}` | `PyJson` writes Python's `json.dumps` text | keep the same fallback rule and the golden tests |
| Messenger TCP 28002 | `/info/my/services/messenger/2` returns address and port | frame u16 length, u16 type 2, Blowfish-CBC key `kueec`, IV 0 (`messenger.py`) | `MessengerServer` + codec done | address must be the server's address, not `fo3conf.MESSENGER_HOST` 127.0.0.1 |
| PvP relay UDP 28010 | `match.relayServer.address` in the match body | packet layout, checksum, rotate/XOR cipher, slot header, ping/pong 0x4005/0x4006, reliable stream (`tools/re/relay_emu.py`, RE of `fifazf` 0xa65640, 0xa651b0, 0xa66c40) | none | needs an open UDP port; see section 3 |
| Redirector 28000, notification 28001 | `/info/server/config` and the launcher's `-QUICKMATCH/...` arguments | nothing listens on them and the game works (`docs/3sea-client.md`, Ports) | not needed | the launcher passes the server address anyway |
| Blaze | — | `server.py` is a stub that `start_all.py` never starts | not needed | — |
| Login identity | launcher arguments `-PUBLISHER/GARENA/TOKEN=testtoken` and `token testtoken` | the client posts it: `POST /publisher/garena/sign {"token":"testtoken"}` (`captures\http_config.log`); the server answers a fixed `LOCAL-SIGNED-TOKEN`, `uid 1`; the messenger `auth` comes with `sessionid ""` | not ported | set the cookie `connect.sid` at sign-in: a cookie comes back on every later API request (recorded 2026-12-27), and the client copies one of that name into the messenger's `sessionid` (recorded). Spike S1 |
| TLS ClientHello | — | up to TLS 1.2, 66 ciphers, no ALPN (recorded 2026-12-27) | Kestrel answers the recorded one with TLS 1.2; a test repeats it | nothing to change: the container answers it too. Spike S2 |

Conclusion: every protocol known so far is portable to .NET, and Phase 1 already ran TLS and the
messenger in .NET with the real client. Identity (S1) and the TLS offer (S2) are answered; what is
open is a match between two clients (S3 = M0, put off to phase F).

## 3. Multiplayer (solo server to private server)

**Seen in the code:**

- One account only: `gamedata/state.json`, one file for the whole game ("one local account kept
  in a JSON file; a real multi-user store comes later", `http_config.py` near `STATE`).
- Rank, Friendly and Exhibition already use the client's real PvP match types
  (`Ladder_PvP_1v1`, `Friendly_PvP_1v1`, `Exhibition_PvP`), but the server leaves the opponent
  nameless, so the client's native session (`LobbyManager::ConnectSession`) holds one user and
  the client's CPU plays the other side. The relay never carries match traffic
  (`ladder_match` in `http_config.py`; `captures\relay.log` has only start lines).
- The native user reader (`fifazf` 0x93d200) takes `ip`, `id`, `name` as strings, `privateip` as a
  list and `summary.ladderelo` for ladder types.
- Every address except 443 comes from a server answer or the launcher's arguments
  (`/info/server/config`, `/info/my/services/messenger/2`, `relayServer`, `/game/my/ipaddress`,
  players' `ip`), so all of them can point at a LAN or VPN address.
- Messenger pushes go to every connected client (`messenger.py`, `PUSH_PORT`), fine for one user,
  wrong for two.

**Assumed (not checked):**

- With both users named, two clients join one native session through the relay and the match
  stays in sync. This is the largest unknown of the whole roadmap.
- The relay only has to answer pings and forward packets by destination slot, plus the token
  message 0x100.
- Both clients send `PUT /match/<id>/end`; the server must reconcile two results.
- Two clients can run on one PC (XignCode or a single-instance check may stop the second). If not,
  testing needs a second PC or a VM with a GPU.

**Order of work:**

1. M0 spike (first step of phase F; planned for phase A, put off by the user 2027-01-01): two clients, real session with two named users, relay forwarding
   with logs. Pass = both see the kick-off and the same score after 2 minutes.
2. M1 accounts: one PostgreSQL schema for many accounts from phase B on, even while one person
   plays, so the database is not redone later. Launcher login gives each account its own token,
   passed as the two `token` arguments.
3. M2 presence: messenger per user, friends list of real users plus the virtual managers, rooms
   and invites between real users.
4. M3 live match through the relay (only if M0 passed).
5. M4 results, Elo and records between people; virtual managers stay as opponents when nobody
   else is online.

**Solo or Private, set at deploy time** (`Fo3:Mode` = `Solo` | `Private`):

- Solo: one account made at first start, no sign-in, virtual managers as opponents; what
  `develop` does today. The default.
- Private: accounts with sign-in in the launcher, the features of M1 to M4, virtual managers
  still there when nobody else is online.
- Same code and database schema in both; the mode only switches the account and presence rules.
  So multiplayer can be built and tested as far as one PC allows, and the user can stay on Solo.

**Over the Internet** (user, 2026-12-26):

- Ports to open on the server side: 443/tcp, 28002/tcp, 28010/udp. Two ways: port forwarding on
  the router, or a VPN such as Tailscale, where the ports stay off the public Internet. The VPN is
  the safer default; port forwarding stays possible.
- `forceRelay: true` already sends all match traffic through the server's relay, so the players'
  own NATs do not matter (**assumed** until M0).
- The client does not check the certificate (the self-signed one is accepted), so over the open
  Internet the TLS gives no protection against someone in the middle. Another reason for the VPN.
- Each player's PC maps `APSEODESK172` to the server's public or VPN address (the launcher writes
  the hosts entry with the user's OK).
- Sign-in becomes a real gate: hashed passwords, a token per session, rate limits; the admin API
  never on the public side.

**Testing without a second PC** (user: no second PC): try two clients on CNNB886 first; if the
client refuses a second copy, a Hyper-V virtual machine on CNNB886 (Hyper-V is present), or a
friend over the Internet once Private mode works. Until then M3 cannot be proven.

**If M0 fails:** the fallback is asynchronous play: another user's club, saved on the server, is
the opponent and the client's CPU plays it, exactly as the virtual managers work today. Trades,
market and rankings between users still work.

## 4. Users Story Mode

**Seen:**

- A card reaches the client as `spid` plus `grade` (and team colors). Attributes, name, face,
  height and body come from the client's own database (`data/db2/fifadb.db.db2` inside
  `data_0.big`); the server's copy (`gamedata/fifadb.sqlite`, 60,174 cards) is read only for
  OVR and prices.
- That database has, per card: `height`, `weight`, `bodytypecode`, head and hair codes,
  `preferredposition1..4` and 30+ attributes.
- None of the 426 endpoints the client calls (survey 2026-11-08) creates a player. Road to World
  (`/r2world/me/profile`, `RoadToWorldCoachSettingPopup`, `/r2world/profile/proposal`) is a coach
  career mode, by its names; not looked at further. `/extra/growth` and
  `/static/db/PLAYER_EXTRA_GROWTH` exist in the client and are unhandled.
- Spike S4: the client adds a card's `sp.stats`, sent by the server, to its attributes, and the
  match engine uses the sum (read from the client 2026-12-26, seen in a League match 2027-01-01).
  Read only, not tried: it also leaves a card alone whose `staticdata` (attributes, names, height,
  weight) the server sent ([phase-a-spikes.md](phase-a-spikes.md), S4).
- The client folder is read-only for this project, except opt-in tools the user runs by hand.

**So, proposed design:**

- Creating the player (body shape, main position FW/MF/DF/GK) and planning training hours by hand
  on training days live in the **launcher** (MAUI Blazor), backed by the server's API. The rules
  (body to base attributes, position, hours of training in other positions, caps) live in
  `FO3.Domain` with unit tests.
- Fallback only, if the client data patch is switched off: an **avatar card**, an existing card
  picked by nearest height, weight, body type and position, with a grade from the computed level.
  The name and face in the game are then the base card's.
- **Client data patch (user asked, 2026-12-26): feasible, and already done once.**
  `tools/fo4_season.py install` (on `develop`) adds whole new cards to the client: new `spid`s
  with their own stats, names in every names table, a generic head copied from a player with the
  same skin tone. It rewrites `data/db2/fifadb.db.db2` and `data/db2/<lang>.db.db2` inside
  `data_0.big` in place (RefPack + Blowfish, the format `extract_fifadb.py` reads), keeps
  `data_0.big` the same size (40 MB longer crashed the client at boot), keeps a backup and has
  `restore`. Those cards were used in the game by the upstream project (its in-game +0/+1
  rating feedback); a run on this PC's 3Sea client is not recorded, so phase G checks it first.
  So a Story Mode player becomes a real card in a reserved season code: own attributes, height,
  weight, body type, positions and name, and the avatar card is no longer needed.
- Ghidra is not needed for that: the format is already known. Patching `fifazf.exe` itself is
  **not** part of the plan: it is packed with Themida and guarded by XignCode, so changing its
  code means getting around both, which the project's policy rules out (no anti-cheat bypass).
  Ghidra stays for reading the client to learn formats and behaviour, as before.
- Who patches, and when: the launcher (it knows the client folder), only with the game closed,
  only after the user switches it on, backup first, `restore` in the launcher. Training changes
  the stats, so the launcher rewrites the story cards before each launch from the server's data.
- In Private mode every player's client needs the same card data, or a match can go out of
  step (spike S4: each client fills both teams' stats from its own database). The launcher
  therefore writes the story cards of every account, and the server refuses a match between
  clients whose data version differs.
- Risks to check in phase G: the packed databases must still fit their place in `data_0.big`
  (`fo4_season.py` already drops unused names to make room; its cards and the story cards share
  that room); whether the match engine reads a second database ("the engine DB too" in
  `fo4_season.py`'s `client_db`), which the patch must cover as well.
- **Simpler option since spike S4: the server sends the player, nothing is patched.** Training goes
  out as `sp.stats`; the whole player as `staticdata`. That would remove the patch, the rewrite
  before each launch, the space in `data_0.big` and the data version check between clients. The
  `sp.stats` half works in the game (2027-01-01); the `staticdata` half is not tried. Proposed: try it first in phase G and keep the data patch, the user's choice so
  far, for what it cannot do (such as the face). The user decides.
- Before coding: a short spec with the user (training calendar, hours per day, how cross-position
  training moves the attributes, what a "training day" is), with acceptance criteria.

## 5. Container and launcher split

**Server container** (Linux, ASP.NET Core) plus a `postgres` container in one `compose.yaml`.
Ports: 443/tcp, 28002/tcp, 28010/udp, the admin API (8088/tcp, loopback or LAN only). Volumes:
PostgreSQL data, certificate, pictures (`gamedata/cdn`).

- The card database comes from the client, which the container does not have. The launcher
  (which knows the client folder) reads `fifadb.db.db2` out of `data_0.big` (C# port of
  `extract_fifadb.py`) and uploads it once to the server's admin API, which keeps it on its
  data volume and loads it into memory (catalog tables were planned here; [phase-b.md](phase-b.md), Decisions). The client folder stays read-only.
- The server makes its own self-signed certificate for `APSEODESK172` on first start (.NET
  `CertificateRequest`), replacing `prepare.py`.
- **Docker on CNNB886: seen working (checked 2026-12-26, read-only).** Windows 11 Business,
  WSL2 (default distribution `ubuntu-gui`, plus `docker-desktop`, both version 2), Docker Desktop
  4.103.0 with Engine 29.10.2, `docker info` OSType `linux`, `HypervisorPresent` True. Nothing to
  install. Also on the PC: .NET SDK 10.0.405, workloads `maui-windows` and `maui-tizen`
  (10.0.403), so the MAUI Blazor launcher can be built there. Docker Desktop's licence terms
  (free for personal use) are **assumed**, not re-read. The self-contained Windows program stays
  as a fallback only.

**Launcher** (MAUI Blazor, Windows target): pick or detect the client folder; server address
(this PC or another); account sign-in; write the hosts entry with the user's OK (needs
administrator; this is the PC's hosts file, not the client folder); start `fifazf.exe` with the
arguments and `-FIFA/LAUNCHER/PID` and stay alive; Story Mode screens; server console (what
`admin.py` does today, through the server's admin API). It replaces `launcher/fifalauncher.cs`
and `admin.py`. WCAG 2.2 AA, every state designed, a look of its own (the earlier mockup:
https://claude.ai/artifact/ERvR1XhqYjgxnLUPvWSswG).

## 6. Solution layout (Clean Architecture)

```
(the repository root on the branch; as of phase A, without FO3.Launcher)
  src/FO3.Domain          rules, PyRandom, Account, Club, Card, Match, VirtualManager, StoryPlayer
  src/FO3.Application     one folder per feature (use cases), ports: repositories, IClock,
                          IRandom, IMessengerPush, ICatalog
  src/FO3.Infrastructure  EF Core + Npgsql, migrations, catalog import, db2 reader, certificate
  src/FO3.Server          composition root: REST endpoints (client JSON shapes), messenger,
                          relay, admin API
  src/FO3.Launcher        MAUI Blazor; talks to the server only through the admin API
  tests/                  Domain and Application unit tests, golden tests (recorded on develop),
                          integration tests on a real PostgreSQL (Testcontainers needs Docker)
```

Dependencies point inward only. The client's JSON shapes stay in `FO3.Server`, not in the Domain.

## 7. Clean-out on the branch

Done 2026-12-26. Removed on the branch (they stay on `develop`): every `*.py` (`http_config.py`, `messenger.py`,
`admin.py`, `start_all.py`, `prepare.py`, `fo3conf.py`, `server.py`, `blaze.py`, test scripts,
`tools/*.py`, `tools/re/*`, `analysis/`), `play.bat`, `launch_game.ps1`, `admin/`,
`launcher/fifalauncher.*`, the YARP forward and the fallback counter's proxy part,
`JsonFileStateStore`. Also removed, not listed here before: the golden recorder and the messenger's
UDP push port (they only served the Python server), `Xigncode/`, `reports/`,
`FO3ID-private-server.md` and the translated README files.

Kept: `responses/` and `gamedata/*.json` (data the server serves), `docs/`, the golden JSON files
(made on `develop` by `dotnetVersion/tools/golden/*.py`, which stay there), `PyRandom`, `PyJson`
(as the JSON writer), the messenger.

Ported to .NET because the server or launcher needs them at run time: `extract_fifadb.py`
(launcher), certificate making (server), `gen_teams.py` output (data, or a .NET generator), a
one-time importer of the user's `state.json` into PostgreSQL so the current save carries over.
Client-editing tools (`wc_menu.py`, `fo4_season.py`, ...) are not ported unless the user asks.

## 8. Phases, in order

| Phase | What | Check (acceptance) | Size (guess) |
|---|---|---|---|
| A. Base and spikes | branch, clean-out, solution, `compose.yaml` with PostgreSQL, CI build; golden recordings of a full session on `develop` (`play_dotnet.bat` with `--Fo3:Golden:RecordDir`, headers added); spikes S1 identity, S2 TLS ClientHello (Wireshark), S4 extra growth, S5 Docker on CNNB886 (S3 = M0 two-client relay moved to F) | each spike has a written yes/no with evidence in `docs/`: met 2027-01-01 | 1–2 weeks |
| B. Core playable | sign-in, lobby, squad, VS COM and League match to `/end`, Shop basics; accounts schema; `state.json` import; a minimal launcher that starts the game | the user plays a League match on the branch with no Python running | 4–6 weeks |
| C. Parity | the rest of the 238 handled endpoints by group: Market, trades, Cup, Rank vs virtual managers, World Cup, packs, upgrades, staff, items | golden test per endpoint; the fallback list from real play is empty for what `develop` handles | 8–12 weeks |
| D. Launcher | full MAUI Blazor launcher and server console (replaces `admin.py`) | WCAG 2.2 AA check; every state; picks the client folder | 3–5 weeks, can run beside C |
| E. Container | catalog upload, pictures volume, PvP port (image, compose, certificate and `Fo3:Mode` came with phase A) | `docker compose up` on CNNB886, then a match in Solo mode | 1–2 weeks |
| F. Multiplayer | M0 (spike S3) first, then M1–M4 from section 3; Private mode; Internet set-up (VPN or port forwarding), sign-in hardening | two players finish a match (two clients on CNNB886, a VM, or a friend over the Internet); or, if M0 failed, an async match against another user's club | 7–11 weeks, least certain |
| G. Story Mode | spec, Domain rules, launcher screens, client data patch in the launcher (from `fo4_season.py`'s method), data version check | a created player trains, the launcher rewrites the card, and the player plays a match with those stats and that name | 5–8 weeks, less if the server can send the player (section 4) |

Total (guess): 29–46 weeks of work sessions. The earlier guess for parity alone was 14–20 weeks.

Why this order and not the order of the user's list: the rewrite comes first as asked. The
container and launcher pieces needed to start the game without Python come early (a minimal
launcher in B), because the branch may not call Python. The accounts schema is built for many
users from B, so multiplayer (F) does not redo the database. The relay spike was planned for A,
so that the user would know early whether F changes shape; the user put it off on 2027-01-01. Nothing
in B to E or in G waits for it, so only F's size stays uncertain until then.

The branch is not playable until B passes; `develop` stays the version to play. Fixes made on
`develop` in the meantime are listed and ported to the branch.

## 9. Risks (added to the register in `current-state.md`)

| Risk | Likelihood | Impact | Treatment | Status |
|---|---|---|---|---|
| Two clients do not stay in sync through our relay | unknown | high | spike M0 as the first step of phase F (put off 2027-01-01); fallback async matches | open, known late |
| The client sends no per-user identity after sign-in | low | high | spike S1 (2026-12-27): it returns the cookie set at sign-in, and sends its value to the messenger when it is named `connect.sid` | closed |
| Two clients cannot run on one PC, and there is no second PC | unknown | medium | test in M0; Hyper-V VM on CNNB886; a friend over the Internet | open |
| Internet exposure: the client accepts any certificate, so traffic can be read in the middle | medium | medium | VPN (such as Tailscale) as the default; hashed passwords; admin API never public | open |
| Clients with different story card data go out of step in a match | unknown | high | launcher writes every account's cards; server checks a data version before a match; gone if the server sends the player (S4) | open |
| Story cards no longer fit in `data_0.big` | medium | medium | drop unused name rows as `fo4_season.py` does; limit story players per server | open |
| Docker cannot run on CNNB886 | low | medium | S5 checked 2026-12-26: Docker Desktop 4.103 on WSL2 runs Linux containers | closed |
| The branch stays unplayable for long; `develop` drifts | medium | medium | phase B first; port list of `develop` fixes | open |
| Story Mode stats cannot be exact in a match | low | medium | client data patch by the launcher (user asked 2026-12-26), as `fo4_season.py` does; S4 found that the server can send attributes itself; avatar card as fallback | open |
| Accounts on a public repository leak secrets | low | high | no secrets in code or logs; tokens made at run time | open |

## 10. Questions, answered by the user (2026-12-26)

1. Branch name: `dotnet-version`.
2. Multiplayer over the Internet too, not only the LAN.
3. No second PC; the server is configured at deploy time as Solo or Private.
4. The current save moves to PostgreSQL.
5. Patch the client (asked whether it can be done with Ghidra): yes for the client's card data,
   as `fo4_season.py` already does; no for `fifazf.exe`'s code (Themida, XignCode, policy).

Still open, for later phases: VPN or port forwarding as the Internet set-up (F); the Story Mode
spec (G).

## สรุปภาษาไทย (สำหรับตรวจ)

- Protocol ของ client ทุกช่องที่รู้แล้วย้ายมา .NET ได้ และ Phase 1 พิสูจน์ TLS กับ messenger กับ
  client จริงแล้ว ผลบันทึก 2026-12-27: cookie ที่ server ตั้งตอน sign-in กลับมากับทุก request ของ API
  จึงแยกผู้เล่นได้ (S1 ผ่าน) และ client ใช้ TLS 1.2 ซึ่ง container ตอบรับ (S2 ผ่าน) ส่วนการทดสอบสอง
  client ในแมตช์เดียวกัน (S3) ผู้ใช้ให้เลื่อนไปทำตอนเริ่ม phase F (2027-01-01)
- Multiplayer: ตอนนี้แมตช์ PvP เป็น session ผู้เล่นคนเดียวที่ CPU เล่นแทนคู่แข่ง relay ยังไม่เคยส่ง
  ข้อมูลแมตช์จริง จึงต้องทดสอบสอง client ผ่าน relay เป็นอย่างแรกของ phase F ถ้าไม่ผ่าน จะเป็นการแข่งกับทีมของ
  ผู้เล่นอีกคนที่ CPU คุม
- Story Mode: สร้างตัวละครและวางแผนฝึกรายชั่วโมงใน launcher แล้ว launcher เขียนการ์ดของตัวละคร
  ลงฐานข้อมูลการ์ดใน client ก่อนเปิดเกม (วิธีเดียวกับ `fo4_season.py` ที่ทำได้แล้ว) จึงได้ค่าพลัง
  ส่วนสูง รูปร่าง และชื่อจริงในแมตช์ ไม่แก้ตัว `fifazf.exe` เพราะมี Themida กับ XignCode
- ผล S4 (ยืนยันในแมตช์ League 2027-01-01): server ส่งค่าพลังที่บวกเพิ่มรายการ์ดได้ และ engine ในแมตช์
  ใช้ค่านั้น จึงอาจทำ Story Mode ได้โดยไม่ต้องแก้ไฟล์ client เลย ส่วนการส่งตัวละครใหม่ทั้งคนยังไม่ได้ลอง
  ผู้ใช้เป็นคนตัดสินตอน phase G
- Server ตั้งได้ตอน deploy ว่าเป็น Solo หรือ Private; Private เล่นผ่านอินเทอร์เน็ตได้ (แนะนำ VPN)
- Docker บนเครื่อง CNNB886 ตรวจแล้ว (2026-12-26): Docker Desktop 4.103 บน WSL2 รัน Linux container ได้
  ไม่ต้องติดตั้งเพิ่ม และมี .NET SDK 10.0.405 กับ workload maui-windows พร้อม
- ลำดับ: A ฐาน + spike, B เล่น League ได้บน .NET, C ครบเท่า develop, D launcher, E container,
  F multiplayer, G Story Mode รวมประมาณ 29–46 สัปดาห์ (เดา)
