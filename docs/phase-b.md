# Phase B: a League match on the .NET server

_Updated 2027-01-01. Status: **in progress**, PR 3 of 6 (squad and League). The server answers a League
match from the squad screen to its `/end`; what is missing for a start without Python is the launcher.
Not tried with the real client since phase A: the answers are compared with the recorded ones._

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
| 2 | save tables, `state.json` import, client data, card rules, managers, lobby | replay; golden file `lobby.json`; the game reaches the lobby (to be tried together with PR 3) | merged (PR #7) |
| 3 | squad, tactics, roles; a League season, its matches up to `/end`, Training Ground | replay; golden files `league.json` and `season.json`; a match in the game | in review |
| 4 | VS COM | replay; the game | |
| 5 | Shop basics, items | replay; the game | |
| 6 | minimal launcher | the game started by it: acceptance | |

VS COM was part of PR 3 in the first plan. It is a friendly room with messages the server sends by itself,
so it got a pull request of its own.

The replay after PR 3, from the save the recording starts with (after PR 2 in brackets):

| Recording | the same | differ | nobody handles yet |
|---|---|---|---|
| League | 168 (143) | 43 (28) | 7 (47) |
| Rank | 163 (120) | 35 (28) | 17 (67) |

What differs, and why: times, ids and the time played (the replay does not wait between requests); the
messenger's port; the results of the other clubs and whom the reward cards fall to (dice); the amounts a
match pays and the names of items, which the user changed in two settings files of the Python server (PR 5
brings them over); what is off until phase C or comes with PR 4 and 5. More answers differ than after PR 2
because more are given: most of these are `/coach/me` again, sent along after each step.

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
| Cards, formations and stadiums are files the server is given (`PUT /clientdata/...` on the admin port), not read from the client folder | the server runs in a container without the client; the launcher (PR 6) brings them |
| The save goes in and out as `state.json` on the admin port; an existing one is replaced only on request | the user can go back to the Python server with everything played here |
| The admin port accepts only loopback names (`localhost`, `127.0.0.1`) | a web page could otherwise point its own name at 127.0.0.1 and read or replace the save |
| A new manager gets a random id; the Python server numbered them by slot | a deleted manager's id must not lead to the next one in the slot |
| Menus of what is not ported are left out of the account's `features` | the client hides a button whose feature is missing (`MainMenuContainer.featureCheck`, `FeatureManager.checkOne` in its AS3); each comes back with the PR that ports it |
| The match is kept as the JSON document the client gets, and each step of the client changes that document | its handlers run inside a call of the engine, where a missing value ends the game: what was sent is what is kept |
| Each request gets dice of its own, a port of Python's | with the same seed a whole season goes as on the Python server, which a test checks |
| A season that has ended refuses a second `/league2/end` | the Python server paid its reward again each time |
| Money for reward cards, no items, until the Shop | there is no bag to put them in yet |
| The launcher of phase B is a small console program around a library; phase D puts the MAUI Blazor app on the same library | the acceptance needs a start button, not an interface |

## Off until phase C

Answered the way the Python server answers when the feature is switched off or empty, so the client
stays calm: missions and quests, messenger contacts, leaderboards and the Rank record, clubs, market
offers, gifts. Their menus are hidden, as are Cup, Road to World, upgrades, trades and the staff's tab.
Friendlies are hidden until PR 4, Shop and items until PR 5. The save keeps what belongs to them.

A match counts for the manager's record and his players' season, but not yet for missions, for a club's
boost or for staff who work off matches: those belong to phase C. "Simulate" in League answers that the
coupon is missing until PR 5.

## Golden files

All of them are made up: nothing in them comes from the game or from a real save. The scripts that made
them run the Python server of `develop` (`9df5697`) and are kept outside the repository, in the project's
files (`phase-b/`), because this branch holds no Python.

`tests/FO3.Infrastructure.Tests/Golden/lobby.json` holds a made-up client (318 cards with random
attributes, a few formations, 61 stadiums), a made-up save with every odd corner we know (holes in the
squad, a second-team card on the team sheet, cards without an id, spent contracts, unknown keys) and the
Python server's own answers to 57 requests (`gen_lobby_golden.py`).

`league.json` beside it starts from the same save and holds 77 requests in order: the squad screen, captain
and kickers, tactics, first and second team, two rounds of League with their settings and reports, a round
slept through, the leaders, the end of the season and a new one (`gen_league_golden.py`, as is
`season.json`). Of a large resource a step keeps the part it is about, and it names every value that is
not compared: those left out for size, what belongs to phase C, and two where this server does better. A
squad preset not in use keeps no kicker who sits on the bench, and two cards of one player each have their
own rating at the end of a season.

`tests/FO3.Domain.Tests/Golden/season.json` holds six whole seasons of 2 to 10 teams, result by result,
with the table and the sponsor's goal after each round.

By hand, the same rules were also compared with the Python server's on the real client's 60,174 cards:
every rating, 191 team colors, prices for all ratings and grades, 25 clubs, 300 random changes of the
options. They are the same, but for the order of clubs of equal strength in a list.

## Found on the way

- A path with a dot in it (`/static/db/STATICVALUES/PlayerLock.duration`, asked at every start) got a
  404 with no body: ASP.NET's default fallback route takes it for a file name. Fixed with a test.
- `Math.Round(7.55, 1)` is 7.6 in .NET and 7.5 in Python, which rounds the exact value of the double.
  `PyMath.Round` does as Python, for the averages the client shows.
