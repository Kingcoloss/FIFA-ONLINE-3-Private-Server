# FO3 OFFLINE 2.1.8 compared with this server: gap analysis and port

> On the branch `dotnet-version` this page is reference material for the port: it describes the
> Python server, and every script it names is on `develop`.

Updated 2026-12-26. Status: analysis done; items 1 to 6 and the admin page done and on
`develop`. The World Cup is opt-in (the admin page's World Cup tab, else `FO3_WORLDCUP=1`). This
client's menu has no World Cup button, so `tools/wc_menu.py install` (run by hand) adds it. The
first button (2026-12-06) opened a blank screen and locked the menu; fixed 2026-12-10 (`83da594`,
on `develop`), it needs `install` run again on the PC; the World Cup is still not played in the
game (the server log's last World Cup request is from 2026-12-06). A 15th item, the Formasi work
rate tab, is done on branch `claude/project-thread-47vuhn` (`3f654a1`) but not merged into
`develop`, so this page on `develop` does not list it yet.

A second local server sits on the development PC at `C:\FO3-Server-Offline` ("FO3 OFFLINE",
version 2.1.8, a Vietnamese community distribution with its own launcher). It ships only compiled
Python 3.11 (`Server\*.pyc`) and was reported as "a newer patch that cannot start the game". This
page records what it has that this server lacks, what was ported, and what is left out on purpose.

## Method (read-only)

The other server's folder was only read. Its original `.pyc` files are in
`Backups\PortEnv_20261205_142512\Server` (the live ones were rebuilt on 2026-12-05 by a local
port-number edit, `PortCustomization\`); the analysis uses the originals.

1. A copy of its own Python 3.11.9 runtime (Authenticode-signed by the Python Software
   Foundation) runs outside its folder with no `site` and no access to its `Server` folder.
2. Every code object of each `.pyc` was hashed (bytecode, constants, names) and matched by name
   against this repository compiled by the same Python: `develop` and `upstream/main`.
3. A small pseudo-decompiler turned each module into readable pseudo-source (expressions rebuilt,
   control flow kept as labels and gotos). Output and tools are outside both trees, in
   `C:\MyProjects\FO3-Offline-RE` (`pseudo-2.1.8\*.py.txt`, `tools\`). They are not committed:
   the files carry the distributor's own texts.

## What the other server is

It is a fork of the same GPL-3.0 project (soloplayer24/FIFA-ONLINE-3-Private-Server), taken
around 2026-10-30/31: its `http_config` matches upstream commit `c6ef9f4` best (267 identical
functions), then grew on its own (279 functions of its own, 8 extra modules). This server took
the other road: `develop` has 866 `http_config` functions the other one has no name for. So the
other server is newer by date, not a superset: porting means picking its features, never copying
its files over ours.

| Module (2.1.8) | Size | What it is |
|---|---:|---|
| `http_config.pyc` | 735 code objects | the API, forked early (see above) |
| `offline_worldcup.pyc` | 55 | World Cup 2014 mode and extra cups |
| `offline_ranked.pyc` | 88 | ranked 1v1 / manager mode against generated opponents (Elo, 15 divisions, Top 100) |
| `offline_staff.pyc` | 45 | staff (recruit, appoint, study, expand slots) |
| `offline_items.pyc` | 7 | 8 consumable items on the random-box use screen |
| `offline_notice.pyc` | 7 | notice page fetched from the distributor's GitHub |
| `patch_game_db.pyc`, `eadb.pyc`, `bigdir.pyc` | 59 | edits the client's `data_0.big` and `externalAssets` |
| `find_game.pyc` | 7 | finds the client and copies a launcher and an XignCode bypass stub into it |
| `security_auth.pyc` | 4 | HMAC token: the server refuses to run unless its launcher started it |
| `admin.pyc`, `messenger.pyc`, `start_all.pyc`, `gen_teams.pyc` | | forks of ours |

## Why it does not start the game

Not fixed here (this server is the one that runs), recorded for the next reader. Its own logs
(`PortCustomization\fo3-launch-*.log`, `Server\server_log.txt`, 2026-12-05):

- `fifazf.exe` starts, runs about 48 s and exits (once with 0xC0000005), and the https server's
  log (`captures\http_config.log`) is never created: the client never reached port 443;
- earlier the same evening its https server failed with WinError 10048 (443 already in use), and
  its ports had been moved to 38088/38002/38003 by the local edit;
- its client set-up writes into the client folder (a replaced `Xigncode\xcorona.xem`, its own
  `fifalauncher_offline.exe`), which this project does not do.

The same client (`C:\32795`) plays through this server on that PC: `captures/http_config.log` of
the main checkout has a full Ladder_PvP_1v1 match on 2026-12-05 22:47-22:50.

## Gap table

| # | Area | FO3 OFFLINE 2.1.8 | This server (`develop`) | Decision |
|---|---|---|---|---|
| 1 | World Cup mode | `/worldcup`, WorldCup_PvE with 3 draws (10001 real groups, 10002 by pots, 10003 all random), 32 nations, groups + knock-out + third place, reputation points (RP) and 35 quests, World Cup Live (64 real 2014 fixtures), `/static/db/WORLDCUPTEAMS`, `SORTWORLDCUPTEAM`, `REPUTATIONQUEST`. Off by default (`FO3_ENABLE_WORLDCUP=0` hides the menu); its data is its own `gamedata\wc2014.json` | none: `/cup/list?type=wcpve` answers `[]`; the client's own World Cup code is there (`WCProxyImpl`, `WCControllerImpl` on top of the cup classes; `WCFrontScreen` .. `WCRewardScreen`) | port (P1), opt-in, from our own data |
| 2 | More cups | UCL (32 clubs), Club World Cup (8), EURO (16 nations), WC14 cup (16 nations) are in its `CUP_DEFS`, but its `/cup/list` never lists them (dead code); `GET /cup/<id>/phase/<n>/reward` | 2 cups of 16 clubs | port (P1) with item 1 |
| 3 | Staff extras | `/staff/expand`, `/staff/openslot`, `/staff/status/expand`; admin: add, delete, appoint, auto-appoint, unlock all | recruit, appoint, study, enhance, recontract | port (P2) |
| 4 | Consumables | 93000101..108: team EXP +1,000, manager EXP +5,000, free sale coupon, upgrade +20 points, upgrade guard, contracts +100, club capacity +50, 10 Liga simulation tickets | Shop items and boxes, no such consumables | port (P2) |
| 5 | Upgrade odds | admin sets the base odds per grade (`enhance_config`) | fixed `ENHANCE_RATE`; a ready patch `C:\FO3-Server-Offline\PrivateServerEnhancement\enhancement-rates.patch` adds `FO3_ENHANCE_RATES` | port (P2) |
| 6 | Small endpoints | `/league2/cup/end`, `/match/<id>/side/<side>/team/formations`, `/account/features`, `/telemetry/ui/errors` (logged), `/static/db/STATICVALUES/<key>`, `/static/db/LEAGUE2DIFFICULTY` | `STATICVALUES/<key>` and `LEAGUE2DIFFICULTY` come from `responses/`; the others fall back to `{}` / `{"result": true}` | checked, nothing to port (see "Port status") |
| 7 | Player form | condition rolled per match from the card's consistency type and grade | left out on purpose (native scale unknown, see `http_config.py` "Boost mental status") | review (P3) |
| 8 | Ranked | Elo, 15 divisions, generated opponents with special cards, Top 100, pushes over a TCP IPC port | ladder 1v1/2v2/3v3/manager against 2,000 virtual managers, King of the Hill, seasons | covered, not ported |
| 9 | Prices | admin price multiplier, per-card jitter | admin economy (player/pack multipliers, dynamic Market) | covered |
| 10 | Match settings | admin stadium / time / weather | admin pre-match settings (issue #31) | covered |
| 11 | Client patches | `patch_game_db` (AC Milan kits and crest into `data_0.big`, faces, branding, duplicate legends, TTCN rating), admin "sync faces" and language sync into the game folder | the server never writes the client; serves language, crests and faces itself (opt-in tools run by hand, `tools/fo4_season.py` and `tools/wc_menu.py`, keep a copy and have `restore`) | left out (policy) |
| 12 | Launcher lock, XignCode stub | `security_auth`, `find_game.setup_game` | none | left out (policy: no DRM, no anti-cheat bypass) |
| 13 | Notice from the distributor's GitHub, branding, donation links | `offline_notice` | admin notice picture | left out |
| 14 | Port settings (local edit of 2026-12-05) | ports read from its `config.json` | `FO3_ADMIN_PORT`, `FO3_MESSENGER_PORT`, `FO3_RELAY_PORT`, `FO3_HTTP_BIND` in `fo3.local.env`; `start_all.py` moves the first three off a taken port | covered |

Separate from the other server: `upstream/main` has 40 commits that `develop` lacks (2026-11-06
to 11-14: Arena, Survival, Loan squad, club emblems, Classic world with AC Milan, Kontrak pemain,
issue #44). They come with source and history, so they are a merge, not a port.

## Port status

| # | Item | Status | Commit |
|---|---|---|---|
| 1 | World Cup mode | done, opt-in: the admin page's World Cup tab (`gamedata/worldcup.json`), else `FO3_WORLDCUP=1` in `fo3.local.env`, turns on Single > World Cup (off by default, as in FO3 OFFLINE). This client build's menu (`MenuScreen.gfx`, `MainMenuInfoDefines`) lists only League, Cup and Road to World under Single, and no screen opens the World Cup zone, so the switch alone showed nothing (reported 2026-12-06): `tools/wc_menu.py install`, run by hand with the game closed, adds the entry to `data/ui/MenuScreen.big` (a copy in `backup/wcmenu/`, `restore` puts it back; `play.bat` never runs it), and the button then follows the switch (`features.mainmenu.singlemode.worldcup`). Built on our cup code and the client's own World Cup screens. The 32 teams are national teams our fifadb has a full squad for (not its `wc2014.json`): the 2014 nations it has, and for each one it lacks (Argentina, Chile, Croatia, ..) the strongest team of the same confederation not yet in. Three draws: 10001 the 2014 groups; 10002 by the 2014 pots (Brazil heads group A, one team of each pot per group, at most 2 European teams and 1 of any other confederation); 10003 at random. I pick a nation and order its 23 (the first 11 start), play 3 group matches, then the last 16 to the final, with a third-place match. Rewards: EP (30,000 x the level, x1 amateur .. x5 legendary, shared by place as in the cups) and reputation points (RP: 100 for the title, 60, 50, 40, 30 quarter-final, 20 last 16, 10 group exit, x the level; up to 5,000 a week). World Cup matches give my club's cards no EXP and count in their own record (`/worldcup` pve), not the cup one. Not offered: World Cup PvP and Live, reputation quests and rewards (empty lists), flag pictures (`externalAssets/wcountries` is not in our CDN, so the game shows its placeholders). Checked by `test_league.py` and `tools/wc_menu.py selftest` (the menu edit on this PC's client, in memory). 2026-12-10: the first button gave a blank screen and a dead menu, and the server got no request: its entry had `Screen: null`, and `ZoneManager.switchZoneTo` turns the menu off and builds the zone with that Screen as its first screen (only the screen's `configUI` turns the menu on again); Road to World and League get theirs from `CommonSubMenu.ProcessClick`, which has no World Cup case. The entry now has `Screen: "WCFrontScreen.swf"` (`Enums.SCREEN_WC_FRONT`), as Cup's has its front; `install` swaps the old entry for it (from the backup), `status` calls the old one "old World Cup button (blank screen)" (exit 1). Not yet played in the game client | `9031da5`, `33322c8`, `83da594` |
| 2 | More cups | done: cups of 8, 16 or 32 clubs, with groups of 4 or a knock-out only, and a third-place match when the cup has one; group winners meet another group's runner-up, so two clubs of one group can meet again only in the final. Two new cups: Grand Club Cup (32 clubs, 8 groups, then last 16 to final, 100,000 EP) and Knock-out Cup (8 clubs, quarter-final to final, 20,000 EP). Prize by place: champion all, runner-up 50%, third 40%, fourth 35%, quarter-final 20%, last 16 15%, group exit 10%. `GET /cup/<id>/phase/<n>/reward` answers `[]` (no prize between phases). FO3 OFFLINE's UCL/CWC/EURO/WC14 definitions were dead code there and were not ported | `9031da5` |
| 3 | Staff extras | done: the Staff roles tab's capacity button (`GET /staff/status/expand`, which the client called and got `{}`, so the button stayed hidden; `POST /staff/expand`): +5 staff for 100,000 EP (on the Economy tab's player price setting) from 30 up to 100. `/staff/openslot` is not needed: every role frame is open here. Admin page Staff tab: add by role or from the catalogue (1 to 5 stars), appoint, auto-appoint the best, refill contracts, delete | `101604c`, `56526c0` |
| 4 | Consumables | done, 7 of 8 (ids kept, 93000101..108 without 106), Shop > Dapat dikonsumsi, random-box use screen showing the item itself: team EXP +1,000, manager EXP +5,000, 10 League Simulations, club places +50 up to 1,000 (`player_limit`: `limits.players` and `firstTeam` grow, `baseplayers` stays 200; every 200 check uses it), and three armed for the next sale or upgrade: no transfer fee (Batal gives it back), +20% upgrade chance below 100%, a failed upgrade keeps its grade (Upgrade v1 and 2.5). Left out: 106, +100 match contracts, as contracts never run down here. Admin: "Instant use" item category; the Shop editor keeps an instant item's effect | `7006f0a` |
| 5 | Upgrade odds | done: `FO3_ENHANCE_RATES=4=60,9=5` in `fo3.local.env` sets the base odds of the grades it names (the ready patch, applied as is); the Upgrade screen's preview and the roll use them, virtual managers keep the defaults. Admin page Upgrade odds tab (`gamedata/enhance.json`): odds of +0..+9 with presets, the grade a failure starts dropping from, the material bonus on or off; `FO3_ENHANCE_RATES` still wins for the grades it names | `13a1613`, `56526c0` |
| 6 | Small endpoints | checked, nothing to port: `/account/features` is read only by the chat ban check (`ChattingController.checkBannedChat`), where `{}` means not banned; `STATICVALUES/<key>` and `LEAGUE2DIFFICULTY` are files in `responses/`; `/league2/cup/end`, `.../team/formations` and `/telemetry/ui/errors` were never called in our logs (every request is logged with its body anyway). `/club/ranked/season/info` stays `{}` on purpose | |
| - | Admin page | done: FO3 OFFLINE's layout (side menu in groups, top bar with the manager, EP and server time), kept all our tabs and the 6 languages; Pak & Bag gets one picker for packs and items with 16 category chips and a search on name, itemid or season (WL, 14WC) | `7df1f64`, `56526c0` |

`play.bat` stays as it is: `prepare.py`, then `start_all.py`, then `launcher\fifalauncher.exe`.
