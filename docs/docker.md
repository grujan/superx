# Docker and CI

The shop runs as two images, built from this repository, next to PostgreSQL and Mailpit.

```mermaid
flowchart LR
    browser([Browser]) -->|":8080"| web["web<br/>nginx + Angular"]
    web -->|"/api"| api["api<br/>ASP.NET Core"]
    migrate["migrate<br/>(runs once)"] --> db[(db<br/>PostgreSQL)]
    api --> db
    api -->|SMTP| mail["mail<br/>Mailpit :8025"]
```

## Run it

```bash
# A secret for signing the access tokens. Put it in a .env file next to compose.app.yaml (git ignores
# .env) so later commands find it too:
echo "JWT_SIGNING_KEY=$(openssl rand -base64 48)" > .env

docker compose -f compose.app.yaml up -d --build --wait
bash scripts/smoke-test.sh          # optional: a customer orders, staff confirm, a PDF, an email

docker compose -f compose.app.yaml down        # stop; add -v to delete the data
```

Open the shop at http://localhost:8080 and the emails at http://localhost:8025. The demo accounts are
the same as in development (password `Demo123!`).

`compose.app.yaml` includes `compose.yaml`, the database and Mailpit used while developing, and adds
three services:

| Service | Image | What it does |
|---|---|---|
| `migrate` | `superx-api` | Runs `dotnet SuperX.Api.dll migrate`: applies the database migrations, adds the demo data, exits. |
| `api` | `superx-api` | The API on port 8080 inside the network. No port is published: only nginx can reach it. |
| `web` | `superx-web` | nginx on port 8080: the Angular app, and `/api` passed on to the API. |

Each service starts when the one before it is ready: `db` healthy → `migrate` finished → `api`
healthy → `web`.

## The images

**API** ([src/SuperX.Api/Dockerfile](../src/SuperX.Api/Dockerfile)), multi-stage:

1. The .NET SDK restores from the project files first, so that layer stays cached until a package
   changes, then publishes a Release build for the target CPU (amd64 or arm64).
2. The result is copied onto `aspnet:10.0-noble-chiseled-extra`. This is Ubuntu with only the .NET
   runtime and the libraries it needs:
   - no shell or package manager;
   - a non-root user;
   - ICU and time zones ("extra").

   QuestPDF's native library runs on it as is, and the PDFs use the fonts QuestPDF ships with.

**Web** ([web/Dockerfile](../web/Dockerfile)):

- Node builds the Angular app.
- `nginx-unprivileged` (non-root) serves it with [web/nginx.conf](../web/nginx.conf):
  - every app route falls back to `index.html`;
  - hashed scripts and styles are cached for a year;
  - gzip is on;
  - the page gets security headers.

## Configuration and secrets

Settings come from `appsettings.json`, then `appsettings.Production.json` (the images run as
Production), then environment variables, where `__` stands for `:` (`Jwt__SigningKey` is
`Jwt:SigningKey`). Secrets are only ever environment variables:

| Variable | Used for |
|---|---|
| `JWT_SIGNING_KEY` → `Jwt__SigningKey` | Signing access tokens, 32+ random characters. Required: compose refuses to start without it, and so does the API. |
| `POSTGRES_PASSWORD` | The database password (defaults to `superx`, for the local database only). |
| `Smtp__UserName`, `Smtp__Password` | For a real mail server; Mailpit needs none. |

In production these come from the platform's secret store (GitHub, Azure Key Vault, Kubernetes
secrets), never from a file in the repository.

## Health checks

| Endpoint | Means |
|---|---|
| `/health/live` | The process answers. |
| `/health/ready` | It can also reach the database. |

Both are open and not rate limited. The API image has no curl, so its `HEALTHCHECK` runs
`dotnet SuperX.Api.dll health`, which calls `/health/ready` and exits with 0 or 1
([HealthProbe.cs](../src/SuperX.Api/HealthProbe.cs)). The web image checks nginx with `wget`.
`docker compose ps` shows the result.

## Migrations

In Development the API migrates on startup. In a container that's the job of the `migrate` service:

- migrations run once per deployment, before the new version starts;
- two API instances never race to change the schema;
- a failed migration stops the deployment before anything serves traffic.

## Behind nginx

The browser talks to nginx, so to the API every request comes from nginx's address, and the rate
limits per IP address would be shared by everybody. `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` makes
the API take the client's address from nginx's `X-Forwarded-For` header. It trusts that header from
anyone, which is safe only because the API publishes no port. TLS (HTTPS) belongs at the edge, in
front of nginx: a load balancer or an ingress.

## CI

[.github/workflows/ci.yml](../.github/workflows/ci.yml) runs on every pull request and every push to
`master`:

| Job | Steps |
|---|---|
| `api` | Build (analyzers on, warnings are errors), `dotnet format --verify-no-changes`, `scripts/coverage.sh` (all tests, coverage minimum 90%). The coverage summary goes on the run's page and the HTML report is an artifact. |
| `web` | `npm ci`, Prettier check, production build. |
| `docker` | After both pass: builds the images, starts the whole stack with a throwaway signing key, waits until it's healthy and runs `scripts/smoke-test.sh`. On failure it prints the container logs. |

## Known limits

- The API keeps its ASP.NET Core data protection keys inside the container, and logs a warning about
  it at startup. Nothing in the API uses them (access tokens are JWTs signed with
  `Jwt:SigningKey`), so this is harmless here. An app with cookies would store them in a volume or a
  key vault.
- The images are built in CI but not pushed. Publishing them to a registry, and deploying from
  there, is the next step for a real service.
