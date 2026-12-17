# Conventions

Short on purpose: this is a small learning app. Where a rule is missing, follow the code around you.

## Backend (.NET)

- **Layers**: Domain ← Application ← Infrastructure ← Api. Business rules live on the entities and
  value objects; application services load, call the domain and save. Controllers only translate
  HTTP to a service call.
- **One type per file**, the file named after the type. Small related records (a DTO family) may
  share a file such as `Requests.cs`.
- **`sealed`** classes and records unless a type is designed for inheritance. Primary constructors
  for dependency injection; no field that only copies a constructor parameter.
- **Requests** are positional `sealed record`s with DataAnnotations on the parameters. Every `Guid`
  that identifies a resource gets `[NotEmpty]`: `[Required]` lets `Guid.Empty` through.
- **Errors**: throw `NotFoundException`, `ConflictException` or a `DomainException` with a stable
  `code`; `ApiExceptionHandler` maps them to problem details (see [api.md](api.md)). Never return an
  exception's message for an unexpected error.
- **Async** all the way, with a `CancellationToken` passed through.
- **Security**: every endpoint asks for a permission (`[Authorize(Policy = Permission.X)]`), never
  a role; open endpoints say `[AllowAnonymous]`. Customer endpoints take the client from the token
  (`User.ClientId()`), never from the route. Log with `[LoggerMessage]` methods; never log
  passwords or tokens. See [security.md](security.md).
- **Persistence**: one `IEntityTypeConfiguration` class per aggregate, covering its child entities;
  no EF attributes in the domain. Repository predicates use stored properties only, so they run in
  SQL. A model change ships with its migration (see [database.md](database.md)).
- **Formatting and analyzers**: `dotnet format` must leave nothing to change
  (`dotnet format --verify-no-changes`). Warnings are errors, the .NET analyzers run their
  `Recommended` set and the build checks the `.editorconfig` style rules (`Directory.Build.props`).
  Switch a rule off in `.editorconfig` with a comment saying why, or for one member with
  `[SuppressMessage]` and a `Justification`.
- **Tests**: method names read as a sentence about the behaviour
  (`Confirming_an_order_twice_returns_409`). Domain tests need no mocks; application tests run the
  services on the in-memory store with a fake clock; API tests run the real app on PostgreSQL. See
  [testing.md](testing.md).

## Frontend (Angular)

- **Standalone components with inline templates and styles**, one component per file, the file
  named after what it is (`catalog-page.ts`, `pager.ts`). Global look in `src/styles.scss`.
- **Signals for all state** (the app is zoneless): `signal`, `computed`, `linkedSignal`; `input()`
  and `output()`, never the decorators. `effect()` only for side effects such as loading the cart
  when a customer signs in, never for derived state.
- **`inject()`**, not constructor parameters. Members a template does not use are `#private`.
- **HTTP** goes through `core/api.ts` and returns promises (`firstValueFrom`); no `.subscribe()`.
  The `problemInterceptor` shows every error as a toast, so pages call `attempt()` or `succeeded()`
  and only handle the success path.
- **Auth**: `core/auth.ts` holds the signed-in user; the auth interceptor adds the token and signs
  out on a 401. Guard routes with `customerGuard` or `permissionGuard(...)` and hide what a user
  may not do with `auth.can(...)`; the API still checks everything.
- **Imports** across folders use the `@/` alias (`@/core/api`).
- **Naming**: module-level constants in camelCase (`pageSize`), no `SCREAMING_CASE`.
- **Templates**: `@if` / `@for`, not `*ngIf` / `*ngFor`; every `<button>` has a `type`; a control
  without a visible label gets an `aria-label`; no nested ternaries.
- **Search inputs** debounce (300 ms) and commit at once on Enter; only the newest response may
  update the page.
- **Formatting**: Prettier (`npm run format`); `npm run check` must pass.

## Comments

Write a comment only for what the code cannot say: a business rule's reason, a constraint, a known
gap. No comments that restate the next line, no section banners, no commented-out code, no TODOs.

## Git

- Branch per key result: `feature/kr<n>-<topic>`. One pull request per key result into `master`.
- Commit messages: imperative subject, at most 72 characters, a body that says why.
