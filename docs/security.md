# Security, errors and logging

## Signing in

`POST /api/auth/login` with email and password returns a signed **JWT access token**, valid for
60 minutes. The web app sends it as `Authorization: Bearer …` on every call. There are no refresh
tokens: when the token expires, the app asks the user to sign in again.

The token holds who the user is and nothing they could change to their advantage:

| Claim | Value |
|---|---|
| `sub` | User id |
| `email`, `name` | For display |
| `role` | `Customer`, `Sales`, `Warehouse` or `Admin` |
| `client_id` | Customers only: the client they shop for |

The API checks the signature (HMAC-SHA256), issuer, audience and expiry. It also checks on every
request that the account still exists and is active, so deactivating a user locks them out at
once instead of when their token expires.

Private customers sign themselves up with `POST /api/auth/register`, which creates the client and
its login together and signs them in. Staff accounts and logins for companies are created by an
admin (`POST /api/users`).

### Passwords

Passwords are hashed with PBKDF2 (ASP.NET Core Identity's `PasswordHasher`: HMAC-SHA512, 100,000
iterations, random salt), never stored or logged. A failed sign-in always gets the same answer,
`401` with code `auth.invalid_credentials`, whether the email is unknown, the password is wrong or
the account is disabled. For an unknown email the API still checks the password against a dummy
hash, so the response time does not give away which emails have accounts either.

## Permissions

Endpoints ask for a **permission**, never a role. Which role has which permission is decided in
one place, `RolePermissions`:

| Permission | Allows | Sales | Warehouse | Admin |
|---|---|:-:|:-:|:-:|
| `catalog.manage` | Create articles and categories, change prices, hide articles | | | ✓ |
| `clients.manage` | Register, block and unblock clients | ✓ | | ✓ |
| `orders.view` | See all orders | ✓ | ✓ | ✓ |
| `orders.process` | Confirm (invoice) and cancel orders | ✓ | | ✓ |
| `orders.ship` | Ship orders | | ✓ | ✓ |
| `stock.manage` | See stock, restock | | ✓ | ✓ |
| `billing.manage` | Invoices and their PDFs, payments, credit notes, reminders | ✓ | | ✓ |
| `users.manage` | Create, activate and deactivate accounts | | | ✓ |

Customers have no permissions. They use the `/api/me` routes, which take the client from the
token, never from the URL, so there is no id to swap for someone else's.

Three rules keep this safe by default:

- A **fallback policy** requires a signed-in user on every endpoint. Forgetting an attribute locks
  an endpoint; it never opens one. Open endpoints say `[AllowAnonymous]`: signing in, registering
  and browsing the catalog.
- Each permission is an authorization policy of the same name: `[Authorize(Policy = Permission.ShipOrders)]`.
  A policy on the controller and one on an action must both pass.
- The token carries the role, not the permissions. Changing what a role may do applies to every
  user at their next request.

The Angular app hides the menu entries and pages a user may not use, but that is only for
convenience. The API decides.

## Rate limiting

| Limit | Partition | Default |
|---|---|---|
| Sign-in and registration | IP address | 10 per minute |
| Everything else | User, or IP address when signed out | 300 per minute |

Over the limit the API answers `429` with a `Retry-After` header and code `rate_limited`. The limits
are in the `RateLimiting` settings. Behind a reverse proxy every request would come from the
proxy's address, so in Docker the API reads the browser's address from nginx's `X-Forwarded-For`
header (see [docker.md](docker.md#behind-nginx)).

## Errors

Every error is a problem details response with a `code` (see [api.md](api.md#errors)), including the
ones ASP.NET Core writes itself: `unauthorized` (401), `forbidden` (403), `not_found` (404),
`validation_failed` (400) and `rate_limited` (429). Unexpected exceptions are logged with their
details and answered with a generic `500` and code `internal_error`: stack traces, SQL and messages
never leave the server.

## Logging

[Serilog](https://serilog.net) writes structured logs, configured in the `Serilog` settings:

- **Development**: readable text on the console.
- **Production**: one JSON object per line (`appsettings.Production.json`), so a log platform can
  search by field.
- **One line per request** with method, path, status, duration and the user's id.
- **Security events** with their ids as fields: sign-ins, failed sign-ins (with the reason, for the
  logs only), registrations, and users created, activated or deactivated (and by whom).

Never logged: passwords, password hashes, tokens.

## Response headers

Every response has `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
`Referrer-Policy: no-referrer` and `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'`:
the API returns JSON and PDFs, never pages, so a browser may load nothing from a response. Swagger UI,
which only runs in development, is left out of the policy because it is a page with scripts. Outside
development the API also sends HSTS.

## Configuration

| Setting | Development | Production |
|---|---|---|
| `Jwt:SigningKey` | In `appsettings.Development.json` | **Required** from the environment: `Jwt__SigningKey`, 32+ random characters. The app does not start without it. |
| `Jwt:LifetimeMinutes` | 60 | 60 |
| `RateLimiting:AuthPerMinute` | 10 | 10 |
| `RateLimiting:RequestsPerMinute` | 300 | 300 |
| `Smtp:Password` | Not needed (Mailpit) | From the environment: `Smtp__Password` |

## Demo accounts

The demo data creates these accounts, all with the password `Demo123!`:

| Email | Role |
|---|---|
| `admin@superx.example` | Admin |
| `sales@superx.example` | Sales |
| `warehouse@superx.example` | Warehouse |
| `ana@example.com`, `marko@example.com` | Customer (card) |
| `billing@acme.example`, `ap@globex.example` | Customer (company) |

## Known limits

Fine for this demo, worth changing for a real shop:

- The token is kept in the browser's `sessionStorage`, readable by any script on the page. An
  `HttpOnly` cookie would hide it from scripts but needs CSRF protection.
- There is no refresh token, password reset, email confirmation or lockout after failed attempts
  (the rate limit slows guessing down instead).
