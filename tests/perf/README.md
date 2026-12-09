# Performance and load tests (k6)

All scripts run against a **development** stack. Never point them, or the big-data seed, at production.

| File | What it does |
|---|---|
| `users.js` | Realistic multi-user load: anonymous visitors (landing, products, analytics beacons), staff signed in with their own seeded accounts and roles (each opens their role's screens, sometimes writes), and a paging scenario over big lists (deep pages, search, filters, sorts). Thresholds fail the run on any 5xx, >1% failed requests or slow p95s. |
| `load.js`, `latency.js`, `writes-only.js` | Older focused tests: hot read paths, steady-rate latency, write path only. |
| `seed-big-data.sql` | Adds ~2M tagged rows: 50k customers, 150k orders (~450k lines), 60k quotes, 600k stock moves, 250k activity lines, 400k audit rows, 30k inspections, 20k jobs. |
| `clear-big-data.sql` | Removes every row the seed added. |
| `breakdown.mjs` | Per-endpoint p50/p95/p99/max table from a k6 CSV output. |

## Run

```bash
# 1. dependencies + API (Development seed). Every k6 user comes from one IP, so raise the per-IP limits for the API process:
docker compose up -d postgres redis
RateLimiting__Login__PermitLimit=1000 RateLimiting__PublicRead__PermitLimit=1000000 \
RateLimiting__PublicWrite__Tokens=100000 RateLimiting__PublicWrite__PerMinute=100000 \
RateLimiting__AnalyticsIngest__PermitLimit=1000000 Analytics__DevTraffic=false \
dotnet run -c Release --project src/Rawaq.Api
#    (full stack behind nginx instead: add -f docker-compose.full.yml -f docker-compose.loadtest.yml)

# 2. big data (optional)
docker exec -i rawaq-postgres psql -U rawaq -d rawaq -v ON_ERROR_STOP=1 < tests/perf/seed-big-data.sql

# 3. load
k6 run --out csv=k6.csv -e BASE=http://localhost:5055 -e PASSWORD='<Seed:DemoPassword>' tests/perf/users.js
node tests/perf/breakdown.mjs k6.csv
#    sizes: -e PEAK_VISITORS=200 -e PEAK_STAFF=40 -e PAGING_VUS=10 -e HOLD=90s
```

Windows note: if a native Redis (an old version without Streams) already listens on 6379, the API connects to it and the live
event and analytics streams fail with `unknown command 'XREVRANGE'`. Run Redis 7 on another port and set
`ConnectionStrings__Cache=127.0.0.1:<port>`.

CI runs a short version (`load-smoke` job in `.github/workflows/ci.yml`) on the big data set.
