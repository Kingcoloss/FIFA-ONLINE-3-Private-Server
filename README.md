# FO3 private server in .NET 10

A private server for the FIFA Online 3 client (3Sea build 655130), written in .NET 10 with
PostgreSQL. **Not ready to play yet:** this branch, `dotnet-version`, is in phase B of the
[roadmap](docs/dotnet-roadmap.md): the lobby and a League match answer but have not been tried in the
game, and there is no launcher ([docs/phase-b.md](docs/phase-b.md)).
The version to play is the Python server on the `develop` branch.

Where the project stands: [docs/current-state.md](docs/current-state.md). What changed:
[CHANGELOG.md](CHANGELOG.md).

> Not affiliated with EA, Spearhead or Garena. No game client and no client database are
> included; you need your own. The client's anti-cheat is not touched. Built for game
> preservation and research.

## Run

With Docker (Docker Desktop on Windows):

    copy .env.example .env      (then set FO3_DB_PASSWORD in it)
    docker compose up --build

| Port | What |
|---|---|
| 443/tcp | the game, `https://APSEODESK172` (built into `fifazf.exe`, cannot move) |
| 28002/tcp | the messenger |
| 8088/tcp | admin, on this PC only: `http://127.0.0.1:8088/health` (deploy mode, database, client data) and `/fallbacks` (requests nobody handles yet, counted) |

Port 443 is also the Python server's, so only one of the two can run at a time (or give this one
another loopback address with `FO3_BIND`, see `.env.example`).

`FO3_MODE` in `.env` picks how the server is deployed. Same code and same database schema:

- `Solo` (default): one player. The server makes the one account at its first start; no sign-in.
- `Private`: accounts for several players. Sign-in comes in phase F of the roadmap; until then the
  server lets nobody in.

The server makes its own certificate at the first start. The database password, the certificate
and the data stay in `.env` and in Docker volumes, never in git.

### Client data

The server needs the cards of your own client; the game gets no further than its sign-in without them.
Until the launcher brings them, send the files that `prepare.py` of the Python server made in its
`gamedata` folder:

    curl.exe -T gamedata\fifadb.sqlite http://127.0.0.1:8088/clientdata/fifadb.sqlite
    curl.exe -T gamedata\formations.json http://127.0.0.1:8088/clientdata/formations.json
    curl.exe -T gamedata\stadiums.json http://127.0.0.1:8088/clientdata/stadiums.json

`stadiumnames.json`, the stadiums' names in the client's language, is the fourth file and may be missing.

### The save

    curl.exe -o backup.json http://127.0.0.1:8088/save
    curl.exe -T state.json http://127.0.0.1:8088/save

The first line takes the save out, the second brings in one of the Python server (or a backup: it is the
same format). A save that is there already is only replaced by `/save?replace=true`.

## Develop

Needs the .NET 10 SDK, and Docker for the database tests.

    dotnet build FO3.slnx
    dotnet test FO3.slnx

| Project | What | May use |
|---|---|---|
| `src/FO3.Domain` | game rules, no I/O. `PyRandom` is CPython's `random.Random`, bit for bit | nothing |
| `src/FO3.Application` | use cases and the ports they need | Domain |
| `src/FO3.Infrastructure` | EF Core + PostgreSQL, migrations, the client's data files, the certificate, `PyJson` (`json.dumps` text) | Application |
| `src/FO3.Server` | composition root: Kestrel, the messenger, the client's JSON shapes, the admin port | all |
| `tests/*` | xUnit; `ArchitectureTests` checks the table's last column | |

`responses/` holds the answers that never change, one file per path (`static_db_STAFF.json` answers
`/static/db/STAFF`). `assets/`, `externalAssets/` and `cdn/` hold the game's pictures. Golden files (`tests/*/Golden`) are made by the Python server's own code on
`develop` (`dotnetVersion/tools/golden/`; for phase B's see [docs/phase-b.md](docs/phase-b.md), Golden files).

A change to the database model needs a migration:

    dotnet tool restore
    set ConnectionStrings__Fo3=Host=unused
    dotnet ef migrations add <Name> --project src/FO3.Infrastructure --startup-project src/FO3.Server -o Persistence/Migrations

The server applies pending migrations when it starts.
