# Running the server with the 3Sea client

> On the branch `dotnet-version` this page is reference material for the port: it describes the
> Python server, and every script it names is on `develop`.

_Updated 2026-12-26. Status: login, lobby, VS COM, League and Cup matches and Rank (Ladder PvP)
against a virtual manager work: the Rank quit after 5 minutes is fixed (the live boost feature
holds the ready until the setting screen; user confirmed 2026-12-25). A League match since that
fix is not confirmed yet (see "Open defects"). Summary of the whole project:
[current-state.md](current-state.md)._

The server was built against the Garena FO3 ID client (build 654420, region ID, Indonesian).
The 3Sea community client (build 655130, region TH, Thai) is the same game build
(`FO3_SEA_STREAM`, Blaze CVER 20200217), so most of the server applies as it is. The points
that differ are settings in `fo3conf.py`. Which client a PC has is found by itself (see
"Any client, any folder" below); these are the two profiles:

| | FO3 ID | 3Sea (default) | Setting |
|---|---|---|---|
| Client folder (searched first; any folder is found) | `D:\FO3ID\32795` | `F:\FOServer\3Sea FIFA Online 3` | `FO3_GAME` |
| Downloaded CDN copy (crests, faces, Shop art) | `_cache\games\fo3id` | none | `FO3_ASSETS` |
| Language sent to the client | `ind` | `tha` | `FO3_LANGUAGE` |
| UI strings | `externalAssets/language_ind.big` (cache) | loose `data/ui/external/LANGUAGESTRING_THA.json` | follows the language |
| Region in `/info/server/config` and Blaze | `ID` | `TH` | `FO3_REGION` |
| fifadb licensing / name tables | `permid`, `namesind` | `permth`, `namestha` | follow region and language |
| Game command line | `region id`, `PUBLISHING_REGION=ID` | `region th`, `PUBLISHING_REGION=TH` | `FO3_LAUNCH_REGION` |

## Any client, any folder

The PCs this runs on do not have the same client, so nothing is tied to one folder:

1. environment variables (`FO3_GAME`, `FO3_CLIENT`, ...) win;
2. then `fo3.local.env` in the repository folder (this PC's own `NAME=value` lines, not in
   git), written by `python fo3conf.py set "<client folder>" [3sea|fo3id]` or by `play.bat`
   the first time it finds a client;
3. else `fifazf.exe` is searched for: the two usual folders, every drive two folders deep, and
   the Desktop, Downloads, Games and Documents folders;
4. the profile comes from the folder: a loose `data/ui/external/LANGUAGESTRING_THA.json` is
   3Sea, `fo3id.version` or `_cache\games\fo3id` is FO3 ID. `FO3_CLIENT` overrides it.

`python fo3conf.py` shows what this PC uses and every client it found. `fifalauncher.exe` reads
the same settings, so one build works on every PC. `gamedata\fifadb.sqlite` remembers which
client it came from (`fifadb.source.json`); `play.bat` extracts it again when the client changes.

The server only reads the client folder. Nothing in this setup writes into it.

## Thai on the FO3 ID client

The FO3 ID client ships the UI strings of six languages in
`data/ui/localization/language.big` (CHI ENG IND KOR THA VIE), with `fonts_th.big` and
`tha.big` beside them, but its cache has only the Indonesian pack
(`externalAssets/language_ind.big`). `python fo3conf.py language tha` (this PC's
`fo3.local.env`) switches the game to Thai: the server then builds
`gamedata/language_tha.built.big` from the Thai strings, with the English base string for each
of the 608 keys only the newer Indonesian pack has (later items, balls, seasons). The region
stays ID (`permid`); card names come from `namestha`. Text the server writes itself (virtual
managers' chat, some screens) stays Indonesian. `python fo3conf.py language default` goes back.

## FO3 ID's pictures for 3Sea (`cdn/fo3id-cdn.zip`)

The game does not ship most of its pictures: club crests, player faces, staff, balls, league
logos, trophies, uniforms and Shop art came from Garena's CDN at run time, and each client kept
what it downloaded in `_cache\games\<publisher>\externalAssets`. The CDN is gone. The FO3 ID
client still has its copy (1,450 files, 37 MB, the one this server was built on); 3Sea ships
none, so without help its screens show placeholders.

So the server keeps that copy itself:

- `cdn/fo3id-cdn.zip` (in git, 39 MB) holds the FO3 ID client's `externalAssets` as it was.
- `play.bat` (`prepare.py`) unpacks it into `gamedata\cdn` (not in git) when the client has no
  copy of its own and `gamedata\cdn` is missing. No FO3 ID client is needed on the PC.
- The server (`http_config.py`, `asset_path`) answers each picture the client asks for at
  `https://APSEODESK172/cdn/externalAssets/...` from, in order: the server's own `assets/`,
  the pictures the admin page's Aset tab fetched from fifaaddict (`externalAssets/` in this
  repository, also where new fetches go), then `gamedata\cdn`. A picture in none of them is a
  404 and the game shows its placeholder.
- An FO3 ID client uses its own `_cache` instead (and the Aset tab saves into it, as before).
- `python fo3conf.py assets "<FO3 ID client>"` copies a client's cache into `gamedata\cdn`;
  `python tools/cdn_zip.py pack` then rebuilds the zip from it (same files give the same zip).
- 3Sea keeps its own Thai strings: the copy's `language_ind.big` is not used for it, and the
  server builds no language pack when the client has its loose
  `data/ui/external/LANGUAGESTRING_THA.json`.

The zip is EA's data out of the game client, like the fifaaddict pictures already in
`externalAssets/`; this repository is public, so pushing it publishes those files.

## Setup

1. Python 3 with `pip install cryptography`.
2. As administrator, the hosts entry `127.0.0.1 APSEODESK172`.
3. Run `play.bat`. Its first step, `prepare.py`, does the rest when it is missing: finds the
   client, extracts the player database from it (read only; 3Sea's `data_0.big` keeps
   `data/db2/fifadb.db.db2` at the same offset and size as the FO3 ID build, checked
   2026-11-08: 60,174 cards), makes `certs\server.pem` for `APSEODESK172` and builds
   `launcher\fifalauncher.exe` from `launcher\fifalauncher.cs` (kept in this repo's `launcher`
   folder, not in the game folder). It stops with what is missing, such as the hosts entry.

## Ports

| Port | What | Setting |
|---|---|---|
| 443 | https `APSEODESK172` (built into `fifazf.exe`, cannot move) | bind address `FO3_HTTP_BIND` |
| 28002, 28003 | messenger TCP, its UDP push port (the next one) | `FO3_MESSENGER_PORT` |
| 8088 | admin page | `FO3_ADMIN_PORT` (0 = off) |
| 28010 (udp) | PvP relay for Rank / Friendly matches (`tools/re/relay_emu.py`, started by `start_all.py`, log `captures\relay.log`) | `FO3_RELAY_PORT` (handed to the game as `relayServer` in `ladder_match`) |

`start_all.py` (what `play.bat` runs) checks these first. When another program already holds
the admin page's, messenger's or the relay's port, it takes the next free one (up to 100
further) and passes it to `http_config.py`, `messenger.py` and the relay; the server window
prints the port it moved to (for example `admin page on http://127.0.0.1:8089/`).
`http_config.py` hands the moved messenger and relay ports to the game, so it follows them (a
moved relay port is not yet checked in a Rank match). 28000 and 28001 are only handed to
the game on its command line; nothing listens on them. 443 cannot move, so a clash there is
only reported, with the way round it below.

When another program already holds 443 on 127.0.0.1, bind the server to another loopback
address: hosts entry `127.0.0.2 APSEODESK172` and `set FO3_HTTP_BIND=127.0.0.2` in `play.bat`.
This still fails if that program holds 443 on every address (`0.0.0.0`), as some Windows
services do; then that program has to stop while you play.

## Open defects

| Defect | Status (2026-12-26) | Evidence |
|---|---|---|
| The game closes itself during a Rank 1 vs 1 match (Ladder_PvP_1v1) | Fixed (fix 2, 26538a5, live boost holds the ready; user confirmed 2026-12-25). Fix 1 hung matchmaking and was reverted. Not confirmed yet: a League match since fix 2 (the log's last League matches, 2026-12-10 22:45 and 23:16, reached `/end` but came before fix 2 was committed, 2026-12-11 06:51) | below |
| Rank match of 2026-12-17 20:58 sent no `/end`; `CLIENT_CRASH` 2 h 36 min later (23:45) | Not investigated; not the 300 s quit (it played past 9 minutes, no `MATCH_USERCLOSE_ABNORMAL_CONNECTION`) | `captures\http_config.log` |
| Client crash 0xc0000409 after opening a draft pack, then `GET /item/depot` (2026-11-08) | Not investigated; no server error | `captures\http_config.log` of that day |

**Rank match closed after 5 minutes (fixed 2026-12-10, confirmed 2026-12-25).** Five Rank matches (2026-12-05 16:18, 22:45,
2026-12-06 10:25, 14:56 and 15:06) all ended in the first half exactly 300 s after the server pushed the match
(stage `matched`), whatever happened on the pitch. Each time the client sent the telemetry
`MATCH_USERCLOSE_ABNORMAL_CONNECTION` (state `BE_MATCH`) and `CLIENT_CLOSE`, the messenger
`safeout`, and the game's normal shutdown path ran (the same `Cleanup` call as a normal exit);
there was no server traceback and no crash. So it is not the VM: the client chose to leave on a
timer. The ladder match is the PvP type, whose native session is given the relay
`127.0.0.1:28010` (`forceRelay`), and nothing listened there; the client pings the relay
(packet type 0x4005, `tools/re/relay_emu.py`) and the pong marks the relay connected.
`start_all.py` now runs that relay (PR #2), but in the 14:56 and 15:06 matches
`captures\relay.log` got no packet at all and the match still ended at 300 s, so the relay is
not the cause (the relay stays: it costs nothing and logs any PvP traffic). The client's own
debug output (`tools\re\dbwin.py`) showed nothing either. The `ConnectionResetError` in
`messenger.py` and the `ConnectionAbortedError` in `admin.py` in the same log are side effects
(the client or a browser tab closing a socket).

The cause (2026-12-06, memory dump + Ghidra, notes in `captures\native_exit_trace.txt` and
`captures\as3_session_trace.txt`, not in git): the native `LobbyManager` tick (fifazf
`0x9717e0`) posts `MATCH_USERCLOSE_ABNORMAL_CONNECTION` 300 s after the PvP session connected
while the native match state is still CONNECTED (2), and that event's callback sets the quit
flag (`0x18abe00`, then `CLIENT_CLOSE` and a normal exit). AS3 moves the state on only with
`SetMatchState`; for the side owner that is `MatchController.onPlayerReady` (the callback of
`PUT /match/<id>/player/ready`), and only when the match stage is `setting` or `playing` at
that moment. A referee in `ConnectSession` also turns the timer off.

What happened since (2026-12-10, read from the client's own SWFs, `data/ui/*.big`, extracted
with `tools/re/gfxx.py`, not kept):
- The 2026-12-06 fix (`LADDER_NEXT_STAGE`: answer the Rank `player/ready` at `created` with
  stage `setting`) made the matching screen hang for good (user report 2026-12-10, log
  22:22:20: one `player/ready`, then nothing until the user closed the game). The matching
  screen moves on only on `MatchEvent.ON_SQUADING` (stage `squad`); `setting` does nothing
  there. It also hit Friendly, vs COM room, King of the Hill and Exhibition (all run by
  `ladder_match`). Reverted: `created` -> `squad` again for every match, so Rank played again
  but quit at 300 s until fix 2 below.
- The only `player/ready` of a Rank match is sent by `EffectMatchMaking.onMatchmakingTimerComplete`
  (the matching screen), at stage `created`. The squad and setting screens send side ready
  only, so `onPlayerReady` never sees `setting`.
- `MultiplayGameSettingScreen.onPlaying` calls `PopulateGameSettings` at kick-off in every
  Rank match, and the quit still came, so `PopulateGameSettings` does not stop the timer
  during the match (its flag is probably cleared when the match loads). Only a match state
  change or a referee are left.
- Fix 2, applied 2026-12-10 (26538a5, keeps the squad screen), works: `/account` turns on the
  `/livecenter` feature `boost`. `MatchController.sendPlayerReady` then holds the `created`
  ready (`_isReadyPending`) until a match update carries `boostweekid`
  (`processMatchWeekIDResource`, run on every match update after the stage, ->
  `processPendingReady`). `ladder_match` sets `boostweekid` null; `_pvp_side_ready` sets it to 0
  at the squad -> setting step, so the held `PUT player/ready {stage: setting}` goes out there,
  the server keeps `setting`, and `onPlayerReady` sends `SetMatchState(PLAYER_READY)`.
  `ladder_squad` still moves `created` -> `squad` by push, so the matching screen moves on as
  before. `boost` also turns on `PlayerBoostController`: `/static/db/LIVEBOOST` now answers
  `{weekid: 0, expiretime: a year ahead, liveplayers: {}}` (no boosted players; an expired
  `expiretime` would leave its player table null, which `getLiveBoostAmount` reads). Its
  `_matchWeekID` is an int (0) and equals `boostweekid` 0, so no reload happens.
  `MatchController.reset` (on the match resource's deregistration) clears the hold per match.
  Every other match carries `boostweekid` 0 from `new_match`, so its ready is held only until
  its first update (League, Cup, World Cup: not yet checked in a match since fix 2).
  Seen in `captures\http_config.log`: the Rank matches of 2026-12-14 22:33 and 2026-12-17 20:57
  each sent `PUT /match/<id>/player/ready {"stage":"setting"}` right after
  `side/left/ready {"stage":"squad"}` and no `MATCH_USERCLOSE_ABNORMAL_CONNECTION`; the first
  played to its `/end` (13 min), so `PLAYER_READY` does stop the 300 s timer. The user
  confirmed Rank no longer quits (2026-12-25).

## Checked in Phase 0 (2026-11-08)

- 3Sea's `fifazf.exe` calls `APSEODESK172` like the FO3 ID one, and region `TH` in
  `/info/server/config` is accepted (login and lobby work).
- Not checked yet: whether the client takes its Thai strings from the loose JSON when the
  server has no `language_tha.big` to send.

Known gaps: 3Sea ships no CDN cache; the server serves FO3 ID's copy (`cdn/fo3id-cdn.zip`,
above) and what the Aset tab fetched, so only pictures in neither (such as the World Cup flags,
`externalAssets/wcountries`) are the game's placeholders. The virtual managers' chat has no Thai
lines yet.
