# Roadmap: .NET 10 private server (plan item 4)

_Updated 2026-12-26. Status: **draft for the user's review; no code written.** Spike S5 answered:
Docker runs on CNNB886 (section 5). Written from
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

Proposed branch name: `dotnet10` (to confirm). Work reaches it through small PRs from short
branches, Conventional Commits, and a `CHANGELOG.md` started on that branch.

## 2. Client protocol compatibility

| Channel | How the client finds it | Seen | .NET today | For a container / another PC |
|---|---|---|---|---|
| HTTPS REST, `APSEODESK172:443` | host name and port built into `fifazf.exe`; the hosts file maps the name | WinINet, HTTP/1.1 (`dotnetVersion/src/FO3.Host/HostApp.cs`); a self-signed certificate from `prepare.py` is accepted without being installed in a trust store; gzip request bodies (`http_config.py` `_respond`) | Kestrel TLS front reached the lobby (Phase 1, PR #1) | each player's PC needs `<server IP> APSEODESK172` in its hosts file; 443 cannot move |
| JSON shapes | — | wrong shapes crash the client (`[]` vs `{}`, missing keys inside native callbacks: comments in `http_config.py`); unknown GET answers `{}`, unknown POST `{"result": true}` | `PyJson` writes Python's `json.dumps` text | keep the same fallback rule and the golden tests |
| Messenger TCP 28002 | `/info/my/services/messenger/2` returns address and port | frame u16 length, u16 type 2, Blowfish-CBC key `kueec`, IV 0 (`messenger.py`) | `MessengerServer` + codec done | address must be the server's address, not `fo3conf.MESSENGER_HOST` 127.0.0.1 |
| PvP relay UDP 28010 | `match.relayServer.address` in the match body | packet layout, checksum, rotate/XOR cipher, slot header, ping/pong 0x4005/0x4006, reliable stream (`tools/re/relay_emu.py`, RE of `fifazf` 0xa65640, 0xa651b0, 0xa66c40) | none | needs an open UDP port; see section 3 |
| Redirector 28000, notification 28001 | `/info/server/config` and the launcher's `-QUICKMATCH/...` arguments | nothing listens on them and the game works (`docs/3sea-client.md`, Ports) | not needed | the launcher passes the server address anyway |
| Blaze | — | `server.py` is a stub that `start_all.py` never starts | not needed | — |
| Login identity | launcher arguments `-PUBLISHER/GARENA/TOKEN=testtoken` and `token testtoken` | the client posts it: `POST /publisher/garena/sign {"token":"testtoken"}` (`captures\http_config.log`); the server answers a fixed `LOCAL-SIGNED-TOKEN`, `uid 1`; the messenger `auth` comes with `sessionid ""` | not ported | **unknown** whether later REST calls carry a token, cookie or header (the log keeps no headers). Spike S1 |
| TLS ClientHello | — | **not captured** | — | **assumed** TLS 1.2 or 1.3 with modern suites, since WinINet uses Windows SChannel. If the client offers only TLS 1.0/1.1, a Linux container's OpenSSL 3 defaults refuse it. Spike S2 |

Conclusion: every protocol known so far is portable to .NET, and Phase 1 already ran TLS and the
messenger in .NET with the real client. What is open is identity (S1) and the TLS offer (S2),
both checkable in an hour or two each.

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

1. M0 spike (early, phase A): two clients, real session with two named users, relay forwarding
   with logs. Pass = both see the kick-off and the same score after 2 minutes.
2. M1 accounts: one PostgreSQL schema for many accounts from phase B on, even while one person
   plays, so the database is not redone later. Launcher login gives each account its own token,
   passed as the two `token` arguments.
3. M2 presence: messenger per user, friends list of real users plus the virtual managers, rooms
   and invites between real users.
4. M3 live match through the relay (only if M0 passed).
5. M4 results, Elo and records between people; virtual managers stay as opponents when nobody
   else is online.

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
- The client folder is read-only for this project, except opt-in tools the user runs by hand.

**So, proposed design:**

- Creating the player (body shape, main position FW/MF/DF/GK) and planning training hours by hand
  on training days live in the **launcher** (MAUI Blazor), backed by the server's API. The rules
  (body to base attributes, position, hours of training in other positions, caps) live in
  `FO3.Domain` with unit tests.
- In the game the player shows as an **avatar card**: an existing card picked by nearest height,
  weight, body type and position, owned by the user's club, with a grade from the computed level
  (and extra growth if spike S4 shows the client applies it in a match). The name and face in the
  game are the base card's.
- Exact custom stats, name and face in the match need a change to the client's data. That would
  be a new opt-in tool with a backup and `restore`, like `tools/wc_menu.py`, and only if the user
  asks for it.
- Before coding: a short spec with the user (training calendar, hours per day, how cross-position
  training moves the attributes, what a "training day" is), with acceptance criteria.

## 5. Container and launcher split

**Server container** (Linux, ASP.NET Core) plus a `postgres` container in one `compose.yaml`.
Ports: 443/tcp, 28002/tcp, 28010/udp, the admin API (8088/tcp, loopback or LAN only). Volumes:
PostgreSQL data, certificate, pictures (`gamedata/cdn`).

- The card database comes from the client, which the container does not have. The launcher
  (which knows the client folder) reads `fifadb.db.db2` out of `data_0.big` (C# port of
  `extract_fifadb.py`) and uploads it once to the server's admin API, which loads it into
  catalog tables. The client folder stays read-only.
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
dotnet/ (or the repository root on the branch)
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

Removed on the branch (they stay on `develop`): every `*.py` (`http_config.py`, `messenger.py`,
`admin.py`, `start_all.py`, `prepare.py`, `fo3conf.py`, `server.py`, `blaze.py`, test scripts,
`tools/*.py`, `tools/re/*`, `analysis/`), `play.bat`, `launch_game.ps1`, `admin/`,
`launcher/fifalauncher.*`, the YARP forward and the fallback counter's proxy part,
`JsonFileStateStore`.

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
| A. Base and spikes | branch, clean-out, solution, `compose.yaml` with PostgreSQL, CI build; golden recordings of a full session on `develop` (`play_dotnet.bat` with `--Fo3:Golden:RecordDir`, headers added); spikes S1 identity, S2 TLS ClientHello (Wireshark), S3 = M0 two-client relay, S4 extra growth (S5 Docker on CNNB886: done, works) | each spike has a written yes/no with evidence in `docs/` | 1–2 weeks |
| B. Core playable | sign-in, lobby, squad, VS COM and League match to `/end`, Shop basics; accounts schema; `state.json` import; a minimal launcher that starts the game | the user plays a League match on the branch with no Python running | 4–6 weeks |
| C. Parity | the rest of the 238 handled endpoints by group: Market, trades, Cup, Rank vs virtual managers, World Cup, packs, upgrades, staff, items | golden test per endpoint; the fallback list from real play is empty for what `develop` handles | 8–12 weeks |
| D. Launcher | full MAUI Blazor launcher and server console (replaces `admin.py`) | WCAG 2.2 AA check; every state; picks the client folder | 3–5 weeks, can run beside C |
| E. Container | server image, compose, catalog upload, certificate, volumes; Windows-program fallback | `docker compose up` on CNNB886 (or the fallback), then a match | 1–2 weeks |
| F. Multiplayer | M1–M4 from section 3 | two people on two PCs finish a match (or, if M0 failed, an async match against another user's club) | 6–10 weeks, least certain |
| G. Story Mode | spec, Domain rules, launcher screens, avatar card | a created player trains, levels up and plays in a match | 4–6 weeks |

Total (guess): 27–43 weeks of work sessions. The earlier guess for parity alone was 14–20 weeks.

Why this order and not the order of the user's list: the rewrite comes first as asked. The
container and launcher pieces needed to start the game without Python come early (a minimal
launcher in B), because the branch may not call Python. The accounts schema is built for many
users from B, so multiplayer (F) does not redo the database. The relay spike runs in A, because
if it fails, F changes shape and the user should know before months of work.

The branch is not playable until B passes; `develop` stays the version to play. Fixes made on
`develop` in the meantime are listed and ported to the branch.

## 9. Risks (added to the register in `current-state.md`)

| Risk | Likelihood | Impact | Treatment | Status |
|---|---|---|---|---|
| Two clients do not stay in sync through our relay | unknown | high | spike M0 in phase A; fallback async matches | open |
| The client sends no per-user identity after sign-in | unknown | high | spike S1; fallback: tell users apart by client IP (one player per PC) | open |
| Two clients cannot run on one PC | unknown | medium | test in M0; second PC or VM | open |
| Docker cannot run on CNNB886 | low | medium | S5 checked 2026-12-26: Docker Desktop 4.103 on WSL2 runs Linux containers | closed |
| The branch stays unplayable for long; `develop` drifts | medium | medium | phase B first; port list of `develop` fixes | open |
| Story Mode stats cannot be exact in a match (client data read-only) | high | medium | avatar card + grade; a client patch only if the user asks | open |
| Accounts on a public repository leak secrets | low | high | no secrets in code or logs; tokens made at run time | open |

## 10. Open questions for the user

1. Branch name `dotnet10`?
2. Multiplayer over LAN only, or over the Internet too (port forwarding or a VPN such as
   Tailscale)?
3. Is there a second PC (or a friend) for the two-client test?
4. Carry the current save (`state.json`) over to PostgreSQL?
5. Story Mode: is the avatar card (name and face of an existing card) acceptable, or is a client
   data patch wanted later?

## สรุปภาษาไทย (สำหรับตรวจ)

- Protocol ของ client ทุกช่องที่รู้แล้วย้ายมา .NET ได้ และ Phase 1 พิสูจน์ TLS กับ messenger กับ
  client จริงแล้ว ที่ยังไม่รู้คือ client ส่งตัวตนผู้เล่นมากับ request หรือไม่ (S1) และ TLS ที่ client
  เสนอ (S2)
- Multiplayer: ตอนนี้แมตช์ PvP เป็น session ผู้เล่นคนเดียวที่ CPU เล่นแทนคู่แข่ง relay ยังไม่เคยส่ง
  ข้อมูลแมตช์จริง จึงต้องทดสอบสอง client ผ่าน relay ตั้งแต่ phase A ถ้าไม่ผ่าน จะเป็นการแข่งกับทีมของ
  ผู้เล่นอีกคนที่ CPU คุม
- Story Mode: client ไม่มีหน้าสร้างนักเตะ ค่าพลังมาจากฐานข้อมูลใน client ซึ่งเราแก้ไม่ได้ จึงเสนอ
  ให้สร้างตัวละครและวางแผนฝึกรายชั่วโมงใน launcher และในเกมใช้การ์ดตัวแทนที่รูปร่างกับตำแหน่ง
  ใกล้เคียงพร้อมเกรดตามเลเวล
- Docker บนเครื่อง CNNB886 ตรวจแล้ว (2026-12-26): Docker Desktop 4.103 บน WSL2 รัน Linux container ได้
  ไม่ต้องติดตั้งเพิ่ม และมี .NET SDK 10.0.405 กับ workload maui-windows พร้อม
- ลำดับ: A ฐาน + spike, B เล่น League ได้บน .NET, C ครบเท่า develop, D launcher, E container,
  F multiplayer, G Story Mode รวมประมาณ 27–43 สัปดาห์ (เดา)
