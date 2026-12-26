# Phase A spikes: questions, method, answers

_Updated 2026-12-26. Status: **S5 answered; S2 half answered; S1, S3 (M0) and S4 not run yet**
(they need the game on CNNB886). Roadmap: [dotnet-roadmap.md](dotnet-roadmap.md) section 8._

Each spike ends in a written yes or no with its evidence. Recordings of real sessions stay on the
user's PC (`captures/`, not in git): this repository is public.

| Spike | Question | Pass when | Answer |
|---|---|---|---|
| S1 identity | After `/publisher/garena/sign`, do the client's REST requests carry something that tells one user from another (header, cookie, token)? | the headers of a whole session are recorded and compared | not run |
| S2 TLS | Which TLS versions and ciphers does the client's ClientHello offer, and does a Linux container accept them? | the ClientHello of a real session is recorded | server side known (below); client side not run |
| S3 = M0 two clients | Do two clients with two named users play one match in step through our relay? | both show the kick-off and the same score after 2 minutes | not run |
| S4 extra growth | What do `/extra/growth` and `/static/db/PLAYER_EXTRA_GROWTH` do, and can they carry Story Mode training? | the shape and the effect are read from the client | not run |
| S5 Docker | Does CNNB886 run Linux containers? | `docker info` | **yes** (2026-12-26, roadmap section 5) |

## S2: what the container accepts

Measured 2026-12-26 on the image this branch builds (`aspnet:10.0-noble-chiseled`), with
`openssl s_client`: TLS 1.2 (`ECDHE-RSA-AES256-GCM-SHA384`) and TLS 1.3 connect; TLS 1.0 and 1.1
are refused with a `protocol version` alert. So the container works as it is when the client
offers TLS 1.2 or newer.
