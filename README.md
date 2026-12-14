# SuperX

A small shop and back office built with .NET 10 and Angular: catalog, stock, cart, orders,
clients, invoices, payments and credit notes. It's a learning project for the
*Fullstack Engineer: .NET Developer* learning path, delivered one key result per pull request.

- [docs/domain.md](docs/domain.md): business rules, domain model and diagrams.
- [docs/api.md](docs/api.md): the REST API, its error format and status codes.
- [docs/conventions.md](docs/conventions.md): coding conventions for the backend and the frontend.

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Node.js 22+](https://nodejs.org).

```bash
# API with demo data on http://localhost:5080 (Swagger UI at /swagger)
dotnet run --project src/SuperX.Api --launch-profile http

# Web app on http://localhost:4200 (proxies /api to the API), in a second terminal
cd web
npm install
npm start
```

The data lives in memory until PR 3, so every API restart starts again from the demo data.

Other commands:

```bash
dotnet test                            # domain unit tests and API integration tests
dotnet run --project src/SuperX.Demo   # console walkthrough of the business flows (PR 1)
cd web && npm run check                # Prettier check and production build of the web app
```

## A tour

1. **Shop › Catalog**: pick who you are shopping as (top right), add articles to the cart.
2. **Shop › Cart**: place the order. Stock is reserved now.
3. **Back office › Orders**: confirm it. Card clients (Ana, Marko) are charged at once; companies
   (Acme, Globex) get an invoice with payment terms, within their credit limit.
4. **Back office › Invoices**: register a bank transfer, or credit some lines (with or without
   putting the goods back in stock). Card payments are refunded automatically.
5. **Back office › Stock**: restock what runs low (MON-34-UW and WEBCAM-4K start low).

## Roadmap

| PR | Key result | Content |
|---|---|---|
| 1 | C# concepts, small app | Domain model, async application services, in-memory store, console demo, unit tests |
| 2 | REST API with ASP.NET Core | Controllers, DTO validation, ProblemDetails errors, paging, OpenAPI + Swagger UI, integration tests; Angular shop and back office |
| 3 | EF Core, real-world domain | PostgreSQL, relationships, migrations, owned and complex types, concurrency |
| 4 | Security, errors, logging | JWT, roles and permissions, Serilog, rate limiting; Angular login |
| 5 | Invoices and email | Invoice and credit note PDFs, emails through a background queue, Mailpit |
| 6 | Clean code and coverage | Unit and integration tests (Testcontainers), coverage report |
| 7 | Docker, production ready | Multi-stage images, docker compose (API, DB, web, Mailpit), health checks, CI |
