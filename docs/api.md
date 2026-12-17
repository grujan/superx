# REST API

The API is a set of ASP.NET Core controllers over the application services. The OpenAPI document
is at `/openapi/v1.json` and Swagger UI at `/swagger` (both in Development only). To try protected
endpoints in Swagger UI, sign in with `POST /api/auth/login` and paste the `accessToken` into
**Authorize**.

## Endpoints

Every endpoint needs a signed-in user unless it says *anyone*. **Needs** names the permission (see
[security.md](security.md#permissions)); *customer* means a signed-in customer, whose client comes
from the token.

| Area | Method and route | Needs | What it does |
|---|---|---|---|
| Auth | `POST /api/auth/login` | anyone | Email and password for an access token (rate limited) |
| | `POST /api/auth/register` | anyone | Sign up as a private customer and sign in (rate limited) |
| Me | `GET /api/me` | signed in | The account, its permissions and, for a customer, its client |
| | `GET /api/me/orders?status=&page=&pageSize=` | customer | My orders, newest first, paged |
| | `GET /api/me/invoices?status=&page=&pageSize=` | customer | My invoices, paged |
| | `GET /api/me/invoices/{id}/pdf` | customer | One of my invoices as a PDF |
| | `GET /api/me/credit-notes` | customer | My credit notes |
| | `GET /api/me/credit-notes/{id}/pdf` | customer | One of my credit notes as a PDF |
| Cart | `GET /api/me/cart` | customer | My cart, at current prices |
| | `POST /api/me/cart/items` | customer | Add an article |
| | `PUT /api/me/cart/items/{articleId}` | customer | Change the quantity (0 removes it) |
| | `DELETE /api/me/cart/items/{articleId}` | customer | Remove an article |
| | `POST /api/me/cart/checkout` | customer | Place the order and reserve the stock |
| Catalog | `GET /api/categories` | anyone | All categories |
| | `POST /api/categories` | `catalog.manage` | Create a category (409 if the name exists) |
| | `GET /api/articles?search=&categoryId=&includeInactive=&page=&pageSize=` | anyone | Search the catalog, paged; `includeInactive` only for `catalog.manage` or `stock.manage` |
| | `GET /api/articles/{id}` | anyone | One article with its available stock |
| | `POST /api/articles` | `catalog.manage` | Create an article (and its stock record) |
| | `PUT /api/articles/{id}/price` | `catalog.manage` | Change the net price; placed orders keep theirs |
| | `POST /api/articles/{id}/activate`, `/deactivate` | `catalog.manage` | Show or hide it in the shop |
| Clients | `GET /api/clients`, `GET /api/clients/{id}` | `clients.manage` | Clients |
| | `POST /api/clients/individuals` | `clients.manage` | Register an individual; pays by card |
| | `POST /api/clients/companies` | `clients.manage` | Register a company; pays by bank transfer with terms and a credit limit |
| | `POST /api/clients/{id}/block`, `/unblock` | `clients.manage` | A blocked client cannot order |
| Orders | `GET /api/orders?status=&clientId=&page=&pageSize=` | `orders.view` | Orders, newest first, paged |
| | `GET /api/orders/{id}` | `orders.view` | One order |
| | `POST /api/orders/{id}/confirm` | `orders.process` | Issue the invoice; charge card clients |
| | `POST /api/orders/{id}/ship` | `orders.ship` | Take the reserved stock out of the warehouse |
| | `POST /api/orders/{id}/cancel` | `orders.process` | Release the stock; a confirmed order also gets a credit note (200 with it, else 204) |
| Billing | `GET /api/invoices?clientId=&status=&overdueOnly=&page=&pageSize=` | `billing.manage` | Invoices, paged |
| | `GET /api/invoices/{id}` | `billing.manage` | One invoice with lines and payments |
| | `GET /api/invoices/{id}/pdf` | `billing.manage` | The invoice as a PDF (see [pdf-and-email.md](pdf-and-email.md)) |
| | `POST /api/invoices/{id}/payments` | `billing.manage` | Register a bank transfer |
| | `POST /api/invoices/{id}/credit-notes` | `billing.manage` | Credit some lines; refunds card payments, can return goods to stock |
| | `POST /api/invoices/overdue-reminders` | `billing.manage` | Email every client with an overdue invoice |
| | `GET /api/credit-notes?invoiceId=&clientId=` | `billing.manage` | Credit notes |
| | `GET /api/credit-notes/{id}/pdf` | `billing.manage` | The credit note as a PDF |
| Stock | `GET /api/stock?lowOnly=` | `stock.manage` | Stock per article |
| | `GET /api/stock/report` | `stock.manage` | The same, streamed as it is read (`IAsyncEnumerable`) |
| | `POST /api/stock/{articleId}/restock` | `stock.manage` | Book received goods |
| Users | `GET /api/users` | `users.manage` | All accounts |
| | `POST /api/users` | `users.manage` | Create a staff account, or a login for a client |
| | `POST /api/users/{id}/activate`, `/deactivate` | `users.manage` | Allow or stop signing in; takes effect at once (422 for your own account) |

## Errors

Every error is an [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) problem details response
(`application/problem+json`) with a stable `code` the client can switch on:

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
| 400 | The request is malformed; `errors` lists the failing fields | `validation_failed` |
| 401 | Not signed in, the token is invalid or expired, or the account was deactivated | `unauthorized` |
| 401 | Sign-in with a wrong email or password, or a disabled account | `auth.invalid_credentials` |
| 403 | Signed in, but without the permission this needs | `forbidden` |
| 404 | The resource does not exist | `not_found` |
| 409 | It conflicts with the current state, e.g. confirming twice or a duplicate name | `order.invalid_status`, `conflict` |
| 409 | Someone else changed the same data first; reload and try again | `concurrency_conflict` |
| 422 | A business rule says no | `stock.insufficient`, `client.credit_limit_exceeded` |
| 429 | Too many requests; `Retry-After` says how many seconds to wait | `rate_limited` |
| 500 | Anything unexpected; the details are logged, never returned | `internal_error` |

Validation attributes on the request records give fast field-level 400s, but the domain enforces
every rule itself, so nothing depends on the attributes alone.
