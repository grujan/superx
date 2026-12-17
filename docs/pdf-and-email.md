# PDFs and email

## Invoice and credit note PDFs

Invoices and credit notes are drawn as A4 PDFs with [QuestPDF](https://www.questpdf.com). Both use
one layout:

- The shop's details, the document number and its dates (invoice: order, due date, status;
  credit note: the invoice it credits and why).
- **Bill to**: the client's name and address as they were when the invoice was issued.
- The lines: SKU, article, quantity, unit price, VAT rate and net amount.
- Net, VAT and total. An invoice that has been paid or credited since also shows what was credited,
  what was paid and what is still due (or owed back).
- A closing note: how to pay (bank transfer, with the account and the reference to quote), or that
  the card was charged or refunded.

A PDF is drawn each time someone asks for it and is never stored, so it always shows the invoice's
current status. Everything else on it (lines, prices, address) is a snapshot that never changes.

| Who | Route |
|---|---|
| Staff with `billing.manage` | `GET /api/invoices/{id}/pdf`, `GET /api/credit-notes/{id}/pdf` |
| The customer | `GET /api/me/invoices/{id}/pdf`, `GET /api/me/credit-notes/{id}/pdf` (another client's document is 404) |

The web app has a **PDF** button next to each invoice and credit note. The file needs the access
token, so the app fetches it like any other call and then saves it.

QuestPDF is free under its [Community license](https://www.questpdf.com/license/) for individuals
and companies with less than USD 1M annual revenue; the renderer says so in code.

## Emails

| When | To | Attached |
|---|---|---|
| An order is placed | The client | |
| An order is confirmed and invoiced | The client | The invoice |
| An invoice is paid in full | The client | |
| An order ships or is cancelled | The client | |
| A credit note is issued | The client | The credit note |
| Stock drops to the reorder level | `warehouse@superx.local` | |
| Billing sends overdue reminders | Each client with an overdue invoice | |

The domain raises an event, and a handler in `Notifications/NotificationHandlers.cs` writes the
email. Events are handled after the change is saved, within the same request: if the mail server
is down, the error is logged and the order is still confirmed.

Emails go out over SMTP with [MailKit](https://github.com/jstedfast/MailKit). Without an SMTP host
in the settings, they are written to the log instead.

### Mailpit

In development every email lands in [Mailpit](https://mailpit.axllent.org), started by
`docker compose up -d`. It accepts mail on port 1025 and never delivers it anywhere; read it at
**http://localhost:8025**, attachments included.

The API tests start their own Mailpit container and read the emails through its API, so they check
that the invoice really arrives with the PDF attached.

### Settings

| Setting | Development | Production |
|---|---|---|
| `Smtp:Host` | `localhost` (Mailpit) | The mail server; empty means "log only" |
| `Smtp:Port` | `1025` | Usually 587 |
| `Smtp:Security` | `Auto`: TLS if the server offers it | `StartTls` or `SslOnConnect` |
| `Smtp:UserName`, `Smtp:Password` | Not set | From the environment: `Smtp__UserName`, `Smtp__Password` |
| `Smtp:From` | `SuperX <shop@superx.local>` | The shop's real address |

## Known limits

Fine for this demo, worth changing for a real shop:

- Emails are sent during the request, so the request waits for the mail server, and an email that
  fails is not retried. A real shop would save emails to an outbox table in the same transaction
  as the change and send them from a background worker.
- PDFs are not archived. Some countries require keeping the exact file that was sent.
- Company invoices don't show the client's VAT number, because the invoice doesn't keep a copy of it.
- The shop's own details and bank account are constants in `QuestPdfRenderer`.
