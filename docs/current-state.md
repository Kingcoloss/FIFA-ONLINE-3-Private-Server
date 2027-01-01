# Current state of this server (start here)

_Updated 2027-01-01. Status: the Python server (`play.bat`) is what the user plays on, with the
3Sea client; it lives on the branch `develop`. Rank no longer quits at 5 minutes (user confirmed
2026-12-25), and League still plays to its end with that fix (2026-12-27). Open there: one Rank match
with no result and a crash (2026-12-17), one crash after a draft pack (2026-11-08). The rewrite in
.NET 10 has finished phase A on the branch `dotnet-version`: the base (solution, PostgreSQL, container, CI)
is merged (PR #3); a Rank and a League match are recorded as golden data; spikes S1, S2, S4 and S5 are
answered yes, each seen with the real client; the user put S3 (two clients) off to phase F. Phase B, the
first playable part, is in progress since 2027-01-01 ([phase-b.md](phase-b.md)): sign-in, constant
answers and pictures (PR #6), the save in PostgreSQL with the import of `state.json`, the managers and the
lobby (PR #7) are merged; the squad screens and a League match up to its result are in review. It has not
been tried with the real client yet, and there is no launcher: play on `develop`'s server until then._

You are reading the page of the branch `dotnet-version`. That branch has no Python: every `*.py`,
`*.bat`, `tools/`, `launcher/` and `dotnetVersion/` path in these docs is a file on `develop`.

This page is the summary that any person or model reads first. Each line links to the page that
has the details. When the state changes, update this page in the same commit (header, every
table row it affects, and any older line that now says otherwise).

## Where things are

- Docs: this repository's `docs/` folder. The project instructions name `C9-Server\docs`; that is
  a different project on the same PC (`C:\MyProjects\C9-Server`), so this server's docs stay here.
- Repository on the user's PC: `C:\MyProjects\FIFA-ONLINE-3-Private-Server`, on the branch
  `dotnet-version` since 2026-12-26, so `play.bat` is not there until `develop` (the user's integration branch)
  is checked out.
  Files there are CRLF: run git as `git -c core.autocrlf=true ...` or every file looks modified.
- The copy the user plays on: `C:\MyProjects\FO3-SoloServer` (not a git folder), `develop`'s Python
  server with its own Python and the newest save. Phase A recordings are made there.
- Client: this PC's `fo3.local.env` sets `FO3_GAME=C:\32795`, `FO3_LANGUAGE=tha` and
  `FO3_WORLDCUP=1`; the client in that folder reports version 655130 (the 3Sea build) in its
  telemetry. The server only reads the client folder ([3sea-client.md](3sea-client.md)).
- Not in git: saves, settings, logs (`captures/`), the certificate and the extracted database
  ([new-machine.md](new-machine.md)).

## What runs

| Piece | State (2027-01-01) | Details |
|---|---|---|
| Python server: `play.bat` = `prepare.py`, then `start_all.py` (`http_config.py` on 443, `messenger.py` 28002/28003, admin page 8088, PvP relay udp 28010), then the launcher | what the user plays on, from `C:\MyProjects\FO3-SoloServer` | [3sea-client.md](3sea-client.md) |
| .NET 10 host on `develop`: `play_dotnet.bat`, `dotnetVersion/` | Phase 1 done (PR #1, merged 2026-11-09 as `cebc102`): TLS front, YARP forward to Python, fallback counter, golden recorder, messenger, `PyRandom` port. It ends there: the rewrite goes on in `dotnet-version` | `dotnetVersion/README.md` on `develop` |
| Rewrite | decided 2026-12-26: .NET 10 for server and launcher, PostgreSQL through EF Core/Npgsql, launcher in MAUI Blazor (Rust dropped), Clean Architecture, no Python called on the new branch. Roadmap drafted 2026-12-26 and the user's answers recorded (branch `dotnet-version`, Solo or Private deploy mode, Internet play, save moves to PostgreSQL, Story Mode cards written into the client's card data). Phase A done except S3 (put off to phase F): the .NET server runs by itself in a container with PostgreSQL 18, `Fo3:Mode` Solo or Private, CI (PR #3, merged 2026-12-26). Phase B: the sign-in, the constant answers, the pictures, the save, the managers, the lobby, the squad and League are ported and compared with the recordings, not tried with the real client yet; VS COM, the Shop and a launcher are next | [../README.md](../README.md), [phase-b.md](phase-b.md), [dotnet-roadmap.md](dotnet-roadmap.md) |

## Game features with the 3Sea client

| Feature | State (2026-12-27) | Evidence |
|---|---|---|
| Login, lobby, manager, Shop, Market, trades | work | Phase 0 (2026-11-08); used in `captures\http_config.log` (2026-12-05 to 12-17) |
| VS COM, League, Cup matches | play to their result | `captures\http_config.log`: League matches 2026-12-10 22:45 and 23:16 and 2026-12-27 21:51, Cup matches 2026-12-06 and 2026-12-10, each with its `/end` |
| Rank 1 vs 1 against a virtual manager | fixed: no quit at 5 minutes (`26538a5`, live boost holds the ready); user confirmed 2026-12-25; a whole match with its `/end` recorded 2026-12-27, 21:07 to 21:21 | [3sea-client.md](3sea-client.md), "Open defects"; [phase-a-spikes.md](phase-a-spikes.md) |
| League since the Rank fix | works: a whole match with fix 2, 2026-12-27 21:51 to 22:06, no hang at its ready step, `/end` sent | [phase-a-spikes.md](phase-a-spikes.md), the recorded sessions |
| World Cup (opt-in; on in this PC's `fo3.local.env`) | server side and the menu button fix (`83da594`) are on `develop`; not played. The log's last World Cup request is from 2026-12-06, before the fix. `python tools\wc_menu.py install` has to be run again, with the game closed, to swap in the fixed button | [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md) |
| Player packs with a + range (min and max grade) | on `develop` (`8e0419c`); the user has not reported a check in the game | [player-pack-grade-range.md](player-pack-grade-range.md) |
| Formasi work rate tab (attack/defend per player) | done on branch `claude/project-thread-47vuhn` (`3f654a1`), **not merged** into `develop`; not checked in the game | the branch's own `docs/fo3-offline-gap-analysis.md` (row 15) |
| Staff extras, 7 consumables, upgrade odds, more cups, new admin page | on `develop` | [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md) |
| Pictures (crests, faces, staff, Shop art) | served from `gamedata\cdn` (unpacked from `cdn/fo3id-cdn.zip`; present on this PC) | [3sea-client.md](3sea-client.md) |
| Not built | play against other people, Road to World, 8 other modes; on 2026-11-08, 188 of the 426 endpoints the client calls got the generic fallback | `README.md` on `develop`, "Not done"; the 2026-11-08 survey |

## Open defects

| Defect | Status (2026-12-27) | Evidence |
|---|---|---|
| Rank match of 2026-12-17 20:58 sent no `/end`; `CLIENT_CRASH` at 23:45 | not investigated; not the 5-minute quit | `captures\http_config.log` |
| Client crash 0xc0000409 after opening a draft pack, then `GET /item/depot` (2026-11-08) | not investigated; no server error | `captures\http_config.log` of that day |

## Plan (user, 2026-12-26, in this order)

1. Resolve idle threads. 2. Bring these docs up to date (this page). 3. Compact the project
memory. 4. Assess as one roadmap before any code: a rewrite (.NET 10 for server and launcher, chosen
2026-12-26; PostgreSQL through EF Core/Npgsql; client protocol compatibility), multiplayer (from a solo server to a private
server), a Users Story Mode (a player the user creates, whose stats follow body shape, position
FW/MF/DF/GK and hours of training in other positions), and a launcher (desktop app that can pick
the client folder) split from a containerised server. Work for item 4 goes on a branch off
`develop`, not on `develop` itself. Item 4's roadmap is drafted
([dotnet-roadmap.md](dotnet-roadmap.md): protocol, multiplayer, Story Mode, container and
launcher, phases A to G); the user answered its questions and accepted it on 2026-12-26. Phase A
is done on the branch `dotnet-version`, except spike S3, which the user put off to phase F; phase B
([phase-b.md](phase-b.md)) is in progress.

## Decisions kept

| Date | Decision | Why |
|---|---|---|
| 2026-11-08 | Target the 3Sea client (build 655130, region TH) | the client the user has |
| 2026-11-08 | This repository is a fork that no longer follows upstream (diff base `87b57b4`) | features went another way |
| 2026-11 | The server never writes into the client folder; client-editing tools (`tools/wc_menu.py`, `tools/fo4_season.py`) run only by hand, keep a backup and have `restore` | keep the user's client safe |
| 2026-11 | No DRM, no XignCode or other anti-cheat bypass | policy |
| 2026-12-10 | Rank fix 1 (skip to the setting stage) reverted; fix 2 (live boost) kept | fix 1 hung the matching screen |
| 2026-12-26 | Item 4: branch `dotnet-version`; server deployed as Solo or Private; Private over the Internet too; the save moves to PostgreSQL; Story Mode players written into the client's card data by the launcher (opt-in, backup, restore), never a patch of `fifazf.exe` | user's answers to the roadmap questions; the card-data method is proven by `tools/fo4_season.py`; the exe is Themida-packed and XignCode-guarded |
| 2026-12-26 | `dotnet-version` keeps only .NET code, the data the server serves (`responses/`, `assets/`, `externalAssets/`, `cdn/`) and `docs/`; the solution sits at the repository root | user: no Python called, clean out what does not belong to the .NET version; `develop` keeps everything else |
| 2026-12-26 | The admin port (8088) is separate from the game's port, plain http, published on loopback only | it must never be public, and in a container the game port cannot tell a local caller from a remote one |
| 2026-12-26 | PostgreSQL 18, EF Core 10 (not 11) | EF Core 10 goes with .NET 10; 18 is the newest major with a year of fixes |
| 2026-12-26 | Rewrite in .NET 10 for both server and launcher: PostgreSQL through EF Core/Npgsql, MAUI Blazor launcher; Rust dropped (user's choice on the decision card, the recommended option) | builds on the tested `dotnetVersion/` code (PRNG, messenger, proxy); the SDK is on the PC; the protocols do not force a language |
| 2027-01-01 | Spike S3 (two clients in one match) waits until the start of phase F | user's choice; only phase F needs the answer |
| 2027-01-01 | Phase B: constant tables as files, the save's own keys in JSON columns, the card catalog in memory instead of in PostgreSQL, a console launcher first; menus of what is not ported are hidden | [phase-b.md](phase-b.md), Decisions |

## Risk register

| Risk | Likelihood | Impact | Treatment | Status |
|---|---|---|---|---|
| The Rank fix's ready hold stops another mode (Cup, World Cup) | low | medium | a League match played to its end with it (2026-12-27); if a Cup or World Cup match hangs, limit the hold to ladder matches | open for Cup and World Cup |
| The work rate branch drifts from `develop` | medium | low | merge it or drop it | open |
| Work only on the PC is lost (the device shell cannot push to GitHub) | low | high | push through a git bundle after each session; on 2026-12-26 GitHub's `develop` matched the PC | open |
| The public repository carries EA data (`cdn/fo3id-cdn.zip`, `externalAssets/`) | n/a | medium | recorded in [3sea-client.md](3sea-client.md); the user's call | accepted |
| The game client cannot connect to the container over TLS | low | high | spike S2 (2026-12-27): the recorded ClientHello offers TLS 1.2 and the container answers it; a test repeats that on every build | closed |
| In a container every player may seem to come from one address (Docker's gateway), so users cannot be told apart by client IP | unknown | low | not needed: spike S1 tells them apart by cookie | closed |
| `develop`'s Python server and the container both want port 443 | high | low | run one at a time, or give the container 127.0.0.2 (`FO3_BIND`) | accepted |
| Docker cannot run on the user's PC (CNNB886) for the containerised server | low | medium | checked 2026-12-26 (read-only): Windows 11, WSL2, Docker Desktop 4.103 / Engine 29.10.2 runs Linux containers; .NET SDK 10.0.405 and the maui-windows workload are installed | closed |
| Two clients do not stay in sync through our relay (real multiplayer never tried: today's PvP matches hold one user) | unknown | high | roadmap spike M0 (S3), put off by the user to the start of phase F; fallback: async matches against another user's club | open, known late |
| The client sends no per-user identity after sign-in | low | high | spike S1 (recorded 2026-12-27): it returns the cookie set at sign-in on every later API request, and sends its value to the messenger when it is named `connect.sid` | closed |
| A rewrite breaks what the client expects | medium | high | the recorded sessions are replayed against the .NET server and compared answer by answer ([phase-b.md](phase-b.md)); the fallback counter shows what nobody handles | open, in use |
| A program on the user's PC changes the save through the admin port, which asks for no password | low | medium | loopback only, no web page can reach it (name check, `PUT` only), `GET /save` is a backup; a sign-in for it comes with phase D's console | open |
| Docs go stale across threads | medium | medium | this page is updated with every state change | open |

## Other pages

- [dotnet-roadmap.md](dotnet-roadmap.md): the .NET 10 rewrite roadmap (accepted 2026-12-26).
- [phase-b.md](phase-b.md): phase B, its pull requests, decisions and what it leaves off.
- [phase-a-spikes.md](phase-a-spikes.md): the spikes of phase A and their answers.
- [3sea-client.md](3sea-client.md): client profiles, setup, ports, the Rank fix in full.
- [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md): what was taken from FO3 OFFLINE 2.1.8.
- [player-pack-grade-range.md](player-pack-grade-range.md): the + range of player packs.
- [new-machine.md](new-machine.md): moving the server to another PC.
- [../README.md](../README.md): running and developing the .NET server; [../CHANGELOG.md](../CHANGELOG.md).
- On `develop`: `README.md` (the Python server's feature list) and `FO3ID-private-server.md` (the
  first research notes, 2026-10-30).
