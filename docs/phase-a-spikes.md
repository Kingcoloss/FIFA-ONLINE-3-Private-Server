# Phase A spikes: questions, method, answers

_Updated 2027-01-01. Status: **S1, S2, S4 and S5 answered yes, each seen with the real client; S3
(M0) put off by the user to the start of phase F**. Golden recordings: a Rank and a League match, both to their end. Roadmap:
[dotnet-roadmap.md](dotnet-roadmap.md) section 8._

Each spike ends in a written yes or no with its evidence. Recordings of real sessions stay on the
user's PC (`captures/`, not in git): this repository is public.

"Read from the client" below means its own files, read only: the AS3 code of
`data/ui/libs/Module.big` and the screens' `data/ui/*.big` (`tools/re/gfxx.py`, `abc.py` on
`develop`), and the memory dump of `fifazf.exe` (`captures\memdump3`, addresses as in the running
program). The test files for the PC are in `captures\phase-a\` there: `record_play.bat` (S1, S2,
golden recordings), `second_client.bat` (S3), `growth_test.bat` (S4). The user runs them from
`C:\MyProjects\FO3-SoloServer`, a copy of `develop`'s Python server made to play on during the rewrite.

| Spike | Question | Pass when | Answer |
|---|---|---|---|
| S1 identity | After `/publisher/garena/sign`, do the client's REST requests carry something that tells one user from another (header, cookie, token)? | the headers of a whole session are recorded and compared | **yes** (2026-12-27, below): not by itself, but the cookie the server sets at sign-in comes back on every later API request, and named `connect.sid` it reaches the messenger too |
| S2 TLS | Which TLS versions and ciphers does the client's ClientHello offer, and does a Linux container accept them? | the ClientHello of a real session is recorded | **yes** (2026-12-27, below): it offers up to TLS 1.2, and our container answers its recorded ClientHello |
| S3 = M0 two clients | Do two clients with two named users play one match in step through our relay? | both show the kick-off and the same score after 2 minutes | **not run**: put off by the user (2027-01-01) to the start of phase F, the first phase that needs it. First step then: `second_client.bat`, does a second copy of the game reach the lobby |
| S4 extra growth | What do `/extra/growth` and `/static/db/PLAYER_EXTRA_GROWTH` do, and can they carry Story Mode training? | the shape and the effect are read from the client | **yes** (read 2026-12-26, seen in a League match 2027-01-01, below) |
| S5 Docker | Does CNNB886 run Linux containers? | `docker info` | **yes** (2026-12-26, roadmap section 5) |

## The recorded sessions

Both on 2026-12-27, CNNB886, the 3Sea client on `develop`'s server code, unchanged except for one test
cookie at sign-in. They stay on the PC (`captures\golden\` in the FO3-SoloServer folder) because they
hold the user's save.

| Session | What it holds | Requests |
|---|---|---|
| `session-20261227-210515` | sign-in, lobby, Shop lists, matchmaking, a whole Rank match against a virtual manager with its `/end` (21:07 to 21:21), a clean exit | 215 |
| `session-20261227-214926` | sign-in, lobby, achievement rewards, a whole League match with its `/end` (21:51 to 22:06), back to the lobby, a clean exit | 218 |

That covers what phase B needs first. Not recorded: the Market, a player upgrade and most of the
squad screens (phase C, except the squad screens). Two answers of the Python server were slow and are
worth a look when they are ported: `/static/info/teamcolor` (27.4 s and 12.8 s) and
`/ladder/friends/info` (11.9 s).

## S1: telling one user from another

**Yes, with a cookie that the server sets in its answer to `POST /publisher/garena/sign`.**

Recorded (numbers from the first session; the second one agrees):

- The client sends no identity of its own. Its only headers are `Host`, `Accept`, `Connection`,
  `Content-Type`, `Content-Length`, `Expect`, `If-Modified-Since` and `Cookie`; the launcher's token
  appears only in the body of the sign request.
- The test cookie came back on all 166 later API requests.
- 49 requests came without it: the two before it was set (`/info/server/locale` and the sign
  request itself), and the pictures (`/cdn/...`, `/club/<id>/emblem/small.png`), which are fetched
  another way. So a picture must be served without a sign-in, and must not depend on who asks.

This agrees with the client's code (request set-up at `fifazf` 0x93f260 to 0x93fc80): cookie engine
on (`CURLOPT_COOKIEFILE ""`), one handle used again for the plain requests.

**The cookie has to be called `connect.sid`.** The messenger (TCP) has no cookies: its `auth` and
`signon` messages carry a `sessionid`. The client fills it from the cookie of that name: after an
answer it looks `connect.sid` up in libcurl's list (0x95db20, 0x94e9d0) and keeps the value for the
messenger (0x92a350, 0x969e50). Seen both ways: with the test cookie under another name (first
session) `sessionid` was empty; under this name (second session) `auth` and `signon` carried exactly
the cookie's value. So one cookie ties both channels to the same user.

For phase B: sign-in makes a random session id, sends it as `connect.sid`, and stores which account
it belongs to. The fallback "tell users apart by client IP" is not needed.

## S2: TLS

**Yes.** The recorded ClientHello offers up to TLS 1.2, 66 cipher suites starting with
`ECDHE-RSA-AES256-GCM-SHA384`, the server name `APSEODESK172` and no ALPN (so HTTP/1.1). This fits
the `OpenSSL/1.0.1c` inside the exe (its `libcurl/7.48.0` leaves the version at the default). It
checks no certificate (`SSL_VERIFYPEER` and `SSL_VERIFYHOST` 0), so any is accepted.

The container (`aspnet:10.0-noble-chiseled`, the image this branch builds) takes TLS 1.2 and 1.3 and
refuses 1.0 and 1.1 (measured 2026-12-26 with `openssl s_client`). The recorded ClientHello, sent to
it byte for byte on 2026-12-27, got a TLS 1.2 ServerHello with `ECDHE-RSA-AES256-GCM-SHA384`.
`ServerTests` repeats this on every build, so a change that shuts the game out fails the tests.

## S4: extra growth, and what it means for Story Mode

**Yes: a number the server sends for one card reaches the match, with no change to the client.**

What it is: the client's own "growth expansion" tab on a player at the highest level. The user
spends the coach's growth points (SP) on single attributes of a card.

- `PUT /player/<card id>/extra/growth {"stats": {<attribute>: <increase>}}`.
- `/static/db/PLAYER_EXTRA_GROWTH`: `config.point {coach_limit, player_limit, match_limit}`,
  `config.record`, `config.show_attainment`, `records`, `statgroups {<attribute>: <group>}`,
  `growth {<group>: [{min, max, require}]}`. The game settings screens read `config.point`, so `{}`
  is not enough once the feature is on.
- On with the account feature `teammanagement.playermanagement.expansion`.
- A card carries `sp {used, stats {<attribute>: <increase>}}`; the coach carries `sp {total, used}`.

How it reaches the match (read from the client):

1. `PlayerListUtil.fillPlayerStaticData` makes `staticdata.statusAttribute` of each card: database
   value + (level - 1) + the grade's boost.
2. `PlayerListUtil.checkGrowthBoostPlayer` adds `sp.stats` to it. It checks neither level, limit
   nor owner, and adds negative numbers too.
3. `ApplyGameSettings` / `PopulateGameSettings` hand both teams to the exe, which reads
   `staticdata.statusAttribute.<attribute>` as the player's number (0x94a049) and turns it into the
   engine's 1 to 100 through a table (0x9444f0, table 0x158a600), adding the condition. A sum over
   150 counts as 150: 50 is 50, 100 is 76, 120 is 86, 150 is 99. A sum below 0 reads outside that
   table, so the server must never send one.

What follows for Story Mode:

- Training can be `sp.stats` on a card, computed by the server for every match.
- **A made-up player may not need the client's files either.** The client looks a card up in its
  own database only when the server did not send `staticdata` (`needCaching`). The exe takes
  attributes, names, height, weight, birth date, foot, traits and skill moves from that same
  object. So the server could send a whole player. Not tried: how the exe and the screens treat a
  card number that is not in the client's database (face, season badge, card picture).
- Both teams' numbers come from the server's answers, so in a two-player match both clients get
  the same ones.

Seen in the game with `growth_test.bat`, which takes acceleration and sprint speed out of the user's
three forwards in the server's answers (27 instead of about 130) and works on a copy of the save:

- **2027-01-01, a League match (22:06 to 22:14): confirmed.** The user saw the numbers on the cards
  change and the forwards run much slower. No client file was touched, and the real save did not
  change.
- 2026-12-27, Training Ground: the forwards ran as fast as ever, but that place cannot show
  anything: in practice mode the exe ignores the attributes and gives all of the user's players 99
  and all opponents 0 (0x94a21f to 0x94a293; `practiceMode` is read at 0x9a05f0 and set by
  `BeginnersGuideManager.onPracticeStarted`). So Story Mode training will not show there either.

Checked with lowered numbers only. Raised ones take the same path (the sum, capped at 150).
