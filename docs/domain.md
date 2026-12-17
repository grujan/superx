# SuperX domain model

SuperX is a small shop: clients buy articles online, staff confirm and ship orders, the
warehouse keeps stock, and billing issues invoices and credit notes.

## Who uses it

| Role | Does what |
|---|---|
| **Customer** | Browses the catalog, fills a cart, places orders, sees their own orders and invoices |
| **Sales** | Manages clients, confirms or cancels orders, records payments, issues credit notes |
| **Warehouse** | Restocks articles, ships confirmed orders |
| **Admin** | Everything, plus the catalog and user accounts |

Each role grants permissions such as `orders.process`, `orders.ship` or `billing.manage`; the API
checks permissions, never roles (see [security.md](security.md)). A customer's login belongs to
one client, and they can only ever see that client's data.

## Aggregates and relationships

Each box is an aggregate: a cluster of objects that changes together and is only modified
through its root. Aggregates refer to each other **by id**, never by object reference.

```mermaid
erDiagram
    CATEGORY ||--o{ ARTICLE : contains
    ARTICLE ||--|| STOCK_ITEM : "stocked as"
    STOCK_ITEM ||--o{ STOCK_MOVEMENT : "audit trail"
    CLIENT ||--o{ USER : "signs in as"
    CLIENT ||--o| CART : has
    CART ||--o{ CART_ITEM : holds
    CLIENT ||--o{ ORDER : places
    ORDER ||--|{ ORDER_LINE : has
    ORDER ||--o| INVOICE : "invoiced by"
    INVOICE ||--|{ INVOICE_LINE : has
    INVOICE ||--o{ PAYMENT : "paid by"
    INVOICE ||--o{ CREDIT_NOTE : "credited by"
    CREDIT_NOTE ||--|{ CREDIT_NOTE_LINE : has
    ARTICLE ||--o{ ORDER_LINE : "snapshot of"
```

Order, invoice and credit note lines all inherit from `DocumentLine`. They copy the article's
SKU, name, price and VAT rate when the document is created, so changing a price later never
alters an order or invoice that already exists.

## Order lifecycle

```mermaid
stateDiagram-v2
    [*] --> Pending: client checks out (stock reserved)
    Pending --> Confirmed: staff confirms (invoice issued, card charged)
    Confirmed --> Shipped: warehouse ships (stock leaves the shelf)
    Pending --> Cancelled: reservation released
    Confirmed --> Cancelled: reservation released, invoice fully credited, card refunded
    Shipped --> [*]
    Cancelled --> [*]
```

After shipping, the order can't be cancelled. Returns are handled with a credit note on the
invoice instead.

## Business rules

**Stock**
- `Available = OnHand − Reserved`. Checkout reserves stock, shipping removes it, cancelling releases it.
- Checkout validates every cart line before reserving anything (all or nothing).
- When available stock drops to the article's reorder level, the warehouse is emailed once.
- Every stock change is recorded as a movement with its cause (order or credit note number).

**Clients and payment**
- Individuals pay by **card**: confirming the order issues the invoice and charges the card.
  If the card is declined, the invoice simply stays open.
- Companies pay by **bank transfer** within their payment terms (1–90 days).
- A company's open invoices plus the new order may not exceed its **credit limit**; otherwise
  the order can't be confirmed until it pays.
- Blocked clients can't place orders.

**Invoices and credit notes**
- Only confirmed orders can be invoiced. Numbers are sequential per year: `INV-2026-00001`.
- `Balance = Total − Credited − Paid`. Positive means the client owes; negative means a refund is due.
- Overpayments are rejected. Status is `Issued`, `PartiallyPaid`, `Paid`, or `Credited` (every line credited).
- A credit note credits whole pieces of invoice lines and can never credit more than was invoiced.
  Returned goods can go back into stock. Card payments are refunded automatically.
- Overdue invoices (unpaid after their due date) trigger reminder emails.

**Money**
- `Money` is always rounded to 2 decimals (away from zero) and never mixes currencies.
- VAT is calculated per line and then summed (standard 20%, reduced 10%).

## Domain events

| Event | Reaction |
|---|---|
| `OrderPlaced` | Client: "we received your order" |
| `InvoiceIssued` | Client: the invoice, as a PDF attachment |
| `InvoicePaid` | Client: payment confirmation |
| `OrderShipped` / `OrderCancelled` | Client notification |
| `CreditNoteIssued` | Client: the credit note, as a PDF attachment |
| `StockLow` | Warehouse: restock request |

Events are published after the change is saved. A failing notification is logged and never
undoes the business change. See [pdf-and-email.md](pdf-and-email.md).

## Code layout

```
src/
  SuperX.Domain/          entities, value objects, rules (no dependencies)
  SuperX.Application/     use cases (async services), DTOs, interfaces for persistence & gateways
  SuperX.Infrastructure/  EF Core + PostgreSQL, the in-memory store, PDFs (QuestPDF), email (MailKit), fake payments
  SuperX.Api/             ASP.NET Core controllers, JWT sign-in, permission policies, Serilog
  SuperX.Demo/            KR1 console app running the main business flows (in memory)
tests/
  SuperX.Domain.Tests/    unit tests for the business rules
  SuperX.Api.Tests/       the API and the database, on PostgreSQL in Docker (Testcontainers)
```

Dependencies point inward: Infrastructure → Application → Domain.
