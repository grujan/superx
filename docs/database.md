# Database

The API stores the shop in PostgreSQL through EF Core 10 (Npgsql). The domain classes are
mapped as they are: no attributes, no persistence base classes, only two `private init`
accessors on value objects. All mapping lives in `SuperX.Infrastructure/Persistence`.

## Tables and relationships

Each aggregate root has a table, and so does each kind of child entity. Aggregates refer to each
other by id only, but every id is a real foreign key, so the database refuses an order for a
client that doesn't exist. Nothing cascades across aggregates (`ON DELETE RESTRICT`); deleting an
aggregate deletes its own children.

```mermaid
erDiagram
    categories ||--o{ articles : "category_id"
    articles ||--|| stock_items : "article_id"
    stock_items ||--o{ stock_movements : ""
    clients ||--o{ users : "client_id (customers only)"
    clients ||--o| carts : "client_id"
    carts ||--o{ cart_items : ""
    clients ||--o{ orders : "client_id"
    orders ||--|{ order_lines : ""
    orders ||--o| invoices : "order_id"
    invoices ||--|{ invoice_lines : ""
    invoices ||--o{ payments : ""
    invoices ||--o{ credit_notes : "invoice_id"
    credit_notes ||--|{ credit_note_lines : ""
    invoice_lines ||--o{ credit_note_lines : "invoice_line_id"
```

Lines also point at their article. Names are snake_case (`EFCore.NamingConventions`), so SQL
needs no quotes: `select number, status from orders`.

## How the domain maps

| Domain | Database | How |
|---|---|---|
| `Money`, `Address` | Columns of the owning table: `price_amount`, `price_currency` | Complex types, set up once for all uses in `ConfigureConventions` |
| `VatRate`, `EmailAddress` | One column holding the value | Value converters |
| `Order.Lines`, `Invoice.Payments`, … | Child tables | One-to-many to the private `_lines` field; auto-included, so every query returns whole aggregates |
| `StockItem.Movements` | `stock_movements` | Not auto-included: the audit trail only grows. A movement the domain adds is still inserted. |
| Ids (`Guid.CreateVersion7()`) | `uuid` primary keys | Created by the domain, so `ValueGeneratedNever`: EF then inserts a new line added to a loaded order instead of updating it |
| Computed values (`Invoice.Total`, `StockItem.Available`) | Not stored | Read-only properties without a backing field are not mapped |

## Concurrency

Every aggregate table has PostgreSQL's `xmin` system column mapped as a row version. When two
requests change the same aggregate, the second save matches no row, EF throws, and the API answers
**409** with `code: "concurrency_conflict"`. Without it, two checkouts could both reserve the last
item in stock.

Document numbers (`SO-2026-00001`, `INV-…`, `CN-…`) come from the `document_sequences` table. The
counter is saved in the same transaction as the document, so a failed request uses up no number
and invoice numbers have no gaps. Two documents numbered at the same moment conflict instead of
sharing a number; the client retries.

A unique index backs every "already exists" check the services make (SKU, category name, client
email, document numbers), so two requests racing past the check get a 409 too.

## Queries

Repositories take expression trees, so filters, sorting and paging run in SQL: a page of orders
reads one page of rows. The ordering always ends with the id, so paging is stable when two rows
share the sort key. Collections are loaded with one query each (split queries), so an invoice's
lines are not repeated once per payment.

## Migrations

```bash
docker compose up -d                       # PostgreSQL on localhost:5432
dotnet tool restore                        # once: installs dotnet-ef from dotnet-tools.json

# After changing the model:
dotnet ef migrations add <Name> --project src/SuperX.Infrastructure --startup-project src/SuperX.Api --output-dir Persistence/Migrations
```

In Development the API applies pending migrations on startup (`Database:MigrateOnStartup`) and seeds
the demo data into an empty database. Outside development the migration is a deployment
step of its own, `dotnet SuperX.Api.dll migrate`, which runs before the new version of the API
starts (see [docker.md](docker.md#migrations)). A test fails if the model has changed without a migration.
To start again from the demo data: `docker compose down -v`.
