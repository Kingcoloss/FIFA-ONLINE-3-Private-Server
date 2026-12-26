# Current state of this server (start here)

_Updated 2026-12-26. Status: the Python server (`play.bat`) is what the user plays on, with the
3Sea client. Rank no longer quits at 5 minutes (user confirmed 2026-12-25). Open: League since
that fix is not confirmed, one Rank match with no result and a crash (2026-12-17), one crash
after a draft pack (2026-11-08). A rewrite is planned in .NET 10 for both server and launcher
(user decision 2026-12-26; Rust dropped); its roadmap is drafted and the user answered its questions
([dotnet-roadmap.md](dotnet-roadmap.md), branch `dotnet-version`); no code of it yet._

This page is the summary that any person or model reads first. Each line links to the page that
has the details. When the state changes, update this page in the same commit (header, every
table row it affects, and any older line that now says otherwise).

## Where things are

- Docs: this repository's `docs/` folder. The project instructions name `C9-Server\docs`; that is
  a different project on the same PC (`C:\MyProjects\C9-Server`), so this server's docs stay here.
- Repository on the user's PC: `C:\MyProjects\FIFA-ONLINE-3-Private-Server`, branch `develop`
  (the user's integration branch). Files there are CRLF: run git as
  `git -c core.autocrlf=true ...` or every file looks modified. On 2026-12-26, before this
  commit, local `develop` and GitHub's `develop` were the same commit (`9df5697`).
- Client: this PC's `fo3.local.env` sets `FO3_GAME=C:\32795`, `FO3_LANGUAGE=tha` and
  `FO3_WORLDCUP=1`; the client in that folder reports version 655130 (the 3Sea build) in its
  telemetry. The server only reads the client folder ([3sea-client.md](3sea-client.md)).
- Not in git: saves, settings, logs (`captures/`), the certificate and the extracted database
  ([new-machine.md](new-machine.md)).

## What runs

| Piece | State (2026-12-26) | Details |
|---|---|---|
| Python server: `play.bat` = `prepare.py`, then `start_all.py` (`http_config.py` on 443, `messenger.py` 28002/28003, admin page 8088, PvP relay udp 28010), then the launcher | what the user plays on | [3sea-client.md](3sea-client.md) |
| .NET 10 host: `play_dotnet.bat`, `dotnetVersion/` | Phase 1 done (PR #1, merged 2026-11-09 as `cebc102`): TLS front, YARP forward to Python, fallback counter, golden recorder, messenger, `PyRandom` port. Phase 2 (moving endpoints over) never started | [dotnetVersion/README.md](../dotnetVersion/README.md) |
| Rewrite | decided 2026-12-26: .NET 10 for server and launcher, PostgreSQL through EF Core/Npgsql, launcher in MAUI Blazor (Rust dropped), Clean Architecture, no Python called on the new branch. Roadmap drafted 2026-12-26 and the user's answers recorded (branch `dotnet-version`, Solo or Private deploy mode, Internet play, save moves to PostgreSQL, Story Mode cards written into the client's card data); no code | [dotnet-roadmap.md](dotnet-roadmap.md) |

## Game features with the 3Sea client

| Feature | State (2026-12-26) | Evidence |
|---|---|---|
| Login, lobby, manager, Shop, Market, trades | work | Phase 0 (2026-11-08); used in `captures\http_config.log` (2026-12-05 to 12-17) |
| VS COM, League, Cup matches | play to their result | `captures\http_config.log`: League matches 2026-12-10 22:45 and 23:16, Cup matches 2026-12-06 and 2026-12-10, each with its `/end` |
| Rank 1 vs 1 against a virtual manager | fixed: no quit at 5 minutes (`26538a5`, live boost holds the ready); user confirmed 2026-12-25 | [3sea-client.md](3sea-client.md), "Open defects" |
| League since the Rank fix | not confirmed. Fix 2 makes every match hold its first ready until the first match update. The log's last League matches (2026-12-10 22:45, 23:16) came before fix 2 was committed (2026-12-11 06:51), so they may not have run it | same |
| World Cup (opt-in; on in this PC's `fo3.local.env`) | server side and the menu button fix (`83da594`) are on `develop`; not played. The log's last World Cup request is from 2026-12-06, before the fix. `python tools\wc_menu.py install` has to be run again, with the game closed, to swap in the fixed button | [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md) |
| Player packs with a + range (min and max grade) | on `develop` (`8e0419c`); the user has not reported a check in the game | [player-pack-grade-range.md](player-pack-grade-range.md) |
| Formasi work rate tab (attack/defend per player) | done on branch `claude/project-thread-47vuhn` (`3f654a1`), **not merged** into `develop`; not checked in the game | the branch's own `docs/fo3-offline-gap-analysis.md` (row 15) |
| Staff extras, 7 consumables, upgrade odds, more cups, new admin page | on `develop` | [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md) |
| Pictures (crests, faces, staff, Shop art) | served from `gamedata\cdn` (unpacked from `cdn/fo3id-cdn.zip`; present on this PC) | [3sea-client.md](3sea-client.md) |
| Not built | play against other people, Road to World, 8 other modes; on 2026-11-08, 188 of the 426 endpoints the client calls got the generic fallback | README "Not done"; the 2026-11-08 survey |

## Open defects

| Defect | Status (2026-12-26) | Evidence |
|---|---|---|
| League since the Rank fix | not confirmed by the user; if a League match hangs at its ready step, the boost hold is the suspect | [3sea-client.md](3sea-client.md) |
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
launcher, phases A to G); the user answered its questions on 2026-12-26; no code of it is
written. Branch: `dotnet-version`.

## Decisions kept

| Date | Decision | Why |
|---|---|---|
| 2026-11-08 | Target the 3Sea client (build 655130, region TH) | the client the user has |
| 2026-11-08 | This repository is a fork that no longer follows upstream (diff base `87b57b4`) | features went another way |
| 2026-11 | The server never writes into the client folder; client-editing tools (`tools/wc_menu.py`, `tools/fo4_season.py`) run only by hand, keep a backup and have `restore` | keep the user's client safe |
| 2026-11 | No DRM, no XignCode or other anti-cheat bypass | policy |
| 2026-12-10 | Rank fix 1 (skip to the setting stage) reverted; fix 2 (live boost) kept | fix 1 hung the matching screen |
| 2026-12-26 | Item 4: branch `dotnet-version`; server deployed as Solo or Private; Private over the Internet too; the save moves to PostgreSQL; Story Mode players written into the client's card data by the launcher (opt-in, backup, restore), never a patch of `fifazf.exe` | user's answers to the roadmap questions; the card-data method is proven by `tools/fo4_season.py`; the exe is Themida-packed and XignCode-guarded |
| 2026-12-26 | Rewrite in .NET 10 for both server and launcher: PostgreSQL through EF Core/Npgsql, MAUI Blazor launcher; Rust dropped (user's choice on the decision card, the recommended option) | builds on the tested `dotnetVersion/` code (PRNG, messenger, proxy); the SDK is on the PC; the protocols do not force a language |

## Risk register

| Risk | Likelihood | Impact | Treatment | Status |
|---|---|---|---|---|
| The Rank fix's ready hold stops another mode (League, Cup, World Cup) | low | medium | the user plays one League match; if it hangs, limit the hold to ladder matches | open |
| The work rate branch drifts from `develop` | medium | low | merge it or drop it | open |
| Work only on the PC is lost (the device shell cannot push to GitHub) | low | high | push through a git bundle after each session; on 2026-12-26 GitHub's `develop` matched the PC | open |
| The public repository carries EA data (`cdn/fo3id-cdn.zip`, `externalAssets/`) | n/a | medium | recorded in [3sea-client.md](3sea-client.md); the user's call | accepted |
| The game client's TLS ClientHello (offered versions and ciphers) has not been checked | unknown | medium | capture it in Wireshark before the TLS front changes (roadmap spike S2; matters for a Linux container, whose OpenSSL refuses TLS 1.0/1.1 by default) | open |
| Docker cannot run on the user's PC (CNNB886) for the containerised server | low | medium | checked 2026-12-26 (read-only): Windows 11, WSL2, Docker Desktop 4.103 / Engine 29.10.2 runs Linux containers; .NET SDK 10.0.405 and the maui-windows workload are installed | closed |
| Two clients do not stay in sync through our relay (real multiplayer never tried: today's PvP matches hold one user) | unknown | high | roadmap spike M0 in phase A; fallback: async matches against another user's club | open |
| The client sends no per-user identity after sign-in (headers never logged) | unknown | high | roadmap spike S1; fallback: tell users apart by client IP | open |
| A rewrite breaks what the client expects | medium | high | golden recordings and the fallback counter (Phase 1) as the reference before switching | open |
| Docs go stale across threads | medium | medium | this page is updated with every state change | open |

## Other pages

- [dotnet-roadmap.md](dotnet-roadmap.md): the .NET 10 rewrite roadmap (draft, 2026-12-26).
- [3sea-client.md](3sea-client.md): client profiles, setup, ports, the Rank fix in full.
- [fo3-offline-gap-analysis.md](fo3-offline-gap-analysis.md): what was taken from FO3 OFFLINE 2.1.8.
- [player-pack-grade-range.md](player-pack-grade-range.md): the + range of player packs.
- [new-machine.md](new-machine.md): moving the server to another PC.
- [../README.md](../README.md): the feature list (written for the FO3 ID client).
- [../FO3ID-private-server.md](../FO3ID-private-server.md): the first research notes (2026-10-30), kept as history.
