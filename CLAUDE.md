# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Deeper notes live beside the code they describe and load when you work in that folder:
`src/Aurum.App.Infrastructure.Pricing/CLAUDE.md` (quota chain, configuration) and its `Cache/`,
`Deltas/`, `Macro/` and `News/` folders, `src/Aurum.Api/Hubs/`, `src/Aurum.App.Application/Prices/` and `Macro/`,
`src/Aurum.App.Infrastructure.Data/`, `src/Aurum.App.Infrastructure.AI/`, `src/Aurum.App.Infrastructure.Auth/`
(sign-in, sessions and the locks that keep them correct) and `src/Aurum.Api.Tests/`. The reasoning behind each rule is in
`ops/decisions/decisions.md` under the D-number given.

## Commands

```bash
dotnet build                                              # whole solution (Aurum.slnx)
dotnet test                                               # all tests — needs Docker
dotnet test --filter "FullyQualifiedName~QuotaGovernorTests"   # one class
dotnet test --filter "FullyQualifiedName~ResolvePeriod"        # one test; its class still starts Postgres
dotnet format                                             # before committing
docker compose up --build                                 # full stack: postgres, redis, ollama, api

# migrations, from the repository root
dotnet ef migrations add <Name> --project src/Aurum.App.Infrastructure.Data
dotnet ef migrations list       --project src/Aurum.App.Infrastructure.Data
dotnet ef database update       --project src/Aurum.App.Infrastructure.Data
dotnet ef migrations script --idempotent --project src/Aurum.App.Infrastructure.Data
```

`~` in `--filter` is a substring match on the fully-qualified name.

- **No `export` and no `--startup-project`** for `dotnet ef`. `AurumDbContextFactory` supplies the
  connection; commands that connect (`database update`) need `AURUM_DESIGN_CONNECTION` in `.env`
  pointing at `Host=localhost`, because `.env`'s `Host=postgres` only resolves inside compose.
  Details in `src/Aurum.App.Infrastructure.Data/CLAUDE.md`.
- You rarely need `database update`: `Program.cs` migrates at startup.
- Tests require Docker. If `docker ps` is permission-denied, `sudo usermod -aG docker $USER` and log
  back in.

## Architecture

Eight projects. The layer table in `docs/best-practices-api.md` is the contract.

```
src/
├── Aurum.App.SharedKernel/            ApiResponse<T>, CursorPage<T>, AuditableEntity, SupportedSymbol
├── Aurum.App.Infrastructure.Data/     AurumDbContext, Entities/, Migrations/, IUnitOfWork
├── Aurum.App.Infrastructure.Pricing/  Sources/, Quota/, Jobs/, Cache/, Deltas/, Realtime/ — the price feed;
│                                      Macro/ — the FRED and BLS clients, FredImporter, FredRelease (the
│                                      release calendar's times) and FomcCalendar, the Fed's decision
│                                      days kept by hand (D-22, D-23, D-26, D-28);
│                                      News/ — the RSS reader, the gold filter and NewsImporter (D-29)
├── Aurum.App.Infrastructure.AI/       Ollama/ — IOllamaClient (one request at a time), its settings,
│                                      Answers/ (the answer records), PromptTemplate (ops/prompts/) and
│                                      OllamaStartupCheck (D-30)
├── Aurum.App.Infrastructure.Auth/     Passwords/ — PasswordService (ASP.NET's PasswordHasher);
│                                      Sessions/ — RedisSessionStore, sessions keyed by token hash (D-31)
├── Aurum.App.Logging/                 IAppLogService<T>, its queue and drain, IRequestContextAccessor (D-24)
├── Aurum.App.Application/             Common/CQRS, Common/Behaviors, Prices/, Macro/, Sessions/, Users/
├── Aurum.Api/                         Program.cs (every registration), Controllers/, Hubs/ (SignalR),
│                                      Auth/ — the Session scheme, claims, Swagger's Bearer scheme
└── Aurum.Api.Tests/
```

Six things that look wrong without the reason:

- **`Infrastructure.Pricing` is a project the layer table does not list.** Price sources are
  external HTTP clients and the poller is a background job; neither fits "EF Core queries,
  repositories, DbContext". It depends on `Infrastructure.Data` because it writes five groups of
  tables: the quota governor `api_quota_windows`, the poller `price_ticks` and `price_sources`, the
  poller `price_events` (through `PriceEventSql`), `FredImporter` `macro_series`,
  `macro_observations` and `macro_releases`, and `NewsImporter` `news_articles`. `LatestQuoteCache`
  and `DeltaEngine` also read `price_ticks` to warm up.
- **`Aurum.App.Logging` is its own project, below Application and Pricing** (D-24). Application
  references Pricing (D-20), so a log service in Application could never be used by Pricing: the
  reference back would be a cycle. Logging depends only on Data and SharedKernel. Application
  references it explicitly, not only through Pricing, because `LoggingBehavior` uses it.
- **`Infrastructure.AI` is a separate project, not a folder in Pricing** (D-30). It is the boundary
  to Ollama, and a cloud AI client would sit beside `Ollama/` if Aurum goes live (D-6). It references
  only Logging and SharedKernel and writes nothing to the database. Nothing but `Aurum.Api`
  references it yet; item 6's worker will add a reference from Pricing, which can't loop because AI
  references neither Pricing nor Application.
- **`Infrastructure.Auth` is a separate project** (D-31): Redis is an outside system like Ollama.
  It references only Data (for the `User` type) and SharedKernel. Application references it, as it
  references Pricing (D-20), because the session and user handlers use it directly.
- **`Aurum.Api` references all seven other projects.** It is the composition root and must name every type
  it registers. The layer rule still holds for `Controllers/`: a controller reaching past
  `IMediator` into Infrastructure is the violation.
- **`AutoMapper` is deliberately absent.** Every version, 15.0.1 included, carries the unpatched
  advisory GHSA-rvv3-g6hj-g44x. Handlers map by hand. **`MediatR` is pinned to 12.5.0**: 13+ needs a
  paid licence key checked at runtime, so a bump fails the first `Send()` in production, not the
  build.

### Dependency injection — every registration is in `Program.cs`

No `Add<Module>Module` methods, no per-layer `ServiceCollectionExtensions`. **D-5 records both the
original module seam and its reversal** — read it before registering anything elsewhere.

- MediatR handlers and FluentValidation validators are found by assembly scanning (`AddMediatR()`,
  `AddValidatorsFromAssemblyContaining<T>()`). Everything else, repositories included, is registered in
  `Program.cs`.
- `Infrastructure.Pricing` grants `InternalsVisibleTo("Aurum.Api")` so `Program.cs` can name its
  internal types: `QueryKeyAuthHandler`, `RegisteredPriceSource`, both options validators,
  `LatestQuoteCache`, `DeltaEngine`, `FailoverPriceFeed`, `FredImporter`, `MacroPollingService`,
  `NewsImporter` and `NewsPollingService`. Nothing outside the module should
  resolve them, so don't make them public to satisfy wiring. `Infrastructure.AI` does the same for
  `OllamaOptionsValidator`, `OllamaClient` and `OllamaStartupCheck` (D-30), and
  `Infrastructure.Auth` for `PasswordService` and `RedisSessionStore`.
- **`SourceCircuitStore` is public** so the `/sources` endpoint can call `SnapshotAll()` (D-20), but
  its constructor and `For()` stay internal. The container only calls public constructors, so
  `Program.cs` registers it with a factory lambda.
- **`Program.AddPriceSource<T>` is a member of `Program`, not a local function**, so tests can call
  it. The order of two lines inside it — resilience handler above `QuotaHandler` — is what
  `ResilienceWiringTests` pins. Swapping them makes retries uncounted (see the Pricing CLAUDE.md).
  **`Program.AddOllama`** is a member for the same reason: `OllamaClientTests` drives it with only
  the primary handler swapped. It registers `IOllamaClient` as a **singleton** whose lock must be the
  only one in the process; a typed client or a scoped lifetime would give each copy its own lock.
  **`Program.AddSessionAuthentication`** is a member for the same reason: `SessionAuthenticationHandlerTests`
  drives it. It sets the `Session` scheme, the `Admin` policy and the **fallback policy that requires
  sign-in on every endpoint without `[AllowAnonymous]`** (D-31).
- Redis: one `IConnectionMultiplexer` singleton, connected on first use (`AbortOnConnectFail = false`),
  shared by `RedisSessionStore` and the `/health/ready` check. `IPasswordService` and `ISessionStore`
  are singletons; `IUserRepository` is scoped. **StackExchange.Redis is pinned to 2.x**:
  `AspNetCore.HealthChecks.Redis` 9.0.0 is built against 2.7.4, and a 3.x client under it could fail
  at runtime, not at build.
- `services.AddSingleton(typeof(IAppLogService<>), typeof(AppLogService<>))`, all from
  `Aurum.App.Logging` (D-25). **Every log dependency is a singleton**: `IAppLogQueue` (a scoped
  queue drops rows when the request ends), `IRequestContextAccessor` and `TimeProvider`. That is what
  lets the poller, the cache and other singletons take `IAppLogService<T>` directly. Never give
  `AppLogService` a scoped dependency; `AurumApiFactoryTests` boots with scope validation and fails
  if one appears. `AppLogDrainService` batches rows into `app_logs`.
- `IRequestContextAccessor` (in `Aurum.App.Logging`) is implemented by `HttpRequestContextAccessor`
  in `Aurum.Api`, which reads the current request on every call, so a singleton holds no request's
  details. Neither Logging nor Application may reference `IHttpContextAccessor`. Outside a request it
  yields `RequestContext.None`, which lets background jobs share `IAppLogService<T>`.

### Frontend (`app/`)

An Expo scaffold: `App.tsx`, `src/fixture/generateTicks.ts`, `src/fixture/rng.ts`. Charting is
settled on `lightweight-charts` (D-2); nothing is wired up.

**There is no Expo Router, Redux, NativeWind, Gluestack UI, `src/subscreens/`, `components/`,
`babel.config.js`, `jest.config.js` or `eslint.config.js` here.** `docs/best-practices.md` and
`docs/best-practices-redux.md` are the **target from the Phase 1 dashboard onward** (the next
frontend work; Phase 4 adds phone apps and alerts); examples marked "Found in the original app" come
from another project. Check a path exists before citing it.

### Data flow (CQRS with MediatR)

```
Request → Controller → IMediator.Send() → Pipeline Behaviors → Handler → Repository/DbContext → Database
              ApiResponse ← Controller ← Handler ← manual mapping ← Entities
```

Pipeline: LoggingBehavior → ValidationBehavior → TransactionBehavior (commands only) → Handler.
The DbContext is `AurumDbContext`. The features are `Prices` and `Macro`, both queries only
(see `src/Aurum.App.Application/Prices/CLAUDE.md` and `Macro/CLAUDE.md`), and `Sessions` and `Users`,
the first with commands (see `src/Aurum.App.Infrastructure.Auth/CLAUDE.md`). Their commands return a
result for every refusal (`SessionDto?`, `UserCommandOutcome`) instead of throwing, so the
transaction still commits a failure count; the controller maps each result to a status code.
The scheduled work is `PricePollingService`,
`MacroPollingService` and `NewsPollingService`, three `BackgroundService`s outside MediatR, plus
`OllamaStartupCheck`, which runs once at startup and only logs. News has no endpoint yet (Phase 3). A feature with commands adds `Commands/`,
`Handlers/Commands/`, a validator per command and `Infrastructure.Data/Repositories/{Feature}/`;
`docs/cqrs-guide.md` shows the shape. **No new service layer** — handlers replace services.

### Controller rules

- Thin: receive request → `mediator.Send()` → return `ApiResponse<T>`
  (`SharedKernel/Common/ApiResponse.cs`). Never anonymous types.
- `sealed`, with `IMediator` + `IAppLogService<TController>` in a primary constructor. Actions
  return `ActionResult<ApiResponse<T>>` and start with `const string action = nameof(...)`.
  `PricesController` is the one to copy.
- Attributes: `[ApiController]`, `[Authorize]`, `[Route("api/v1/{feature}")]`,
  `[Produces("application/json")]`. Admin-only actions add `[Authorize(Policy = AuthConstants.AdminPolicy)]`.
  **`[AllowAnonymous]` only on purpose**: today sign-in and register. `EndpointAuthorizationTests`
  holds the list of open endpoints and fails on a new one.
- **Ids, the session hash and the caller's role come from claims** (`Aurum.Api/Auth/SessionClaims.cs`,
  `User.FindFirstValue`), never the request body or query string.
- **No log row carries a password or a token**, and sign-in rows don't carry the user name (a name
  field often holds a mistyped password). Request records and commands that hold a password override
  `ToString()`.
- Every action has try/catch, in this order: `ValidationException` → 400 (when a validator exists);
  `OperationCanceledException when (ct.IsCancellationRequested)` → rethrow; `Exception` →
  `LogErrorAsync(action, ex, ct: CancellationToken.None)` and
  `CreateError(ErrorMessages.UnexpectedErrorMessage)`.
- **Security-configuration actions log failures only — no success row.** None exist yet; add the
  enforcing test with the first one. Every other action logs success with
  `LogAsync(LogType.ActionLog, ...)`. Lock, unlock, deactivate and password changes are **not**
  security configuration: they log success rows (D-31).
- Catch `FluentValidation.ValidationException` on any endpoint whose command or query has a
  validator → 400.
- `CancellationToken ct = default` on every async action. No business logic, DB access, external HTTP or
  `async void`.

### Handler rules

- One handler per command/query, implementing `IRequestHandler<TRequest, TResponse>`.
- **Business logic lives in the handler — never a pass-through to a service.** When moving logic out
  of a service, delete the interface, implementation and `Program.cs` registration, and move other
  consumers to `IMediator`.
- Query handlers may inject `AurumDbContext`, always with `AsNoTracking()`. Command handlers use
  `IUnitOfWork` or repositories; `TransactionBehavior` wraps them.
- Manual entity ↔ DTO mapping. Never return entities. DTOs never reference entities, and vice versa.
- Pass `CancellationToken` to every async call. No manual validation or transactions.
- No hardcoded status strings or IDs: use `SupportedSymbol.*` and each source's `SourceCode`
  constant (`GoldApiIoSource.SourceCode`). Constants live in `SharedKernel/Constants/`, one class per
  topic; add a class there if none fits. A constant that belongs to one class stays on it
  (`SourceCode`, an options `SectionName`, `private const`). Same on the frontend.

### Validator and repository rules

- **Every command must have a FluentValidation validator** (extends `AbstractValidator<TCommand>`)
  — a blocker. One per command in
  `Application/{Feature}/Validators/{CommandName}Validator.cs`, auto-discovered. Queries usually
  need none. **A validator never ships without its test file.**
- Repositories take `AurumDbContext` only, return entities only, live in `Repositories/{Feature}/`,
  and use `AsNoTracking()` for **every** read-only query, including ones used by query handlers.

## Invariants that are easy to break from outside their folder

Each folder's CLAUDE.md has the full reasoning. These are the ones a change elsewhere can break:

- **GoldAPI's free tier is ~100 requests a month.** Nothing that serves a web request may call a
  price service. Every retry attempt spends quota.
- **Nothing that serves a web request may call `IOllamaClient`.** One call can wait for the lock and
  then take up to 6 min 2 s, and a dead Ollama is retried (D-30).
- **`PostgresQuotaGovernor.AcquireAsync` stays one raw SQL upsert.** Don't rewrite it in EF (D-7).
- **The injected `TimeProvider` stamps every time the app writes.** `now()` never appears in the app's
  SQL (only the migration seeds use it, outside the host's clock); raw SQL passes
  `CreatedAt`/`UpdatedAt` itself.
- **Poll order is memory → tick save → publish → events** (D-16, D-18, D-19).
- **`PriceTick.Retention` equals the migration's `INTERVAL '30 days'`.**
- **Single instance only.** Startup migration, the poller, the event waiting period, SignalR
  groups, `FredImporter` and `NewsImporter` (each its timer's only writer), and the Ollama client's
  one-request lock all assume one process. (The user locks are in Postgres and would hold across copies.)
- **A session exists in Redis only for an Active user** (D-31). The per-request check reads Redis
  only, so a lock or deactivate takes effect only because it ends the sessions. **A command that ends
  sessions loads the user `FOR UPDATE` before calling `RevokeAllAsync`**: `TransactionBehavior` saves
  after the handler returns, so changing the user first is not enough. Register and set-status take
  the advisory lock first, then the row.
- **The raw session token is never stored or logged.** Redis, the `sid` claim and the logs hold its
  SHA-256 hash; `app_logs.RequestPath` has no query string, which is what keeps the hub's
  `?access_token=` out. Keep Serilog's `Microsoft.AspNetCore` override at Warning or above: at
  Information the console log prints request URLs, hub tokens included. `TokenNeverLoggedTests`
  guards the database side.
- Compose forwards only the variables listed under `api.environment`; a new `.env` setting without a
  line there never reaches the container.

## Conventions

- Decisions go in `ops/decisions/decisions.md` with reasoning and rejected alternatives. `plans/` is
  gitignored (roadmap `aurum-phased-plan.md`, requirements `aurum_brd.md`); ask for the contents
  rather than assuming the paths resolve.
- Comments explain *why* and non-obvious behaviour for a mid-to-senior engineer.
- Prose names the failure mode a decision avoids. Match that in docs and the decision log.
- REST: `GET/POST /api/v1/{resources}`, `GET/PUT/DELETE /api/v1/{resources}/{id}`. No verbs,
  lowercase.
- Logging: always `IAppLogService<T>`, not `ILogger<T>`, background jobs included (D-25). Only
  `AppLogQueue` and `AppLogDrainService` keep `ILogger`, because the log can't report its own failure.
  It writes to `app_logs` only, **never the console**. Auto-enriched (UserId, TenantId, IpAddress,
  UserAgent, RequestPath, HttpMethod, CorrelationId), queued, non-blocking. `Action` is a stable key
  (a method or event name); the readable message goes in `details` as an interpolated string.
  Success: `LogAsync(LogType.ActionLog, action, details, 200)`; pass `level: LogLevel.Warning` for a
  warning. Error: `LogErrorAsync(action, exception, 500)`, always `Error`; background jobs add
  `details:` and `logType: LogType.SystemLog`. In a synchronous method, discard the task with `_ =`.

## Testing (backend)

xUnit + Moq in `src/Aurum.Api.Tests/`, against a real Postgres via Testcontainers — never an
in-memory or SQLite provider. **Every new CQRS feature needs controller, handler and validator test
files.** Naming, required cases per endpoint and per-class notes are in that folder's CLAUDE.md.
