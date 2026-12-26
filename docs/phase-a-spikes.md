# Phase A spikes: questions, method, answers

_Updated 2026-12-26. Status: **S4 and S5 answered yes; S1 and S2 read from the client's code, their
recording on CNNB886 open; S3 (M0) not run yet**. Roadmap: [dotnet-roadmap.md](dotnet-roadmap.md)
section 8._

Each spike ends in a written yes or no with its evidence. Recordings of real sessions stay on the
user's PC (`captures/`, not in git): this repository is public.

"Read from the client" below means its own files, read only: the AS3 code of
`data/ui/libs/Module.big` and the screens' `data/ui/*.big` (`tools/re/gfxx.py`, `abc.py` on
`develop`), and the memory dump of `fifazf.exe` (`captures\memdump3`, addresses as in the running
program). The test files for the PC are in `captures\phase-a\` there: `record_play.bat` (S1, S2,
golden recordings), `second_client.bat` (S1, S3), `growth_test.bat` (S4).

| Spike | Question | Pass when | Answer |
|---|---|---|---|
| S1 identity | After `/publisher/garena/sign`, do the client's REST requests carry something that tells one user from another (header, cookie, token)? | the headers of a whole session are recorded and compared | no identity of its own (read from the client); a cookie set at sign-in should come back; recording open (below) |
| S2 TLS | Which TLS versions and ciphers does the client's ClientHello offer, and does a Linux container accept them? | the ClientHello of a real session is recorded | expected **yes**, TLS 1.2 (below); recording open |
| S3 = M0 two clients | Do two clients with two named users play one match in step through our relay? | both show the kick-off and the same score after 2 minutes | not run |
| S4 extra growth | What do `/extra/growth` and `/static/db/PLAYER_EXTRA_GROWTH` do, and can they carry Story Mode training? | the shape and the effect are read from the client | **yes** (2026-12-26, below); seeing it in a match is open |
| S5 Docker | Does CNNB886 run Linux containers? | `docker info` | **yes** (2026-12-26, roadmap section 5) |

## S1: what the client's HTTP code does

Read from the client (request set-up at `fifazf` 0x93f260 to 0x93fc80): REST goes through a libcurl
built into the exe, not through Windows. The only headers it sets, compression aside, are
`Connection`, `Content-Type` and `Expect`; nothing names the user. Its cookie engine is on (`CURLOPT_COOKIEFILE ""`) and one
handle is used again for the plain requests, so a cookie set in the answer to
`/publisher/garena/sign` should come back on the later ones. **Assumed** until the recording shows
it: the test server sets such a cookie, and the second client signs in with another token.

## S2: what the client offers

Read from the client: the exe holds `libcurl/7.48.0` with `OpenSSL/1.0.1c` and leaves
`CURLOPT_SSLVERSION` at its default. That OpenSSL offers up to TLS 1.2, so it should connect to the
container as it is. Certificate checks are off (`SSL_VERIFYPEER` and `SSL_VERIFYHOST` 0), which is
why any certificate is accepted.

## S2: what the container accepts

Measured 2026-12-26 on the image this branch builds (`aspnet:10.0-noble-chiseled`), with
`openssl s_client`: TLS 1.2 (`ECDHE-RSA-AES256-GCM-SHA384`) and TLS 1.3 connect; TLS 1.0 and 1.1
are refused with a `protocol version` alert. So the container works as it is when the client
offers TLS 1.2 or newer.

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

Still open: seeing it. `growth_test.bat` takes the speed out of the user's forwards in the answers
only (the save does not change); if they crawl in the Training Ground, the chain is confirmed.
