# Changelog

The `dotnet-version` branch, newest first. Format: [Keep a Changelog](https://keepachangelog.com/).

## Unreleased (phase A: base and spikes)

### Added

- `compose.yaml`: the server in a Linux container (not root) with PostgreSQL 18; `.env.example`.
- PostgreSQL through EF Core/Npgsql, first migration (`accounts`), applied when the server starts.
- Deploy mode `Fo3:Mode`: `Solo` (makes its one account at the first start) or `Private`.
- The server makes its own `APSEODESK172` certificate.
- Admin port 8088 (loopback): `/health` and `/fallbacks`.
- CI: build with warnings as errors, all tests, and a start of the containers.
- Spike S4 answered in `docs/phase-a-spikes.md`: attributes the server sends for a card count in a
  match. S1 and S2 read from the client's code; the docs now name its HTTP client (libcurl, not WinINet).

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
