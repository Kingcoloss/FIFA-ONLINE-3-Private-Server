# Phase B: a League match on the .NET server

_Updated 2027-01-01. Status: **in progress**, PR 1 of 5 (sign-in, session, constant answers, pictures).
Not playable yet: the lobby needs PR 2, a match PR 3._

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
| 1 | sign-in with the cookie `connect.sid`, sessions, constant tables, pictures | tests; the two recordings replayed: 137 and 113 answers the same, none wrong but those below | this one |
| 2 | account and save tables, `state.json` import, card catalog, managers, lobby | replay; the game reaches the lobby | |
| 3 | squad, tactics, roles; VS COM; League up to `/end` | replay; a match in the game | |
| 4 | Shop basics | replay; the game | |
| 5 | minimal launcher | the game started by it: acceptance | |

What still differs in the replay after PR 1, and why: times; item names of the user's own shop
settings (PR 4); the messenger's port (the replay uses another one); the club emblem (phase C); 74 and
95 requests nobody handles yet.

## Decisions

| Decision | Why |
|---|---|
| Constant tables are files in `responses/`, written once by the Python server's own code, one file per path | the code that builds them has no other use here; a file can be read and changed without a build |
| The pictures are read out of `cdn/fo3id-cdn.zip` in place | no unpacked copy to keep in the container |
| A session is a random id in the cookie; the database keeps only its SHA-256; a new sign-in ends the one before | a copy of the database lets nobody in; one client per account |
| `Private` refuses every sign-in until phase F gives it accounts | no open door in the meantime |
| The save keeps the keys of `state.json` in JSON columns next to real columns for what is queried (accounts, managers, cards); unknown keys are kept | a lossless import, and phase C finds its data there |
| The card catalog stays the file `fifadb.sqlite`, loaded into memory at the start, not tables in PostgreSQL as roadmap section 5 says | 60,174 read-only rows that come from the client; every rule scans them, and the Python server's slowest answers were SQL over them |
| The launcher of phase B is a small console program around a library; phase D puts the MAUI Blazor app on the same library | the acceptance needs a start button, not an interface |

## Off until phase C

Answered the way the Python server answers when the feature is switched off or empty, so the client
stays calm: missions and quests, messenger contacts, leaderboards, clubs, market offers, gifts.

## Found on the way

- A path with a dot in it (`/static/db/STATICVALUES/PlayerLock.duration`, asked at every start) got a
  404 with no body: ASP.NET's default fallback route takes it for a file name. Fixed with a test.
