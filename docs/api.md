# REST API

The API is a set of ASP.NET Core controllers over the application services. The OpenAPI document
is at `/openapi/v1.json` and Swagger UI at `/swagger` (both in Development only).

## Endpoints

| Area | Method and route | What it does |
|---|---|---|
| Catalog | `GET /api/categories` | All categories |
| | `POST /api/categories` | Create a category (409 if the name exists) |
| | `GET /api/articles?search=&categoryId=&includeInactive=&page=&pageSize=` | Search the catalog, paged |
| | `GET /api/articles/{id}` | One article with its available stock |
| | `POST /api/articles` | Create an article (and its stock record) |
| | `PUT /api/articles/{id}/price` | Change the net price; placed orders keep theirs |
| | `POST /api/articles/{id}/activate`, `/deactivate` | Show or hide it in the shop |
| Clients | `GET /api/clients`, `GET /api/clients/{id}` | Clients |
| | `POST /api/clients/individuals` | Register an individual; pays by card |
| | `POST /api/clients/companies` | Register a company; pays by bank transfer with terms and a credit limit |
| | `POST /api/clients/{id}/block`, `/unblock` | A blocked client cannot order |
| Cart | `GET /api/clients/{clientId}/cart` | The client's cart, at current prices |
| | `POST /api/clients/{clientId}/cart/items` | Add an article |
| | `PUT /api/clients/{clientId}/cart/items/{articleId}` | Change the quantity (0 removes it) |
| | `DELETE /api/clients/{clientId}/cart/items/{articleId}` | Remove an article |
| | `POST /api/clients/{clientId}/cart/checkout` | Place the order and reserve the stock |
| Orders | `GET /api/orders?status=&clientId=&page=&pageSize=` | Orders, newest first, paged |
| | `GET /api/orders/{id}` | One order |
| | `POST /api/orders/{id}/confirm` | Issue the invoice; charge card clients |
| | `POST /api/orders/{id}/ship` | Take the reserved stock out of the warehouse |
| | `POST /api/orders/{id}/cancel` | Release the stock; a confirmed order also gets a credit note (200 with it, else 204) |
| Billing | `GET /api/invoices?clientId=&status=&overdueOnly=&page=&pageSize=` | Invoices, paged |
| | `GET /api/invoices/{id}` | One invoice with lines and payments |
| | `POST /api/invoices/{id}/payments` | Register a bank transfer |
| | `POST /api/invoices/{id}/credit-notes` | Credit some lines; refunds card payments, can return goods to stock |
| | `POST /api/invoices/overdue-reminders` | Email every client with an overdue invoice |
| | `GET /api/credit-notes?invoiceId=&clientId=` | Credit notes |
| Stock | `GET /api/stock?lowOnly=` | Stock per article |
| | `GET /api/stock/report` | The same, streamed as it is read (`IAsyncEnumerable`) |
| | `POST /api/stock/{articleId}/restock` | Book received goods |

Until login arrives in PR 4, the shop names the client in the URL. After that the cart routes move
to `/api/me/cart` and use the signed-in user.

## Errors

Every error is an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem details response
(`application/problem+json`). Domain errors carry a stable `code` the client can switch on:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.21",
  "title": "Business rule violated",
  "status": 422,
  "detail": "Not enough stock for WEBCAM-4K: requested 5, available 2.",
  "code": "stock.insufficient",
  "traceId": "00-…"
}
```

| Status | When | Example `code` |
|---|---|---|
| 400 | The request is malformed; `errors` lists the failing fields | |
| 404 | The resource does not exist | `not_found` |
| 409 | It conflicts with the current state, e.g. confirming twice or a duplicate name | `order.invalid_status`, `conflict` |
| 409 | Someone else changed the same data first; reload and try again | `concurrency_conflict` |
| 422 | A business rule says no | `stock.insufficient`, `client.credit_limit_exceeded` |
| 500 | Anything unexpected; the details are logged, never returned | `internal_error` |

Validation attributes on the request records give fast field-level 400s, but the domain enforces
every rule itself, so nothing depends on the attributes alone.
