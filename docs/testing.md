# Testing

Three test projects, from fast and narrow to slow and wide. Each tests the rules at the lowest
level where they live, and the level above checks only that the parts are wired together.

| Project | Tests | What runs | Speed |
|---|---|---|---|
| `SuperX.Domain.Tests` | 53 | The aggregates on their own: no mocks, no I/O. | < 1 s |
| `SuperX.Application.Tests` | 36 | The application services and event handlers on the in-memory store, with a fake clock, a fake card gateway and a mailbox that keeps what was sent. | ~2 s |
| `SuperX.Api.Tests` | 36 | The real API in memory (`WebApplicationFactory`) on PostgreSQL and Mailpit in Docker (Testcontainers): routes, status codes, permissions, health checks, SQL and the emails. | ~20 s |

```text
         ┌───────────┐  HTTP, JSON, permissions, EF Core + PostgreSQL, SMTP
         │    API    │  36 tests, Docker
       ┌─┴───────────┴─┐  use cases: checkout, billing, emails, PDFs, time
       │  Application  │  36 tests, in memory
     ┌─┴───────────────┴─┐  rules: money, stock, order and invoice states
     │      Domain       │  53 tests, plain objects
     └───────────────────┘
```

## What each level checks

- **Domain**: every rule an aggregate enforces, including the error code it throws
  (`order.empty`, `invoice.overpayment`). Example:
  [OrderTests.cs](../tests/SuperX.Domain.Tests/Ordering/OrderTests.cs).
- **Application**: what a use case does across aggregates. Placing an order reserves all the
  stock or none, confirming a card order charges the card and emails the invoice with its PDF,
  reminders go out only after the due date, and a failing email never undoes a change.
  [TestShop.cs](../tests/SuperX.Application.Tests/TestShop.cs) builds the same service collection
  the app uses (`AddApplication()` + `AddInMemoryInfrastructure()`) and swaps three things:
  - `TimeProvider` is a `FakeTimeProvider`, so a test can move the clock 16 days forward.
  - `INotificationSender` is a mailbox that keeps every email.
  - `IPaymentGateway` answers at once, and can be told to decline.

  Each test gets its own shop, so tests never see each other's data.
- **API**: what only the real host can show, such as the routes, `401`/`403`, problem details,
  the PDFs over HTTP, rate limits, concurrency conflicts in PostgreSQL and the emails arriving in
  Mailpit. The test classes share one app and one database
  ([ShopApiFactory.cs](../tests/SuperX.Api.Tests/ShopApiFactory.cs)), so each test makes its own
  customer and never assumes an empty table.

## Run them

```bash
dotnet test                 # everything (Docker must be running for the API tests)
dotnet test tests/SuperX.Application.Tests   # one project
bash scripts/coverage.sh    # everything, with a coverage report
```

`scripts/coverage.sh` collects coverage with coverlet, merges the three projects with
ReportGenerator (a local dotnet tool, see `dotnet-tools.json`) and writes:

- `TestResults/coverage/index.html`: the report, line by line.
- `TestResults/coverage/Summary.txt` and `SummaryGithub.md`: the numbers, for the console and CI.

It fails if line coverage is below 90%. Set `MIN_LINE_COVERAGE` to change that.
[coverage.runsettings](../coverage.runsettings) decides what counts: the `SuperX.*` assemblies,
without the tests, the console demo, migrations and generated code.

Keep `coverlet.collector` at 10.x or later. On Linux (and so in CI), 6.x can't find ASP.NET Core's
shared framework when it instruments the API tests. It then skips the Application and Infrastructure
assemblies without failing, so coverage quietly drops to about 83%.

## Coverage

| | Before this PR | Now |
|---|---|---|
| Line | 82.6% | 96.6% |
| Branch | | 81.1% |
| Method | | 97% |

Some code is left uncovered on purpose, such as argument guards that the API's validation already
stops, and `Equals` overloads. Coverage shows which code no test runs. It can't show whether the
tests check the right things, which is why each test asserts the outcome (state, error code,
email) and not only that nothing threw.

## Code quality

The build is strict (`Directory.Build.props`):

- warnings are errors;
- the .NET analyzers run their `Recommended` rules (`AnalysisMode`);
- the `.editorconfig` style rules are part of the build (`EnforceCodeStyleInBuild`).

A rule that doesn't fit is switched off in `.editorconfig` with a comment saying why. A single
exception gets `[SuppressMessage]` with a justification. For example, catalog search uses
`ToLower()` because PostgreSQL can't translate the culture-aware overloads.
