# SuperX

[![CI](https://github.com/grujan/superx/actions/workflows/ci.yml/badge.svg)](https://github.com/grujan/superx/actions/workflows/ci.yml)

A small shop and back office built with .NET 10 and Angular: catalog, stock, cart, orders,
clients, invoices, payments and credit notes. It's a learning project for the
*Fullstack Engineer: .NET Developer* learning path, delivered one key result per pull request.

- [docs/SuperX-overview.pdf](docs/SuperX-overview.pdf): the whole project in one illustrated document: architecture, app flow with screenshots, how to run it.
- [docs/domain.md](docs/domain.md): business rules, domain model and diagrams.
- [docs/api.md](docs/api.md): the REST API, its error format and status codes.
- [docs/database.md](docs/database.md): the PostgreSQL schema, how the domain maps to it, concurrency, migrations.
- [docs/security.md](docs/security.md): sign-in, roles and permissions, rate limits, logging.
- [docs/pdf-and-email.md](docs/pdf-and-email.md): invoice and credit note PDFs, the emails the shop sends, Mailpit.
- [docs/testing.md](docs/testing.md): the three test levels, how to run them, code coverage.
- [docs/docker.md](docs/docker.md): the Docker images, running the whole stack in containers, health checks, CI.
- [docs/conventions.md](docs/conventions.md): coding conventions for the backend and the frontend.

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22+](https://nodejs.org)
and Docker.

```bash
# PostgreSQL on localhost:5432, and Mailpit (catches every email) on http://localhost:8025
docker compose up -d

# API on http://localhost:5080 (Swagger UI at /swagger); creates the tables and demo data on first run
dotnet run --project src/SuperX.Api --launch-profile http

# Web app on http://localhost:4200 (proxies /api to the API), in a second terminal
cd web
npm install
npm start
```

The data survives restarts. `docker compose down -v` deletes it, and the next start seeds the
demo data again.

### Or everything in Docker

The API and the web app as production images, next to the database and Mailpit (see
[docs/docker.md](docs/docker.md)):

```bash
echo "JWT_SIGNING_KEY=$(openssl rand -base64 48)" > .env   # once: the token signing secret
docker compose -f compose.app.yaml up -d --build --wait    # the shop on http://localhost:8080
```

Other commands:

```bash
dotnet test                            # domain, application and API tests (the API tests need Docker)
bash scripts/coverage.sh               # the same, with a coverage report; fails below 90% line coverage
dotnet run --project src/SuperX.Demo   # console walkthrough of the business flows (PR 1)
cd web && npm run check                # Prettier check and production build of the web app
```

### Demo accounts

The first start seeds these accounts. Every one has the password `Demo123!`.

| Account | Role | Can do |
|---|---|---|
| `ana@example.com`, `marko@example.com` | Customer (pays by card) | Shop, cart, own orders and invoices |
| `billing@acme.example`, `ap@globex.example` | Customer (company, pays invoices) | The same, with payment terms and a credit limit |
| `sales@superx.example` | Sales | Clients, confirm or cancel orders, invoices, payments, credit notes |
| `warehouse@superx.example` | Warehouse | See and ship orders, stock and restocking |
| `admin@superx.example` | Admin | Everything, plus the catalog and user accounts |

You can also create your own customer account on the sign-in page.

## A tour

Every demo account has the password `Demo123!` (see [Demo accounts](#demo-accounts)).

1. **Shop › Catalog**: browse without signing in. To buy, sign in as `ana@example.com` (pays by
   card) or `billing@acme.example` (a company, pays invoices), or create your own account.
2. **Cart**: place the order. Stock is reserved now.
3. Sign in as `sales@superx.example`. **Back office › Orders**: confirm it. Card clients are
   charged at once; companies get an invoice with payment terms, within their credit limit.
4. **Back office › Invoices**: register a bank transfer, or credit some lines (with or without
   putting the goods back in stock). Card payments are refunded automatically. Every invoice and
   credit note has a **PDF** button, and Mailpit (http://localhost:8025) has the emails the
   clients got, with the PDFs attached.
5. Sign in as `warehouse@superx.example`: ship the order, and restock what runs low (MON-34-UW and
   WEBCAM-4K start low). The warehouse sees orders but cannot confirm them or see invoices.
6. Sign in as `admin@superx.example`: everything, plus **Users** to create staff accounts and
   logins for companies, or lock someone out.

## Roadmap

| PR | Key result | Content |
|---|---|---|
| 1 | C# concepts, small app | Domain model, async application services, in-memory store, console demo, unit tests |
| 2 | REST API with ASP.NET Core | Controllers, DTO validation, ProblemDetails errors, paging, OpenAPI + Swagger UI, integration tests; Angular shop and back office |
| 3 | EF Core, real-world domain | PostgreSQL, relationships, migrations, complex types and value converters, optimistic concurrency, paging in SQL |
| 4 | Security, errors, logging | JWT, roles and permissions, Serilog, rate limiting; Angular login |
| 5 | Invoices and email | Invoice and credit note PDFs (QuestPDF), emails with attachments (MailKit), Mailpit |
| 6 | Clean code and coverage | Application tests on the in-memory store, more API tests, stricter analyzers, coverage report and minimum (96.6% lines) |
| 7 | Docker, production ready | Multi-stage non-root images, docker compose for the whole stack with a migration step, health checks, secrets from the environment, GitHub Actions CI with a smoke test |
