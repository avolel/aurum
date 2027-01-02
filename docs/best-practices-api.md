# Aurum — how the API code is organised

> Where to put your code, what each layer does, and the rules every change should follow.

This guide describes the target shape of the API. Where a rule refers to something that doesn't exist
yet, it says so. For what exists today, see `docs/code-overview.md`.

A few terms used throughout:

- **Controller**: the class that receives a web request and sends back a response.
- **Command**: a request that changes data (create, update, delete).
- **Query**: a request that only reads data.
- **Handler**: the class that does the work for exactly one command or query.
- **DTO** (data transfer object): a plain class shaped for what the API sends or receives. It's kept
  separate from the database classes on purpose.
- **Entity**: a class that maps to a database table.
- **Repository**: a class that reads and writes one kind of entity.
- **MediatR**: the library that takes a command or query and finds the right handler for it.
- **FluentValidation**: the library used to write input checking rules.

---

## The layers

Each layer is its own project. A project can only use the projects listed in its "Uses" column, so
breaking a rule below usually won't compile.

**Two rules the compiler can't check:**

- **Only the Database layer uses `AurumDbContext`** (D-34). Every other project, the tests
  included, reads and writes through repositories and `IUnitOfWork`. `DbContextBoundaryTests` fails
  when a file outside the Data project names the context in code.
- **No entity leaves the Database layer** (D-35). Repositories return DTOs from `Aurum.App.DTOs` and
  take input records from it, such as `NewPriceTick`. `EntityBoundaryTests` fails when a file
  outside the Data project names the entities' namespace.

Several projects can *see* the Data project, because the repositories and `IUnitOfWork` live there.
Seeing it doesn't make the context or the entities fair game.

| Layer | Project | What it does | Uses | Never does |
|-------|---------|--------------|------|------------|
| **Web** | `Aurum.Api` | Receives web requests, checks the sign-in token, wraps answers in `ApiResponse<T>`, hands work to MediatR | Application, Logging, DTOs, SharedKernel | Business rules, database access, calls to outside web services |
| **Application** | `Aurum.App.Application` | Commands, queries, handlers, validators | Infrastructure.Data (repositories and `IUnitOfWork` only), Infrastructure.Pricing, Infrastructure.Auth, Logging, DTOs, SharedKernel | Anything to do with web requests or controllers. Using `AurumDbContext`, naming an entity, or writing SQL |
| **Logging** | `Aurum.App.Logging` | The app's own log: `IAppLogService<T>` puts rows (`NewAppLog`) in a queue, and a background service saves them to `app_logs` | Infrastructure.Data (repositories and `IUnitOfWork` only), DTOs, SharedKernel | Anything to do with web requests (`Aurum.Api` supplies the request details), business rules, using `AurumDbContext` |
| **Database** | `Aurum.App.Infrastructure.Data` | Every database query and write, raw SQL included: repositories, `IUnitOfWork`, migrations, the entities, and the database context (`AurumDbContext`). The only project that uses the context or the entities. Repositories copy entities into DTOs | DTOs, SharedKernel | Business rules. Returning an entity |
| **DTOs** | `Aurum.App.DTOs` | The records passed between layers: what repositories return (`PriceTickDto`) and take (`NewPriceTick`), and what the API sends back | SharedKernel | Logic. Referring to an entity |
| **Shared** | `Aurum.App.SharedKernel` | Small types every layer uses (`ApiResponse<T>`, `CursorPage<T>`) | Nothing | Anything specific to one feature |

Three differences in this repository, explained in D-5 and D-39 of `ops/decisions/decisions.md`:

- There's one more project, `Aurum.App.Infrastructure.Pricing`, for the outside services (prices,
  economic figures and news) and the three timers that call them. It doesn't fit any row above. The Application layer uses it so the price handlers
  can read the latest price, the circuit breakers and the request counter (D-20). It can also use
  Logging.
- There's another, `Aurum.App.Infrastructure.AI`, for the client that talks to the local AI model
  through Ollama, and the check that runs at startup. It uses Logging and SharedKernel only (D-30).
  Application uses it for the explanation pipeline and the store of past moves.
- There's a third, `Aurum.App.Infrastructure.Auth`, for password hashing and the sign-in sessions
  kept in Redis (an in-memory database that runs as its own service). Its code uses only
  SharedKernel: password hashing works on plain strings, so it never sees a user row (D-35). The
  Application layer uses it, because the sign-in and user handlers call it directly, as the price
  handlers call Pricing (D-31).
- Registrations live in `Aurum.App.ServiceRegistration`, one method per area, which uses every
  project it registers and which `Program.cs` calls in order (D-39). `Aurum.Api` uses it, plus the
  seven projects its own code names: Application, DTOs, Logging, SharedKernel, Auth, Pricing and
  Data. The "Uses" rule above still applies to the code in `Controllers/`: a controller must never
  go around MediatR to reach database or pricing code. `DataRegistration.cs` names `AurumDbContext`
  once, to register it, and nothing else outside Data does (D-34).
- Pricing, AI, Auth and Logging follow the same two rules as Application. A timer or importer
  that saves rows calls a repository and `IUnitOfWork`, with DTOs and input records. It never asks
  the service container for `AurumDbContext`.

---

## Commands and queries, through MediatR

Every **new** endpoint must go through MediatR. The pattern of keeping reads (queries) and writes
(commands) apart is often called CQRS (command query responsibility segregation).

### What happens to a request

```
Controller → IMediator.Send() → LoggingBehavior → ValidationBehavior → TransactionBehavior* → Handler
                                                                         (* commands only)
```

Each "behavior" is a step every request passes through before reaching its handler:

- **LoggingBehavior**: writes one row per request to the `app_logs` table (through
  `IAppLogService`). A request that took over 500 milliseconds gets its row at the `Warning` level.
- **ValidationBehavior**: runs the FluentValidation rules for that request, and throws a
  `ValidationException` if any fail.
- **TransactionBehavior**: for commands only, runs the handler inside a database transaction (so
  either all its changes are saved or none are), using `IUnitOfWork.ExecuteInTransactionAsync()`.
  Queries skip it.

### Command or query?

| If the endpoint... | Use | Transaction? |
|---|---|---|
| Reads data (`GET`) | `IQuery<TResponse>` | No |
| Creates, updates or deletes (`POST`, `PUT`, `DELETE`) | `ICommand<TResponse>` | Yes, automatically |

### Writing a request

Examples use a made-up `PriceSources` feature with a command, to show the full shape. The names are
illustrative; none of these files exist. For a real, read-only feature, see
`src/Aurum.App.Application/Prices/`.

```csharp
// Query: reads only, no transaction
public record GetPriceSourceByCodeQuery(string SourceCode) : IQuery<PriceSourceDto?>;

// Command: changes data, runs inside a transaction
public record SetPriceSourceEnabledCommand(string SourceCode, bool Enabled) : ICommand<PriceSourceDto>;
```

- Use `record` types. They can't be changed after they're created, and two with the same values count
  as equal.
- A lookup for one item returns a type that can be empty (`PriceSourceDto?`), for when nothing is found.
- Queries that return pages of results return `CursorPage<T>`. The next page starts after a
  bookmark, not at a page number (D-20).

### Nothing to register

MediatR finds every handler, and FluentValidation finds every validator, by scanning the
`Aurum.App.Application` project at startup. Create the file and it's picked up.

> **Full guide with examples:** `docs/cqrs-guide.md`

---

## Folders for each feature

Every feature follows this layout. Example using `PriceSources`:

```
Aurum.Api/
  Controllers/
    PriceSourcesController.cs                  ← thin, hands work to MediatR

Aurum.App.Application/
  PriceSources/
    Commands/
      SetPriceSourceEnabledCommand.cs          ← the command record
    Queries/
      GetPriceSourcesQuery.cs                  ← the query record
      GetPriceSourceByCodeQuery.cs
    Handlers/
      Commands/
        SetPriceSourceEnabledCommandHandler.cs ← the business rules
      Queries/
        GetPriceSourcesQueryHandler.cs
        GetPriceSourceByCodeQueryHandler.cs
    Validators/
      SetPriceSourceEnabledCommandValidator.cs ← input checking rules

Aurum.App.DTOs/
  Prices/
    PriceSourceDto.cs                          ← what the API sends back
    PriceSourceRow.cs                          ← what the repository returns, when it differs

Aurum.App.Infrastructure.Data/
  Repositories/
    PriceSources/                              ← every read and write for this feature (D-34)
      IPriceSourceRepository.cs
      PriceSourceRepository.cs
  Entities/
    Pricing/PriceSource.cs                     ← the database class, never seen outside Data (D-35)
```

**Rules:**

- DTOs and input records live in `Aurum.App.DTOs/{Area}/`, by area (`Prices/`, `Users/`,
  `Macro/`...). Never in SharedKernel, never in the database project. An input record is named for
  what it creates (`NewPriceTick`, `NewAppLog`).
- One exception: `UserRequests`, which carries a raw password, stays in
  `Aurum.App.Application/Users/Requests/`, so the Data project can't see a password (D-35).
- A repository's interface and class both live in `Aurum.App.Infrastructure.Data/Repositories/{Feature}/`.
- Validators live in `Aurum.App.Application/{Feature}/Validators/`.
- There's no `Mappings/` folder. AutoMapper isn't used here, because every published version has an
  unfixed high-severity security warning. Repositories copy entity fields into DTOs by hand.

---

## How data moves

```
Request → Controller → IMediator.Send() → Behaviors → Handler → Repository / IUnitOfWork → AurumDbContext → Database
                                                                          └──────── Data project only ────────┘
              ApiResponse ← Controller ← Handler ← DTOs ← Repository (copies entities by hand)
```

| From → To | What's passed |
|-----------|---------------|
| Controller → MediatR | A command or query record |
| Handler → Repository | Input records (`NewPriceTick`) and query values |
| Repository → Handler | DTOs from `Aurum.App.DTOs` |
| Handler → Controller | DTOs |
| Controller → the caller | `ApiResponse<DTO>` |

**Boundaries:**

- DTOs never refer to entity classes, and entities never refer to DTOs.
- Turning entities into DTOs happens in the **repository**, inside the Data project (D-35).
- Repositories never return an entity.
- Handlers never use `AurumDbContext`, for reads or writes (D-34).

---

## Controllers

### What every controller has

- These four attributes: `[ApiController]`, `[Authorize]`, `[Route("api/v1/{feature}")]`,
  `[Produces("application/json")]`. `[Authorize]` means a caller without a valid session token gets
  401 (D-31).
- An action only an Admin may use also has `[Authorize(Policy = AuthConstants.AdminPolicy)]`. A
  signed-in caller who isn't an Admin gets 403.
- `[AllowDuringSetup]` only on what a user needs before finishing first-login setup. Every other
  endpoint answers 403 until then, and `EndpointAuthorizationTests` lists the marked ones (D-44).
- `[AllowAnonymous]` (anyone may call it) only where that is the point, such as signing in. The app
  requires sign-in everywhere else even if a controller forgets `[Authorize]`, and
  `EndpointAuthorizationTests` fails when a new open endpoint appears, so the open list is changed on
  purpose or not at all.
- The signed-in user's id, session and role come from the sign-in claims (the facts the server
  attached to the request after checking the token), read through `Aurum.Api/Auth/SessionClaims.cs`.
  Never take them from the request body, where the caller could write anything.
- `sealed`, with `IMediator` and `IAppLogService<TController>` taken in a primary constructor (the
  parameters listed on the class line, used directly with no private fields).
- Actions return `ActionResult<ApiResponse<T>>`, so the response type is in the signature.
- A `CancellationToken ct = default` on every async action, so work stops if the caller gives up.
- `const string action = nameof(ActionName);` at the top, used for every log row the action writes.
- Messages from `ErrorMessages` (`SharedKernel/Constants`), never string literals.

`PricesController` is the one to copy.

### What a controller does

1. Receives the web request.
2. Sends a command or query with `mediator.Send()`.
3. Returns an `ApiResponse<T>`.

**About logging twice:** `LoggingBehavior` already writes a generic success or error row for every
request. Every controller action must *also* log success and error itself, with details the
generic row can't know: IDs, row counts, whether something came from memory. So one request usually
produces two rows. That's on purpose. **Keep the explicit `appLogService.LogAsync(...)` calls
for success and error in every action.**

The one exception is actions that change security settings: those log **failures only**. Don't add
a success log to one. No test checks this yet, so it is up to review. Lock, unlock, deactivate,
reactivate and password changes don't count as security settings: they log success too (D-31).

### What a controller does NOT do

- Business rules (calculations, decisions, reshaping data)
- Calls to outside web services
- Turning JSON into objects or back, beyond what ASP.NET does automatically
- Database access (no database context, no raw SQL)
- Running work in parallel or coordinating tasks
- Building XML or SOAP messages (Simple Object Access Protocol, an older XML format for calling web
  services)

If an action is longer than about 15 lines, not counting the `try`/`catch`, the extra logic probably
belongs in a handler.

### Example

```csharp
// src/Aurum.Api/Controllers/PricesController.cs — GetHistory, the shape every action follows

[HttpGet("history")]
public async Task<ActionResult<ApiResponse<CursorPage<PriceTickDto>>>> GetHistory(
    [FromQuery] string? symbol,
    [FromQuery] DateTimeOffset? from,
    [FromQuery] DateTimeOffset? to,
    [FromQuery] int? limit,
    [FromQuery] string? cursor,
    CancellationToken ct = default)
{
    const string action = nameof(GetHistory);
    symbol ??= SupportedSymbol.Gold;            // a default, not a rule; rules go in the handler

    try
    {
        var page = await mediator.Send(new GetPriceHistoryQuery(symbol, from, to, limit, cursor), ct);

        await appLogService.LogAsync(
            LogType.ActionLog, action, $"symbol={symbol} from={from:O} to={to:O} rows={page.Items.Count}",
            StatusCodes.Status200OK, ct: ct);
        return Ok(ApiResponse<CursorPage<PriceTickDto>>.CreateSuccess(page));
    }
    // A validator failed: 400, with the reasons grouped by field. Queries with a validator need this too.
    catch (ValidationException ex)
    {
        await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
        return BadRequest(ApiResponse<CursorPage<PriceTickDto>>.CreateValidationError(ex.ToErrors()));
    }
    // The caller hung up: nobody reads a reply, and it is not a server fault, so no error row.
    catch (OperationCanceledException) when (ct.IsCancellationRequested)
    {
        throw;
    }
    catch (Exception ex)
    {
        // CancellationToken.None: the error row must be written even if the caller has gone.
        await appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None);
        return StatusCode(
            StatusCodes.Status500InternalServerError,
            ApiResponse<CursorPage<PriceTickDto>>.CreateError(ErrorMessages.UnexpectedErrorMessage));
    }
}
```

When the handler returns null for "not there", build the response once and send its own status, as
`GetLive` does for 503:

```csharp
var response = price is null
    ? ApiResponse<LivePriceDto>.CreateError(ErrorMessages.NoPriceMessage, StatusCodes.Status503ServiceUnavailable)
    : ApiResponse<LivePriceDto>.CreateSuccess(price);

await appLogService.LogAsync(LogType.ActionLog, action, $"symbol={symbol}", response.StatusCode, ct: ct);
return StatusCode(response.StatusCode, response);
```

An action with no validator (`GetSources`) leaves out the `ValidationException` catch.

---

## App logging with `IAppLogService<T>`

This is the only way to log in this app, from controllers, handlers and background jobs alike. It
writes rows to the `app_logs` table through a background queue. Nothing goes to the console (D-25).

### How it works

- **Named after its class**: `IAppLogService<PriceSourcesController>` records which class wrote the
  row.
- **Fills in details on its own**: user ID, tenant ID, IP address, browser, request path, HTTP method
  and correlation ID (an ID that ties together everything one request did). Outside a web request,
  such as in the price timer, these are left empty instead of causing an error.
- **Doesn't slow the request down**: rows go into a queue (`IAppLogQueue`), and a background service
  (`AppLogDrainService`) saves them in batches.
- **Use it instead of `ILogger<T>`** everywhere. Only the queue and its background writer keep
  `ILogger<T>`, because the log can't report its own failure through itself.
- **One copy for the whole app** (a singleton). It holds no state and reads the request details on
  every call, so long-lived classes such as the price timer can take it directly.
- **Every row has a level**: `Information` by default, `Warning` when the caller passes
  `level: LogLevel.Warning`, and always `Error` from `LogErrorAsync`.
- **Lives in its own project**, `src/Aurum.App.Logging/`. The pricing code can use it too, because
  it no longer sits in the Application project, which the pricing code can't use (D-24).

### Which method to call

| When | Method | Example |
|------|--------|---------|
| **Success** | `LogAsync(LogType.ActionLog, action, details, statusCode)` | `appLogService.LogAsync(LogType.ActionLog, action, $"sources={sources.Count}", StatusCodes.Status200OK, ct: ct)` |
| **Validation failed** | `LogAsync(LogType.ActionLog, action, details, 400)` | `appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct)` |
| **Warning** | `LogAsync(logType, action, details, level: LogLevel.Warning)` | `logger.LogAsync(LogType.SystemLog, "MissingTimestamp", $"{Code} returned no usable timestamp; using receipt time for {symbol}.", level: LogLevel.Warning, ct: ct)` |
| **Error** | `LogErrorAsync(action, exception, statusCode)` | `appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None)` |
| **Error in a background job** | `LogErrorAsync(action, exception, details:, logType: LogType.SystemLog)` | `logger.LogErrorAsync(nameof(TryPublishAsync), ex, details: $"Sending {symbol} to live clients failed; the poll carries on.", logType: LogType.SystemLog, ct: ct)` |

In a controller, `action` is `nameof` the action, the same on every row. Elsewhere it is a short fixed
name for the event, such as `BudgetExhausted`. The error row is told apart by its `Level` (`Error`)
and its `ExceptionType`, not by an `"...Error"` suffix.

### What to put in the details

- A readable message, as an interpolated string: `$"symbol={symbol} rows={page.Items.Count}"`.
- For errors, nothing about the exception: `LogErrorAsync` saves the full exception text, inner
  exceptions included, and its type. Pass `details:` only for context the exception doesn't carry,
  such as which source or series failed.

### Which layer logs what

| Layer | Tool | Why |
|-------|------|-----|
| **Controller** | `IAppLogService<T>` | Audit trail: who did what, when, and from where |
| **Background job** | `IAppLogService<T>`, `LogType.SystemLog` | What the price timer and FRED did, searchable next to request rows |
| **Handler** | Nothing by hand; `LoggingBehavior` does it | Success and error for every request |
| **Repository** | Usually nothing | Errors pass up to the handler and controller |

---

## Handlers

Each handler does the work for exactly one command or query.

- Implements MediatR's `IRequestHandler<TRequest, TResponse>`.
- **Every handler, query or command, takes repository interfaces and, if it saves, `IUnitOfWork`.
  Never `AurumDbContext`** (D-34). This includes reads, reading a different kind of entity than the
  one it changes, and bulk updates or deletes. If no repository has the query you need, add a method
  to the repository: its interface and its class, in the Data project.
- The repository's read methods use `AsNoTracking()`, which tells Entity Framework not to watch the
  results for changes, because they'll never be saved back.
- Works with DTOs and input records only. It never sees an entity (D-35). A change to a row is a
  named repository method (`IUserRepository.SetPasswordHashAsync`), not a field set on a loaded entity.
- Every `Handle` method gets a `CancellationToken` from MediatR. Pass it to every async call.
- Returns a DTO.
- No input checking by hand. Write a FluentValidation validator; `ValidationBehavior` runs it.
- No transactions by hand. `TransactionBehavior` wraps commands automatically.
- No logging by hand. `LoggingBehavior` logs success and error automatically.

### Validators

- One per command: `Aurum.App.Application/{Feature}/Validators/{CommandName}Validator.cs`.
- Extends `AbstractValidator<TCommand>`.
- Found automatically at startup, nothing to register.
- Queries usually don't need one.

> **For new code**, write handlers, not services. See `docs/cqrs-guide.md`.

---

## Several writes in one method

A method that writes to the database more than once runs those writes in one transaction, so either
all of them are saved or none are. Without one, each `SaveChangesAsync` and each `ExecuteUpdateAsync`
is saved on its own. A failure halfway then leaves half the change in the database: for example, a
price move with no explanation queued for it, which nothing will ever go back and fix.

- **Command handlers** already get this from `TransactionBehavior`. Don't add another.
- **Everything else** (timers, importers, and the helpers they call) wraps its writes in
  `IUnitOfWork.ExecuteInTransactionAsync`. If a transaction is already open, it joins that one
  instead of starting a second. So a helper can protect its own writes and still be part of a
  caller's larger transaction.
- **One scope for one piece of work.** A transaction belongs to one database context, and each
  scope has its own. So a timer resolves `IUnitOfWork` and every repository from one scope and
  passes them down. A helper that opened its own scope would get its own context and transaction,
  and its writes would be saved even when the caller's roll back. `PricePollingService.PollOnceAsync`
  works this way.
- **One exception, on purpose:** `QuotaHandler` opens its own short scopes. A request it counted
  must stay counted even if the poll that made it fails (D-7).
- **Reads** don't need a transaction. Neither does a method with one write: a single
  `SaveChangesAsync` is already all or nothing.
- **Test it.** Make the last write fail and check that the earlier writes are gone too. Use
  `PostgresFixture.AddRaiseTriggerAsync`, which adds a Postgres trigger that rejects a matching row.
  It also catches `ExecuteUpdateAsync`, which a `SaveChangesInterceptor` (a hook that runs before
  every save) never sees.

Example: `PriceMoveGrouping.AttachAsync` saves a move, its explanation, and the event's `MoveId`.
`Failed_explanation_insert_leaves_no_move` tests it on its own, and
`Failed_poll_leaves_no_event_move_or_waiting_row` tests it inside a whole poll.

---

## Repositories

Repositories are the only way into the database from outside the Data project (D-34). Handlers,
timers, importers and tests all use them.

- Takes `AurumDbContext` as its only constructor parameter.
- Holds every query and write for its kind of data, raw SQL included. SQL that EF can't express,
  such as `PostgresQuotaGovernor`'s statements (D-7) or the `move_embeddings` search (D-33), goes in
  a repository method. It doesn't go in a static helper outside the Data project.
- Bulk updates and deletes (`ExecuteUpdateAsync`, `ExecuteDeleteAsync`) are repository methods too.
- Returns **DTOs from `Aurum.App.DTOs`** and takes input records, never entities (D-35). It copies
  the fields by hand.
- A write it doesn't save itself (`AddRange`) is saved by the caller's `IUnitOfWork`.
- Uses `AsNoTracking()` for reads.
- Each feature gets its own folder: `Repositories/{Feature}/`.
- The interface and the class live in the same folder.
- Complex joins, filtering, sorting and paging happen here.

---

## Setting things up (dependency injection)

"Dependency injection" means classes list what they need in their constructor, and the app hands it to
them at runtime. Here's where each kind of class is set up:

| What | Where | How |
|------|-------|-----|
| **MediatR handlers** | Automatic | Found by `AddMediatR()` scanning the Application project |
| **FluentValidation validators** | Automatic | Found by scanning the Application project |
| **Repositories** | `src/Aurum.App.ServiceRegistration/DataRegistration.cs` | `services.AddScoped<IPriceSourceRepository, PriceSourceRepository>()` |
| **`IUnitOfWork`** | `src/Aurum.App.ServiceRegistration/DataRegistration.cs` (already there) | `services.AddScoped<IUnitOfWork, UnitOfWork>()` |
| **App logging** | `src/Aurum.App.ServiceRegistration/AppLoggingRegistration.cs` (already there) | `services.AddSingleton(typeof(IAppLogService<>), typeof(AppLogService<>))` |

**Everything that isn't found automatically is set up in `Aurum.App.ServiceRegistration`**, in its
area's file, and `Program.cs` calls each area's `AddAurum*` method in order. Only a class that names
something in `Aurum.Api` is registered in `Program.cs` itself (D-39).

---

## The response wrapper: `ApiResponse<T>`

**Location:** `src/Aurum.App.SharedKernel/Common/ApiResponse.cs`

Always return an `ApiResponse<T>`. Never return an anonymous object (`new { ... }`) or a plain string.

| When | What to write |
|------|---------------|
| Success with data | `Ok(ApiResponse<T>.CreateSuccess(data))` |
| Success with only a text to send back | `Ok(ApiResponse<string>.CreateSuccess("Updated successfully"))`. The text goes in `Data`. `CreateSuccess` has no message parameter. |
| Not found | `NotFound(ApiResponse<T>.CreateError(ErrorMessages.ExplanationNotFoundMessage, StatusCodes.Status404NotFound))`. Use the message for the thing that is missing. |
| Bad input a validator can't catch | `BadRequest(ApiResponse<T>.CreateError(UserErrorMessages.WrongCurrentPasswordMessage, StatusCodes.Status400BadRequest))` |
| Input failed a validator | `BadRequest(ApiResponse<T>.CreateValidationError(ex.ToErrors()))`. It sends status 400 and each field's errors in `Errors`. `ToErrors()` is in `Aurum.App.Application/Validation/ValidationErrors.cs`. |
| Server error | `StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<T>.CreateError(ErrorMessages.UnexpectedErrorMessage))` |

---

## Web addresses

Addresses name *things*, and the HTTP method says what to do with them. (This style is called REST.)

| Action | Method | Address pattern | Example |
|--------|--------|-----------------|---------|
| Get all | `GET` | `/api/v1/{things}` | `GET /api/v1/pricesources` |
| Get one | `GET` | `/api/v1/{things}/{id}` | `GET /api/v1/pricesources/goldapi.io` |
| Create | `POST` | `/api/v1/{things}` | `POST /api/v1/alerts` |
| Update | `PUT` | `/api/v1/{things}/{id}` | `PUT /api/v1/pricesources/goldapi.io` |
| Delete | `DELETE` | `/api/v1/{things}/{id}` | `DELETE /api/v1/alerts/42` |
| Things that belong to a thing | `GET` | `/api/v1/{parent}/{id}/{child}` | `GET /api/v1/pricesources/goldapi.io/quota` |

The examples are made up to show the pattern; none of these endpoints exist yet.

**Avoid:**

- Verbs in addresses: ~~`/check`~~, ~~`/getUser`~~, ~~`/createUser`~~
- Capital letters: ~~`/api/v1/PriceSources`~~ (use lowercase)
- `GET` requests that change data. Use `POST` or `PUT` instead.

---

## HTTP status codes

| Status | When | Example |
|--------|------|---------|
| `200 OK` | Worked, with data | `GET` or `PUT` worked |
| `201 Created` | Something new was created | `POST` worked |
| `400 Bad Request` | The input was wrong | A validator failed |
| `401 Unauthorized` | Not signed in | Missing, ended or unknown session token, or a refused sign-in |
| `403 Forbidden` | Signed in, but not allowed | A User calling an Admin-only action |
| `404 Not Found` | The thing doesn't exist | Unknown ID |
| `409 Conflict` | The request clashes with what's stored | A user name already taken, or locking the only active Admin |
| `500 Server Error` | Something unexpected broke | An exception was thrown |

---

## Checklist for every change

### Controller

- [ ] Thin: no business rules, no database access, no calls to outside web services
- [ ] Sends commands and queries through `IMediator`
- [ ] Returns `ApiResponse<T>`: no anonymous objects, no entities
- [ ] Logs with `IAppLogService<T>` on **both** success and error (including endpoints that return
      files, such as PDFs). Exception: security settings actions log failures only.
- [ ] Catches `FluentValidation.ValidationException` on any endpoint whose command or query has a
      validator, and returns 400
- [ ] Rethrows `OperationCanceledException` when `ct.IsCancellationRequested`, before the general catch
- [ ] `LogErrorAsync(..., ct: CancellationToken.None)` in the general catch
- [ ] `CancellationToken ct = default` on every async action
- [ ] Gets everything it needs through its constructor, never by asking
      `HttpContext.RequestServices` for it
- [ ] `[Authorize]` on the class. `[AllowAnonymous]` only on purpose, with
      `EndpointAuthorizationTests`' list of open endpoints updated to match
- [ ] Takes the signed-in user's id, session and role from the claims (`User.UserId()`,
      `User.SessionHash()`), never from the body. `UserId()` throws when the claim is missing, so call
      it inside the `try`; the command's validator rejects an id of 0 or less
- [ ] Never writes a password, a session token or (on sign-in) the user name into a log row. A
      request record or command that holds a password overrides `ToString()`, because a C# record
      prints every property
- [ ] No `async void`: always `async Task`

### Handlers

- [ ] One handler per command or query, implementing `IRequestHandler<TRequest, TResponse>`
- [ ] Returns **DTOs only**, never entities
- [ ] Returns **specific DTO types**, never `object`, `List<object>` or anonymous objects
- [ ] Takes **repository interfaces** and `IUnitOfWork`, **never `AurumDbContext`**, for any read
      or write (D-34). No SQL in the handler
- [ ] Every read the handler needs goes through a repository method that uses `AsNoTracking()`
- [ ] Never names an entity: it gets DTOs from repositories and passes them on (D-35)
- [ ] `CancellationToken` passed to every async call
- [ ] No input checking by hand: use a validator
- [ ] No transactions by hand: `TransactionBehavior` does it
- [ ] No hard-coded strings or IDs: use constants such as `SupportedSymbol.Gold` or
      `GoldApiIoSource.SourceCode`
- [ ] If a command record holds something that can't be turned into JSON (such as a `Stream`), say so
      in a comment

### Validators

- [ ] One validator per command that changes data, in `Aurum.App.Application/{Feature}/Validators/`
- [ ] Extends `AbstractValidator<TCommand>`
- [ ] Covers required fields, length limits and formats
- [ ] Checks `UserId > 0` for commands that need a logged-in user

### Naming

- [ ] Names match the interface: `ICommand<T>` → `...Command`, `IQuery<T>` → `...Query`
- [ ] Queries in `{Feature}/Queries/`, their handlers in `{Feature}/Handlers/Queries/`
- [ ] Commands in `{Feature}/Commands/`, their handlers in `{Feature}/Handlers/Commands/`

### Repository

- [ ] Returns DTOs from `Aurum.App.DTOs` and takes input records, never entities (D-35)
- [ ] Interface and class in `Repositories/{Feature}/`
- [ ] `AsNoTracking()` on reads
- [ ] Bulk operations and raw SQL are added to the repository interface when needed. Nothing outside
      the Data project uses the database context (D-34)

### Tests (required)

- [ ] Controller tests in `Controllers/{ControllerName}Tests.cs`: fake `IMediator`, and test every
      endpoint for success, not found and error
- [ ] One test file per handler, named after it (`Handlers/{HandlerName}Tests.cs`, e.g.
      `GetPriceHistoryQueryHandlerTests.cs`)
- [ ] Command handler tests: success and not found. Check saving only if the handler calls
      `SaveChangesAsync` itself
- [ ] Query handler tests: data returned, nothing returned, and missing ID
- [ ] One test file per validator, named after it (`Validators/{ValidatorName}Tests.cs`, e.g.
      `GetPriceHistoryQueryValidatorTests.cs`): good input passes, each required field fails when
      empty, and boundary values
- [ ] Tests set up and check rows through repositories and `IUnitOfWork`, from
      `PostgresFixture.CreateScope()`. A column no repository returns is checked with
      `PostgresFixture.QueryAsync`. Only tests of a class in the Data project call
      `PostgresFixture.CreateDbContext()` (D-34)
- [ ] `DbContextBoundaryTests` and `EntityBoundaryTests` pass. Neither has a list of exceptions any
      more: a new use fails the test

### Matching the app

- [ ] Every new DTO has a matching TypeScript `interface` in the app's service file
- [ ] Each TypeScript interface has a comment naming the C# class, and noting that field names arrive
      in camelCase (`sourceCode`, not `SourceCode`)
- [ ] No leftover, unused TypeScript interfaces after a refactor

### General

- [ ] Addresses follow the rules above: no verbs, lowercase, the right HTTP method
- [ ] The right status codes
- [ ] DTOs and input records in `Aurum.App.DTOs/{Area}/`, never referring to entities
- [ ] Constants in `Aurum.App.SharedKernel/Constants/`, one class per topic: no hard-coded strings in
      handlers. A constant that belongs to one class stays on it (`GoldApiIoSource.SourceCode`,
      an options class's `SectionName`, `private const` values)
- [ ] New repositories set up in `DataRegistration.cs` (handlers and validators are found automatically)
- [ ] No `async void` anywhere
- [ ] A method outside a command handler that writes more than once runs its writes in
      `IUnitOfWork.ExecuteInTransactionAsync`, with a test that a failed last write saves nothing
- [ ] Timers, importers and other background code outside the Data project never ask the service
      container for `AurumDbContext`. They ask for a repository and `IUnitOfWork`, all from the
      one scope of their piece of work (D-34)

---
