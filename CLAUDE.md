# CLAUDE.md

Aurum tracks the price of gold, saves the big moves, and explains them with a local AI model.
.NET API in `src/`, Expo app in `app/` (web only for now).

**Keep this file short, and don't add others in subfolders.** How the code works goes in
`docs/code-overview.md`, and why goes in `ops/decisions/decisions.md`.

## Where to look

| Before you… | Read |
|---|---|
| Change existing code | Its section in `docs/code-overview.md`, then the D-numbers it cites in `ops/decisions/decisions.md` |
| Add or change an endpoint | `docs/best-practices-api.md` (rules and checklist), `docs/cqrs-guide.md` (step by step) |
| Write a test | `docs/code-overview.md`, section 14 |
| Work in `app/` | `docs/best-practices.md`, `docs/best-practices-redux.md` (the target; most of it isn't built) |
| Pick up the next task | `ops/phase-4-todo.md` |

These files are long. Search for the heading or D-number and read that section. `plans/` is gitignored:
ask for its contents.

## Commands

```bash
dotnet build
dotnet test                                                    # needs Docker
dotnet test --filter "FullyQualifiedName~QuotaGovernorTests"   # one class
dotnet format                                                  # before committing
docker compose up --build                                      # full stack
dotnet ef migrations add <Name> --project src/Aurum.App.Infrastructure.Data   # no --startup-project
```

## Rules that are easy to break

- **No web request may call a price service or `IOllamaClient`.** Every price request
  counts against a monthly limit, retries included, and one Ollama call can take 6 minutes.
- **Every registration goes in `Aurum.App.ServiceRegistration`, one file per area, called from
  `Program.cs`; web-only ones stay in `Program.cs`** (D-39). The order of lines in `AddPriceSource<T>`
  matters.
- **Controllers only call `IMediator`.** Logic lives in handlers: no service layer, and no handler that
  only passes the call on.
- **Only `Aurum.App.Infrastructure.Data` uses `AurumDbContext`** (D-34). Handlers, timers, importers
  and tests go through repositories and `IUnitOfWork`; raw SQL lives in a Data repository too.
  Exceptions: `DataRegistration.cs` registers it, and tests of Data classes use `PostgresFixture`.
  `DbContextBoundaryTests` fails on a new use.
- **Repositories return DTOs from `Aurum.App.DTOs`; no entity leaves Data** (D-35). Writes are named
  repository methods that take input records (`NewPriceTick`). `EntityBoundaryTests` fails on a new use.
- **Every endpoint requires sign-in** (D-31). User id, role and session come from claims, never the
  request. Never log or store a password or a raw token.
- **A command that ends sessions loads the user `FOR UPDATE` first** (D-31).
- **Times come from the injected `TimeProvider`**, never `now()` in the app's SQL. Raw SQL sets
  `CreatedAt` and `UpdatedAt` itself.
- **Don't rewrite `PostgresQuotaGovernor`'s raw SQL in EF** (D-7).
- **Poll order is memory, save the tick, publish, save events** (D-16, D-18, D-19).
- **The app runs as one process.** Migrations, the timers and their importers depend on it.
- **Never show `news_articles` to anyone else**: the feeds' terms forbid it (D-29).
- **Log with `IAppLogService<T>`, not `ILogger<T>`.** It writes to `app_logs`, not the console (D-25).
- **A new `.env` setting needs a line in `docker-compose.yml`**, or it never reaches the container.
- **Don't add AutoMapper (security advisory) or upgrade MediatR past 12.5.0 (paid licence).** Keep
  StackExchange.Redis on 2.x.
- **Tests use a real Postgres and Redis**, never in-memory. Every new feature needs controller, handler
  and validator tests. Some tests pin a decision: check the log before deleting one.
