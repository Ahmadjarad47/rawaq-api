# Rawaq API

.NET 10 backend for the Rawaq factory system (Clean Architecture, CQRS, EF Core/PostgreSQL, Redis, SSE change feed).
Module specs: [`docs/modules`](docs/modules/README.md). Delivery process: [`docs/MODULE-PIPELINE.md`](docs/MODULE-PIPELINE.md).

## Run it

All commands run from this folder. The web app lives in the sibling repo `../rawaq-web`.

| Goal | Command | Where |
|---|---|---|
| API + dependencies only | `docker compose up -d --build` | API on http://localhost:5055 (`/health`, `/docs`), Seq on http://localhost:8081 |
| Dependencies only, run the API from the IDE / `dotnet run` | `docker compose up -d postgres redis seq` | API on http://localhost:5055 |
| **Full stack (API + web)** | `docker compose -f docker-compose.yml -f docker-compose.full.yml up -d --build` | Web on **http://localhost:8080** (admin at `/admin`) |

The full stack adds one container, `web` (built from `../rawaq-web`, production build in http mode): nginx serves the SPA and
proxies `/api/` to the API container, which is reachable inside the compose network as `api:8080`. Because the browser talks to a
single origin there is no CORS, the HttpOnly refresh cookie works, and the server-sent event streams
(`/api/v1/events/stream`, `/api/v1/analytics/stream`) pass through unbuffered (`proxy_buffering off`, 1 h read timeout).
In this mode the API port is not published on the host and the API trusts `X-Forwarded-*` from the web container
(`ForwardedHeaders__Enabled=true`), so rate limiting sees the real client address.

Tip: `export COMPOSE_FILE=docker-compose.yml:docker-compose.full.yml` (PowerShell: `$env:COMPOSE_FILE='docker-compose.yml;docker-compose.full.yml'`)
makes a plain `docker compose up -d --build` start the full stack.

Notes
- The refresh cookie is `Secure`; browsers accept it on `http://localhost`, but any other host must be served over HTTPS (terminate TLS in front of the web container).
- Development seeds demo users (`Seed:Demo` in `src/Rawaq.Api/appsettings.Development.json`); production sets `Seed__Owner__Email/Password`, `Jwt__SigningKey` and the connection strings through environment variables.
- Validate the compose files: `docker compose -f docker-compose.yml -f docker-compose.full.yml config`.
