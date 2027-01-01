# Phase B: a League match on the .NET server

_Updated 2027-01-01. Status: **in progress**, PR 2 of 5 (save, client data, managers, lobby). Not
playable yet: a match needs PR 3. Not tried with the real client since phase A: the answers are compared
with the recorded ones._

Scope and acceptance come from the [roadmap](dotnet-roadmap.md), section 8 row B. The reference is the
Python server on `develop`; the evidence is two sessions of the real client recorded on 2026-12-27
([phase-a-spikes.md](phase-a-spikes.md)). They hold the user's save, so they stay on the user's PC and
are never committed.

## Done when

1. The user plays a League match from the lobby to its result on this branch, no Python running.
2. The save made by the Python server (`state.json`) is in PostgreSQL with nothing lost: what phase B
   does not use yet is kept for phase C.
3. Every request of the recorded League session gets the recorded answer, apart from times, random
   values and the features listed under "Off until phase C".
4. A restart of the server or of the container loses nothing.
5. VS COM and the Shop's basics (list, buy, open a pack) work.
6. A launcher starts the game against the server and brings it the client's card database; the client
   folder is only read.

## Pull requests

| PR | What | Checked by | State |
|---|---|---|---|
| 1 | sign-in with the cookie `connect.sid`, sessions, constant tables, pictures | tests; the two recordings replayed: 139 and 115 answers the same, none wrong but those below | merged (PR #6) |
| 2 | save tables, `state.json` import, client data, card rules, managers, lobby | replay; golden file `lobby.json`; the game reaches the lobby (to be tried together with PR 3) | in review |
| 3 | squad, tactics, roles; VS COM; League up to `/end` | replay; a match in the game | |
| 4 | Shop basics | replay; the game | |
| 5 | minimal launcher | the game started by it: acceptance | |

The replay after PR 2, from the save the recording starts with: League 143 answers the same, 28 differ,
47 requests nobody handles yet; Rank 120, 28 and 67. What differs, and why: times; the messenger's port
(the replay uses another one); item names of the user's own shop settings (PR 4); `playtime`, which the
Python server counts up between requests (PR 3); what is off until phase C or comes with PR 4. In
`/coach/me` nothing else differs: squad, 190 cards with their prices, 28 team colors, staff, formations
and the FW/MF/DF ratings are the recorded ones.

## Decisions

| Decision | Why |
|---|---|
| Constant tables are files in `responses/`, written once by the Python server's own code, one file per path | the code that builds them has no other use here; a file can be read and changed without a build |
| The pictures are read out of `cdn/fo3id-cdn.zip` in place | no unpacked copy to keep in the container |
| A session is a random id in the cookie; the database keeps only its SHA-256; a new sign-in ends the one before | a copy of the database lets nobody in; one client per account |
| `Private` refuses every sign-in until phase F gives it accounts | no open door in the meantime |
| The save keeps the keys of `state.json` in JSON columns next to real columns for what is queried (accounts, managers, cards); unknown keys are kept | a lossless import, and phase C finds its data there |
| The card catalog stays the file `fifadb.sqlite`, loaded into memory at the start, not tables in PostgreSQL as roadmap section 5 says | 60,174 read-only rows that come from the client; every rule scans them, and the Python server's slowest answers were SQL over them |
| A change of the save locks the account's row, reads the whole save, changes it and stores what differs, in one transaction | the game sends several requests at once; the Python server lost changes that way. A save is about 200 cards, so reading it whole is cheap |
| Cards, formations and stadiums are files the server is given (`PUT /clientdata/...` on the admin port), not read from the client folder | the server runs in a container without the client; the launcher (PR 5) brings them |
| The save goes in and out as `state.json` on the admin port; an existing one is replaced only on request | the user can go back to the Python server with everything played here |
| The admin port accepts only loopback names (`localhost`, `127.0.0.1`) | a web page could otherwise point its own name at 127.0.0.1 and read or replace the save |
| A new manager gets a random id; the Python server numbered them by slot | a deleted manager's id must not lead to the next one in the slot |
| Menus of what is not ported are left out of the account's `features` | the client hides a button whose feature is missing (`MainMenuContainer.featureCheck`, `FeatureManager.checkOne` in its AS3); each comes back with the PR that ports it |
| The launcher of phase B is a small console program around a library; phase D puts the MAUI Blazor app on the same library | the acceptance needs a start button, not an interface |

## Off until phase C

Answered the way the Python server answers when the feature is switched off or empty, so the client
stays calm: missions and quests, messenger contacts, leaderboards and the Rank record, clubs, market
offers, gifts. Their menus are hidden, as are Cup, Road to World, friendlies, upgrades, trades and the
staff's tab. Shop and items are hidden until PR 4. The save keeps what belongs to them.

## Golden files

`tests/FO3.Infrastructure.Tests/Golden/lobby.json` holds a made-up client (318 cards with random
attributes, a few formations, 61 stadiums), a made-up save with every odd corner we know (holes in the
squad, a second-team card on the team sheet, cards without an id, spent contracts, unknown keys) and the
Python server's own answers to 57 requests. Nothing in it comes from the game or from a real save. The
script that made it runs the Python server of `develop` (`9df5697`) and is kept outside the repository, in
the project's files (`phase-b/gen_lobby_golden.py`), because this branch holds no Python.

By hand, the same rules were also compared with the Python server's on the real client's 60,174 cards:
every rating, 191 team colors, prices for all ratings and grades, 25 clubs, 300 random changes of the
options. They are the same, but for the order of clubs of equal strength in a list.

## Found on the way

- A path with a dot in it (`/static/db/STATICVALUES/PlayerLock.duration`, asked at every start) got a
  404 with no body: ASP.NET's default fallback route takes it for a file name. Fixed with a test.
