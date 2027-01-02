# Changelog

The `dotnet-version` branch, newest first. Format: [Keep a Changelog](https://keepachangelog.com/).

## Unreleased (phase B: a League match)

### Added

- Sign-in: a session in the cookie `connect.sid`, kept in PostgreSQL as its hash (`sessions`).
- The answers that never change, as files in `responses/`, and the game's pictures.
- The save in PostgreSQL (`saves`, `managers`, `cards`), one change at a time per account. Admin port:
  `PUT /save` brings in the Python server's `state.json` with nothing lost, `GET /save` takes it out.
- The client's cards, formations and stadiums, sent to `PUT /clientdata/<file>` on the admin port.
- Managers: list, create (with the picked players), delete and restore, choose.
- The lobby: `/coach/me` with squad, team colors and ratings, the account and its options, stadiums,
  team colors, club lists.
- Team: squad with its presets, captain and kickers, six tactics, first and second team.
- Single > League: a season with its sponsor, the calendar's results and table, matches from the squad
  screen to the reward, days without one, leaders and records, the end of the season with promotion.
- Training Ground (the tutorial's match), which changes nothing in the save.
- What a match gives: EP, EXP for the manager and his players, level-up rewards; the time played.
- `FO3_ADDRESS`: the address the game is told to use for the messenger.

### Changed

- The menus of what is not ported yet (Cup, Rank, friendlies, Market, clubs, upgrades, trades, staff, Shop,
  items, missions) are hidden in the game: `features` in `responses/account_base.json`.
- The admin port answers only to `localhost` and `127.0.0.1` as its name.

### Fixed

- The messenger wrote the game's session id into the server's log.
- An unhandled path with a dot in it got a 404 instead of `{}`.
- An error in an endpoint is answered with JSON and status 200, as the game needs.

## Phase A: base and spikes (2026-12-26 to 2027-01-01)

### Added

- `compose.yaml`: the server in a Linux container (not root) with PostgreSQL 18; `.env.example`.
- PostgreSQL through EF Core/Npgsql, first migration (`accounts`), applied when the server starts.
- Deploy mode `Fo3:Mode`: `Solo` (makes its one account at the first start) or `Private`.
- The server makes its own `APSEODESK172` certificate.
- Admin port 8088 (loopback): `/health` and `/fallbacks`.
- CI: build with warnings as errors, all tests, and a start of the containers.
- Spikes answered in `docs/phase-a-spikes.md`. S1: the cookie `connect.sid`, set at sign-in,
  tells users apart in the API and in the messenger. S2: the client's TLS 1.2 works with our
  container; a test replays its recorded ClientHello. S4: attributes the server sends for a card count
  in a match, seen in the game. S3 (two clients) is put off to phase F.
- The docs name the client's HTTP client correctly (libcurl, not WinINet).

### Changed

- The solution is at the repository root; `FO3.Host` is `FO3.Server`.
- A request no endpoint handles is answered by the .NET server itself (`{}`, or
  `{"result": true}` to a POST), as the Python server does.

### Removed

- Everything Python: the server, its tools, `play.bat`, the old launcher, the admin page.
- The YARP forward to `http_config.py`, the golden recorder, the `state.json` store and the
  messenger's UDP push port, which only served the Python server.
- The anti-cheat analysis (`Xigncode/`, `analysis/`), `reports/`, `FO3ID-private-server.md` and the
  translated README files. All of it stays on `develop`.
