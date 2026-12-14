# SuperX

A small shop and back office built with .NET 10: catalog, stock, cart, orders, clients,
invoices, payments and credit notes. It's a learning project for the
*Fullstack Engineer: .NET Developer* learning path, delivered one key result per pull request.

See [docs/domain.md](docs/domain.md) for the business rules, the domain model and diagrams.

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project src/SuperX.Demo   # console walkthrough of the business flows
dotnet test                            # unit tests
```

## Roadmap

| PR | Key result | Content |
|---|---|---|
| 1 | C# concepts, small app | Domain model, async application services, in-memory store, console demo, unit tests |
| 2 | REST API with ASP.NET Core | Endpoints, DTO validation, OpenAPI; Angular shop (catalog, cart, checkout) and back office |
| 3 | EF Core, real-world domain | PostgreSQL, relationships, migrations, owned and complex types, concurrency |
| 4 | Security, errors, logging | JWT, roles and permissions, ProblemDetails, Serilog, rate limiting; Angular login |
| 5 | Invoices and email | Invoice and credit note PDFs, emails through a background queue, Mailpit |
| 6 | Clean code and coverage | Unit and integration tests (Testcontainers), coverage report |
| 7 | Docker, production ready | Multi-stage images, docker compose (API, DB, web, Mailpit), health checks, CI |
