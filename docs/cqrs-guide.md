# Commands and queries with MediatR: developer guide

## Overview

This project keeps requests that **read** data (queries) apart from requests that **change** data
(commands). The pattern is called CQRS (command query responsibility segregation). A library called
MediatR takes each command or query and passes it to the one class that handles it, called its
handler. Every new endpoint should follow this pattern.

Examples in this guide use a made-up `PriceSources` feature, so they can show a command as well as a
query. None of these files exist, and the names are illustrative. The real features are
`src/Aurum.App.Application/Prices/` (four queries) and `Macro/` (one query), and since D-31
`Sessions/` (sign-in and sign-out) and `Users/` (six commands and two queries). `Users/` is the real
example to read for commands: `SetUserStatusCommand`, its validator, its handler with a repository,
and `UsersController`. Terms used here (controller, DTO, entity, repository) are
explained at the top of `docs/best-practices-api.md`.

### What happens to a request

```
Controller → IMediator.Send() → LoggingBehavior → ValidationBehavior → TransactionBehavior* → Handler
                                                                         (* commands only)
```

Each "behavior" is a step every request passes through before its handler:

- **LoggingBehavior**: writes one row per request to the `app_logs` table (through
  `IAppLogService`). A request slower than 500 milliseconds gets its row at the `Warning` level.
- **ValidationBehavior**: runs the FluentValidation rules for the request, and throws a
  `ValidationException` if any fail.
- **TransactionBehavior**: for commands only, runs the handler inside a database transaction (all its
  changes are saved, or none are), using `IUnitOfWork.ExecuteInTransactionAsync()`. Queries skip it.

**Whether a request gets a transaction depends only on its interface.** `TransactionBehavior` checks
whether the record implements `ICommand<T>`, or `ICommand` for a command that returns nothing. It
doesn't look at the HTTP method or the name. A record
that implements MediatR's plain `IRequest<T>` gets no transaction and looks the same everywhere else.
That's why the naming rule (rule 6 below) blocks a merge, and isn't only a style preference.

---

## Folders

For the `PriceSources` feature:

```
Aurum.App.Application/
  PriceSources/
    Commands/
      SetPriceSourceEnabledCommand.cs
      SetPriceSourcePriorityCommand.cs
    Queries/
      GetPriceSourcesQuery.cs
      GetPriceSourceByCodeQuery.cs
    Handlers/
      Commands/
        SetPriceSourceEnabledCommandHandler.cs
        SetPriceSourcePriorityCommandHandler.cs
      Queries/
        GetPriceSourcesQueryHandler.cs
        GetPriceSourceByCodeQueryHandler.cs
    Validators/
      SetPriceSourceEnabledCommandValidator.cs
      SetPriceSourcePriorityCommandValidator.cs

Aurum.App.DTOs/
  Prices/
    PriceSourceDto.cs        ← shared by the repository, the handler and the controller (D-35)
```

There's no `Services/` folder. Handlers replace services for all new work.

---

## Step by step: adding an endpoint

### 1. Decide: command or query?

| If the endpoint... | Use |
|---|---|
| Reads data (`GET`) | `IQuery<TResponse>` |
| Creates, updates or deletes data (`POST`, `PUT`, `DELETE`) | `ICommand<TResponse>` |

Commands run inside a database transaction automatically. Queries don't.

### 2. Write the request

**Query**: `Queries/GetPriceSourceByCodeQuery.cs`

```csharp
using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.PriceSources.DTOs;

namespace Aurum.App.Application.PriceSources.Queries;

public record GetPriceSourceByCodeQuery(string SourceCode) : IQuery<PriceSourceDto?>;
```

**Command**: `Commands/SetPriceSourceEnabledCommand.cs`

```csharp
using Aurum.App.Application.Common.CQRS;
using Aurum.App.Application.PriceSources.DTOs;

namespace Aurum.App.Application.PriceSources.Commands;

public record SetPriceSourceEnabledCommand(string SourceCode, bool Enabled) : ICommand<PriceSourceDto>;
```

**Rules:**

- Use `record` types. They can't be changed after they're created, and two with the same values count
  as equal, with no extra code.
- A lookup for one item returns a type that can be empty (`PriceSourceDto?`), for when nothing is found.
- Queries that return pages of results return `CursorPage<T>`. See "Queries that return pages" below.
- Commands return whatever the result is (`PriceSourceDto`, `bool`, and so on).

### 3. Write the handler

**Query handler**: `Handlers/Queries/GetPriceSourceByCodeQueryHandler.cs`

```csharp
using Aurum.App.Application.PriceSources.Queries;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using MediatR;

namespace Aurum.App.Application.PriceSources.Handlers.Queries;

// A repository, never AurumDbContext, even for a read (D-34).
public class GetPriceSourceByCodeQueryHandler(IPriceSourceRepository repository)
    : IRequestHandler<GetPriceSourceByCodeQuery, PriceSourceDto?>
{
    // The repository reads with AsNoTracking() and copies the row into the DTO by hand, in the
    // Data project. The handler never sees the entity (D-35).
    public Task<PriceSourceDto?> Handle(GetPriceSourceByCodeQuery request, CancellationToken cancellationToken) =>
        repository.FindByCodeAsync(request.SourceCode, cancellationToken);
}
```

**Command handler**: `Handlers/Commands/SetPriceSourceEnabledCommandHandler.cs`

```csharp
using Aurum.App.Application.PriceSources.Commands;
using Aurum.App.DTOs.Prices;
using Aurum.App.Infrastructure.Data.Repositories.Prices;
using MediatR;

namespace Aurum.App.Application.PriceSources.Handlers.Commands;

public class SetPriceSourceEnabledCommandHandler(IPriceSourceRepository repository)
    : IRequestHandler<SetPriceSourceEnabledCommand, PriceSourceDto?>
{
    public async Task<PriceSourceDto?> Handle(SetPriceSourceEnabledCommand request, CancellationToken cancellationToken)
    {
        // A named write, not a field set on a loaded entity (D-35). It runs inside the transaction
        // TransactionBehavior opened, so it commits or rolls back with the rest of the command.
        var changed = await repository.SetEnabledAsync(request.SourceCode, request.Enabled, cancellationToken);

        return changed ? await repository.FindByCodeAsync(request.SourceCode, cancellationToken) : null;
    }
}
```

`FindByCodeAsync` returns a DTO, or nothing. `SetEnabledAsync` is an `ExecuteUpdateAsync` in the
repository, which also sets `UpdatedAt` itself, as `IUserRepository.SetPasswordHashAsync` does.
`PriceSourceDto`'s fields, both repository methods and the `IsEnabled` column are made up for the
example. The real `price_sources` table has no `IsEnabled` column: item 8 deleted it, because the
settings file alone decides which services are switched on (D-20).

**Handler rules:**

- Every handler, query or command, uses repositories, never `AurumDbContext` (D-34, rule 9 below).
- A handler never sees an entity. Repositories return DTOs and take input records (D-35).
- A change to a row is a named repository method, never a field set on a loaded entity.
- A repository method that only reads uses `AsNoTracking()`.
- Always pass `cancellationToken` to async calls.
- The handler holds the business rules, not the controller.

### 4. Add a validator (commands only)

`Validators/SetPriceSourceEnabledCommandValidator.cs`

```csharp
using Aurum.App.Application.PriceSources.Commands;
using FluentValidation;

namespace Aurum.App.Application.PriceSources.Validators;

public class SetPriceSourceEnabledCommandValidator : AbstractValidator<SetPriceSourceEnabledCommand>
{
    public SetPriceSourceEnabledCommandValidator()
    {
        RuleFor(x => x.SourceCode)
            .NotEmpty().WithMessage("Source code is required")
            .MaximumLength(50).WithMessage("Source code must not exceed 50 characters");
    }
}
```

Validators are found automatically when the app starts, so there's nothing to register.
`ValidationBehavior` runs them before the handler.

### 5. Write the controller

If you ever find an older controller that calls a service, this is the change. (There are no services
in this repository today.)

**Before: calls a service**

```csharp
public class PriceSourcesController : ControllerBase
{
    private readonly IPriceSourceService _priceSourceService;
    private readonly IAppLogService<PriceSourcesController> _appLogService;

    [HttpGet("{sourceCode}")]
    public async Task<IActionResult> GetByCode(string sourceCode, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _priceSourceService.GetByCodeAsync(sourceCode, cancellationToken);
            if (result == null) return NotFound(...);
            return Ok(result);
        }
        catch (Exception ex)
        {
            await _appLogService.LogErrorAsync(...);
            return StatusCode(500, ...);
        }
    }
}
```

**After: sends a query through MediatR, and wraps every answer in `ApiResponse<T>`**

This follows `PricesController` and `PriceEventsController`. `GetPriceSourceByCodeQuery` and
`PriceSourceDto` are made up for the example.

```csharp
// src/Aurum.Api/Controllers/PriceSourcesController.cs (illustrative; not built yet)

[ApiController]
[Authorize]                       // a caller without a session token gets 401 (D-31)
[Route("api/v1/pricesources")]
[Produces("application/json")]
public sealed class PriceSourcesController(
    IMediator mediator,
    IAppLogService<PriceSourcesController> appLogService)
    : ControllerBase
{
    [HttpGet("{sourceCode}")]
    public async Task<ActionResult<ApiResponse<PriceSourceDto>>> GetByCode(
        string sourceCode, CancellationToken ct = default)
    {
        const string action = nameof(GetByCode);

        try
        {
            var source = await mediator.Send(new GetPriceSourceByCodeQuery(sourceCode), ct);

            // Not there: still an ApiResponse, sent with its own status
            var response = source is null
                ? ApiResponse<PriceSourceDto>.CreateError(ErrorMessages.NotFoundMessage, StatusCodes.Status404NotFound)
                : ApiResponse<PriceSourceDto>.CreateSuccess(source);

            await appLogService.LogAsync(LogType.ActionLog, action, $"source={sourceCode}", response.StatusCode, ct: ct);
            return StatusCode(response.StatusCode, response);
        }
        // A validator failed: 400, with the reasons grouped by field
        catch (ValidationException ex)
        {
            await appLogService.LogAsync(LogType.ActionLog, action, ex.Message, StatusCodes.Status400BadRequest, ct: ct);
            return BadRequest(ApiResponse<PriceSourceDto>.CreateValidationError(ex.ToErrors()));
        }
        // The caller hung up; nobody reads a reply, and it is not a server fault.
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                ApiResponse<PriceSourceDto>.CreateError(ErrorMessages.UnexpectedErrorMessage));
        }
    }
}
```

`ErrorMessages.NotFoundMessage` doesn't exist yet; add it to `SharedKernel/Constants/ErrorMessages.cs`
with the first action that needs it.

**Controller rules:**

- `sealed`, with a primary constructor taking `IMediator` and `IAppLogService<TController>`.
- `IAppLogService<TController>` logs success and error in every action (rule 4), all under
  `const string action = nameof(...)`.
- Catch `FluentValidation.ValidationException` on any endpoint whose command or query has a
  validator, and return 400.
- Rethrow `OperationCanceledException` when the caller cancelled; log the general error with
  `CancellationToken.None` so the row is written even after the caller has gone.
- Remove any input checking by hand that a validator now covers.
- Keep controllers thin: no business rules, only passing the request on and dealing with the web side.

**Check first whether the action changes security settings.** If it does, it logs **failures only**.
Don't add a success row. No test checks this yet, so it is up to review.

### 6. Nothing to register

MediatR finds every handler, and FluentValidation finds every validator, in the `Aurum.App.Application`
project. Create the files and they work.

---

## Special cases

### Calling an outside service and writing to the database

**The transaction is already open when a command handler starts.** `TransactionBehavior` begins it
before calling the handler and commits it after the handler returns. So any call to an outside web
service inside a command handler happens while a database transaction is open.

Put the outside call **before** the database writes. A service that's slow to answer then holds the
transaction open without also holding any rows locked by writes:

```csharp
public async Task<PriceSourceDto> Handle(RefreshPriceSourceCommand request, CancellationToken cancellationToken)
{
    // 1. Call the outside service first. The transaction is open, but nothing is written yet.
    var status = await _providerClient.GetAccountStatusAsync(request.SourceCode, cancellationToken);

    // 2. Then change the database. TransactionBehavior saves and commits after the handler returns.
    var entity = await _repository.GetByCodeAsync(request.SourceCode, cancellationToken);
    entity!.LastSuccessAt = status.CheckedAt;

    return new PriceSourceDto(entity.Code, entity.LastSuccessAt, entity.LastFailureAt);
}
```

`RefreshPriceSourceCommand` and `_providerClient` are made up for the example.

**If database retries are ever switched on, this changes.** `UnitOfWork` runs the transaction inside
Entity Framework's retry wrapper (its "execution strategy"). Today that wrapper doesn't retry, because
`DataRegistration.cs` doesn't switch retries on (`EnableRetryOnFailure`). If someone switches them on, a failed
commit would re-run the *whole handler*, outside call included. Against a service with a small monthly
request allowance, that's requests spent twice.

### Work that only goes into a queue

If a command only puts work into a queue for later (the way app logs are queued), `TransactionBehavior`
still wraps it. The transaction is opened and committed with nothing in it. That's harmless, just a
little wasted work.

### Queries that return pages

Lists page with a cursor, not a page number. A cursor is a bookmark: the time and `Id` of the last
row the caller saw. The next page starts right after it. Page numbers repeat or skip rows when new
rows arrive between two requests, which is why D-20 in `ops/decisions/decisions.md` turned them down.

```csharp
public sealed record GetPriceHistoryQuery(
    string Symbol,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int? Limit,
    string? Cursor) : IQuery<CursorPage<PriceTickDto>>;
```

In the handler, pass `Limit` through `PaginationHelper.ClampPageSize()`. It gives 50 rows when the
caller sends nothing and never more than 500. Read one row more than that to find out whether
another page exists. If it does, `NextCursor` is the last row of the page being returned, turned
into a `Cursor` and encoded. On the last page it is null. `GetPriceHistoryQueryHandler` is the example to copy.
`CursorPage<T>` and `Cursor` are in `src/Aurum.App.SharedKernel/Common/CursorPage.cs`.

### Exception: a controller calling an outside-system client directly

> **Don't use this exception in Aurum.** `docs/best-practices-api.md` says a controller must never go
> around MediatR to reach Infrastructure code, and that rule wins. This section came from the application
> these guides were first written for.

As originally written, a controller could use an Infrastructure client directly when all of these
were true:

- The client is in an `Aurum.App.Infrastructure.*` project and wraps an outside system (an AI model,
  file storage, email, text messages, another company's API).
- The controller action only passes the request straight through to that client, with no business rules
  that would belong in a handler.
- The client is still received through the constructor (not looked up by hand), and every other
  controller rule is met: the four attributes, `IAppLogService<T>` for success and error, a
  `CancellationToken`, and `try`/`catch` returning safe error messages.

It stops applying as soon as logic gathers around the call: checking beyond basic shape, saving to the
database, coordinating several kinds of entity, or business rules. Then move it into a command and
handler, and send it through `IMediator` like any other feature.

---

## Rules that block a merge

These are checked in code review. Breaking one blocks the merge.

### 1. Handlers never return entities

Handlers return **DTOs only**, never Entity Framework entities. An entity shows the caller how the
database is laid out, and ties the controller to it.

```csharp
// ❌ BAD: returns an entity
public record SetPriceSourceEnabledCommand(...) : ICommand<PriceSource>;

// ✅ GOOD: returns a DTO
public record SetPriceSourceEnabledCommand(...) : ICommand<PriceSourceDto>;
```

Since D-35 a handler can't get an entity at all: repositories return DTOs.

### 2. Every async controller action takes a CancellationToken

Every async action must have `CancellationToken ct = default`, and pass it on to `mediator.Send()`,
`appLogService.LogAsync()`, and every other async call. That way, if the caller gives up, the work
stops too. The one exception is `LogErrorAsync` in the general catch, which takes
`CancellationToken.None` so the error row is still written.

```csharp
// ❌ BAD: no CancellationToken
public async Task<ActionResult<ApiResponse<PriceSourceDto>>> GetByCode(string sourceCode) { ... }

// ✅ GOOD
public async Task<ActionResult<ApiResponse<PriceSourceDto>>> GetByCode(
    string sourceCode, CancellationToken ct = default) { ... }
```

### 3. Get dependencies through the constructor, never by looking them up

Never fetch a dependency with `HttpContext.RequestServices.GetRequiredService<T>()`. Always take it in
the constructor. Looking it up hides what the class needs, and stops tests from swapping in fakes.

```csharp
// ❌ BAD: looked up by hand
var feed = HttpContext.RequestServices.GetRequiredService<IPriceFeed>();

// ✅ GOOD: taken in the primary constructor
public sealed class PriceSourcesController(
    IMediator mediator,
    IAppLogService<PriceSourcesController> appLogService)
    : ControllerBase { ... }
```

### 4. Every controller action logs success and error

Use `IAppLogService<T>`, never `ILogger<T>`. Every action needs:

- **Success:** `appLogService.LogAsync(LogType.ActionLog, action, details, statusCode, ct: ct)`
- **Error:** `appLogService.LogErrorAsync(action, ex, ct: CancellationToken.None)`

`action` is `const string action = nameof(ActionName);`, the same on every row the action writes.

That includes actions that return files (PDFs, downloads): log before returning `File()`.

**Exception:** actions that change security settings log failures only (see `docs/best-practices-api.md`).

### 5. Every answer uses `ApiResponse<T>`

Never return an anonymous object (`new { ... }`) or an entity. Always use
`ApiResponse<T>.CreateSuccess(dto)` or `ApiResponse<T>.CreateError(message, code)`.

### 6. Names match the interface

If a record implements `ICommand<T>`, its name ends in `Command`. If it implements `IQuery<T>`, its
name ends in `Query`. A check that doesn't change anything is a **query**, even if it's called with
`POST`.

```csharp
// ❌ BAD: called a Command, but it's a query
public record CheckPriceSourceHealthCommand(...) : IQuery<PriceSourceHealthDto?>;

// ✅ GOOD: name matches the interface
public record CheckPriceSourceHealthQuery(...) : IQuery<PriceSourceHealthDto?>;
```

Put queries in `{Feature}/Queries/` and their handlers in `{Feature}/Handlers/Queries/`.

### 7. No anonymous objects in results

Commands and queries return **named DTOs**, never `object`, `List<object>` or anonymous objects.
Anonymous objects have no fixed shape the compiler can check, so they break silently when a field is
renamed.

```csharp
// ❌ BAD: anonymous object, nothing checks its shape
public record GetPriceSourcesQuery(...) : IQuery<List<object>>;
// handler returns: new { sourceCode = ..., lastSuccessAt = ... }

// ✅ GOOD: a named DTO
public record GetPriceSourcesQuery(...) : IQuery<List<PriceSourceDto>>;
```

### 8. Use constants for fixed strings and IDs

Never write literal strings like `"goldapi.io"` or `"XAUUSD"` in handler code. Use the constants:

```csharp
// ❌ BAD: typed-in strings
tick.SourceCode = "goldapi.io";
tick.Symbol = "XAUUSD";

// ✅ GOOD: named constants
tick.SourceCode = GoldApiIoSource.SourceCode;
tick.Symbol = SupportedSymbol.Gold;
```

Constants live in `Aurum.App.SharedKernel/Constants/`, one class per topic (`SupportedSymbol`,
`ErrorMessages`, `PriceEventDirection`, `FredConstants`, `BlsConstants`, `AppLogColumnLengths`).
SharedKernel is referenced by every layer, so a constant there is visible from a handler, a
controller and the pricing code without crossing a layer boundary. If no class fits, add one there.

The exception is a constant that belongs to one class: it stays on that class. That covers a price
source's code (`GoldApiIoSource.SourceCode`), an options class's configuration section
(`PricePollingOptions.SectionName`), `FredSeries.Provider`, and `private const` values such as
`PostgresQuotaGovernor`'s SQL. Moving them would separate a name from the thing it names.

### 9. Only the Data project uses `AurumDbContext`

Every handler takes **repository interfaces** (`IPriceSourceRepository`) and, if it saves,
`IUnitOfWork`. Never `AurumDbContext` (D-34). That holds for queries as well as commands, and for
reads of another kind of entity, bulk updates and raw SQL. If the repository is missing something,
**add it to the interface and the class** in `Aurum.App.Infrastructure.Data` instead of reaching
for the database context.

```csharp
// ❌ BAD: database context in a handler, even one that only reads
public class GetPriceSourceByCodeQueryHandler(AurumDbContext context) { ... }

// ❌ BAD: raw SQL in the Application project
internal static class PriceSourceSql { public static Task<int> TouchAsync(AurumDbContext db, ...) ... }

// ✅ GOOD: repository interface; the query or SQL lives in the repository's class
public class GetPriceSourceByCodeQueryHandler(IPriceSourceRepository repository) { ... }
```

The same rule covers Pricing, AI, Auth, Logging and the tests. The only exceptions are the line in
`DataRegistration.cs` that registers the context, and tests of Data-project classes. `DbContextBoundaryTests`
fails when anything else names the context in code.

**No entity leaves the Data project either** (D-35). A repository returns a DTO from
`Aurum.App.DTOs` and takes an input record (`NewPriceTick`, `NewUser`). `EntityBoundaryTests` fails
when a file outside the Data project names the entities' namespace.

```csharp
// ❌ BAD: an entity outside the Data project, changed by setting a field
var source = await repository.GetByCodeAsync(code, ct);
source.IsEnabled = false;

// ✅ GOOD: a named write; reads come back as DTOs
await repository.SetEnabledAsync(code, false, ct);
```

### 10. Say so when a command holds something that can't be turned into JSON

If a command record holds something that can't be turned into JSON, such as a `Stream`, add a comment
explaining why. Pipeline steps like logging may try to turn the request into JSON.

```csharp
/// <summary>
/// Note: Csv is a Stream on purpose, so a large price history file is read as it arrives
/// instead of being loaded into memory first. It can't be turned into JSON.
/// </summary>
public record ImportPriceHistoryCommand(
    Stream Csv,
    string FileName,
    int UserId
) : ICommand<ImportResultDto>;
```

(A made-up example: there's no import feature.)

### 11. Take who the user is from the claims, never from the request

By the time an action runs, sign-in has already been checked: `[Authorize]` turns away a caller with
no valid session token (401) before the action starts (D-31). The handler that checked the token
attached claims to the request: the user's id, their role and their session (as a hash, never the
token). Read them with the helpers in `src/Aurum.Api/Auth/SessionClaims.cs`, and put them in the
command yourself. Never let the caller send them in the body, where they could write anyone's id.

```csharp
// src/Aurum.Api/Controllers/UsersController.cs — a real example
var command = new ChangeOwnPasswordCommand(
    User.UserId(),          // from the claims; throws if missing, so call it inside the try
    User.SessionHash(),     // the session to keep signed in
    request.CurrentPassword,
    request.NewPassword);
```

The request body is its own small record holding only what the caller may choose
(`ChangeOwnPasswordRequest`). The command's validator rejects an id of 0 or less. An Admin-only action
adds `[Authorize(Policy = AuthConstants.AdminPolicy)]`. When the answer depends on stored data, such
as "anyone may register while there are no users", the handler decides, and the controller passes the
caller's role in from the claims.

### 11a. A command that holds a password hides it from `ToString()`

A C# record's `ToString()` prints every property. Anything that logs or prints a request would then
write the password. Every command and request record that holds a password or a token overrides it:

```csharp
public sealed record SignInCommand(string UserName, string Password) : ICommand<SessionDto?>
{
    // A record prints every property; this keeps the password out of anything that prints the command.
    public override string ToString() => $"{nameof(SignInCommand)} {{ UserName = {UserName} }}";
}
```

Its validator uses fixed messages only. A message with `{PropertyValue}` would copy the password
into the 400 reply and, through the logged exception, into `app_logs`. `TokenNeverLoggedTests`
fails if either slips.

### 11b. A refusal is a result, not an exception

A command that can be refused for a business reason (wrong password, name taken, last active Admin)
returns a result saying so (`SessionDto?`, `UserCommandOutcome`) and the controller maps it to a status
code. Throwing would roll back the transaction, and the sign-in command must still save the failure
count when it refuses.

### 12. Every new DTO gets a matching TypeScript type in the app

When you add a DTO, add a TypeScript `interface` for it in the app's matching service file. Add a
comment naming the C# class, and noting that field names arrive in camelCase (`sourceCode`, not
`SourceCode`), because that's what ASP.NET Core sends by default.

```typescript
/**
 * Matches Aurum.App.Application.PriceSources.DTOs.PriceSourceDto
 * Field names are camelCase (ASP.NET Core default).
 */
export interface PriceSourceDto {
  sourceCode: string;
  lastSuccessAt: string | null;
  lastFailureAt: string | null;
}
```

### 13. Every command has a validator

Every command that changes data (`ICommand<T>`) needs a validator in
`Aurum.App.Application/{Feature}/Validators/`. They're found automatically. At a minimum, check
required fields and who the user is.

```csharp
// Aurum.App.Application/PriceSources/Validators/SetPriceSourcePriorityCommandValidator.cs
public class SetPriceSourcePriorityCommandValidator : AbstractValidator<SetPriceSourcePriorityCommand>
{
    public SetPriceSourcePriorityCommandValidator()
    {
        RuleFor(x => x.SourceCode).NotEmpty().WithMessage("Source code is required");
        RuleFor(x => x.Priority).GreaterThan(0).WithMessage("Priority must be 1 or more");
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("Valid user ID is required");
    }
}
```

---

## Tests (required)

**Every feature needs tests for its controller, its handlers and its validators.** All three.

**Where the test files go:**

One test file per class, named after the class it tests:

- `Controllers/{ControllerName}Tests.cs` — e.g. `PricesControllerTests.cs`
- `Handlers/{HandlerName}Tests.cs` — e.g. `GetPriceHistoryQueryHandlerTests.cs`
- `Validators/{ValidatorName}Tests.cs` — e.g. `GetPriceHistoryQueryValidatorTests.cs`

The examples below use Moq, a library for making fake versions of interfaces.

### Controller tests

Fake `IMediator`. Never fake services directly. This follows `PricesControllerTests`.

```csharp
private readonly Mock<IMediator> _mediator = new();
private readonly Mock<IAppLogService<PriceSourcesController>> _appLog = new();

private PriceSourcesController CreateController() =>
    new(_mediator.Object, _appLog.Object)
    {
        ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
    };

// Actions return ActionResult<ApiResponse<T>>; the ObjectResult is in .Result
private static (int? StatusCode, ApiResponse<T> Body) Unwrap<T>(ActionResult<ApiResponse<T>> result)
{
    var objectResult = Assert.IsAssignableFrom<ObjectResult>(result.Result);
    return (objectResult.StatusCode, Assert.IsType<ApiResponse<T>>(objectResult.Value));
}

[Fact]
public async Task GetByCode_WithKnownCode_Returns200AndLogsSuccess()
{
    var dto = new PriceSourceDto("goldapi.io", LastSuccessAt: null, LastFailureAt: null);
    _mediator.Setup(m => m.Send(It.IsAny<GetPriceSourceByCodeQuery>(), It.IsAny<CancellationToken>()))
        .ReturnsAsync(dto);

    var (status, body) = Unwrap(await CreateController().GetByCode("goldapi.io", CancellationToken.None));

    Assert.Equal(200, status);
    Assert.Same(dto, body.Data);
    _appLog.Verify(
        l => l.LogAsync(LogType.ActionLog, nameof(PriceSourcesController.GetByCode), It.IsAny<string?>(), 200,
            It.IsAny<long?>(), LogLevel.Information, It.IsAny<CancellationToken>()),
        Times.Once);
}
```

A controller test of an action that reads claims builds them on the `HttpContext`, as
`UsersControllerTests` does. These tests call the action directly, past the sign-in check, so a
reflection test pins which actions carry `[AllowAnonymous]` or the Admin policy:

```csharp
private static ClaimsPrincipal SignedIn(string role = UserRoles.User) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, "7"),
        new Claim(ClaimTypes.Role, role),
        new Claim(SessionAuthenticationHandler.SessionHashClaim, new string('a', 64)),
    ],
    SessionAuthenticationHandler.SchemeName));   // an authentication type makes IsAuthenticated true

ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = SignedIn() } };
```

### Handler tests (required)

**Command handlers:** fake `IUnitOfWork` and the repository. Test success (the change is made), not
found (returns false or empty), and check whether saving was called.

**Query handlers:** a handler that only reads memory fakes what it reads (`GetLivePriceQueryHandlerTests`).
A handler that reads the database runs against the real Postgres test collection
(`GetPriceHistoryQueryHandlerTests`). Never use an in-memory database: it has no hypertables and no
Postgres locking, so it would prove nothing. Test that data comes back, that an empty result comes back
empty, and that a missing ID returns nothing.

**Set up and check rows through repositories and `IUnitOfWork`, not `AurumDbContext`** (D-34).
`PostgresFixture.CreateScope()` gives a scope with every repository and `IUnitOfWork`, as the app
has. To check a column no repository returns, such as `UpdatedAt`, use `PostgresFixture.QueryAsync`
with SQL. Only tests of a class in the Data project, such as `UserRepositoryTests`, may call
`PostgresFixture.CreateDbContext()`, and then only to build the class under test.

```csharp
[Fact]
public async Task Handle_WithExistingSource_ReturnsTrue()
{
    _mockRepository.Setup(r => r.DeleteAsync("goldapi.io", It.IsAny<CancellationToken>())).ReturnsAsync(true);

    var result = await _handler.Handle(new DeletePriceSourceCommand("goldapi.io"), CancellationToken.None);

    Assert.True(result);
    _mockRepository.Verify(r => r.DeleteAsync("goldapi.io", It.IsAny<CancellationToken>()), Times.Once);
}

[Fact]
public async Task Handle_WithUnknownSource_ReturnsFalse()
{
    _mockRepository.Setup(r => r.DeleteAsync("nope", It.IsAny<CancellationToken>())).ReturnsAsync(false);

    var result = await _handler.Handle(new DeletePriceSourceCommand("nope"), CancellationToken.None);

    Assert.False(result);
}
```

### Validator tests (required)

Create the validator directly, no fakes needed. Test that good input passes, that each required field
fails when empty, and the edge values (exactly the maximum length, and one over).

```csharp
[Fact]
public async Task Validate_WithValidData_IsValid()
{
    var validator = new SetPriceSourceEnabledCommandValidator();
    var command = new SetPriceSourceEnabledCommand("goldapi.io", Enabled: true);

    var result = await validator.ValidateAsync(command);
    Assert.True(result.IsValid);
}

[Fact]
public async Task Validate_EmptySourceCode_HasError()
{
    var validator = new SetPriceSourceEnabledCommandValidator();
    var command = new SetPriceSourceEnabledCommand("", Enabled: true);

    var result = await validator.ValidateAsync(command);

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, e => e.PropertyName.Contains("SourceCode"));
}

[Fact]
public async Task Validate_SourceCodeOneOverMaxLength_HasError()
{
    var validator = new SetPriceSourceEnabledCommandValidator();
    var command = new SetPriceSourceEnabledCommand(new string('a', 51), Enabled: true);

    var result = await validator.ValidateAsync(command);
    Assert.False(result.IsValid);
}
```

---

## Files to look at

| File | What it is |
|---|---|
| `src/Aurum.App.Application/Common/CQRS/ICommand.cs` | The interface that marks a command |
| `src/Aurum.App.Application/Common/CQRS/IQuery.cs` | The interface that marks a query |
| `src/Aurum.App.Application/Common/Behaviors/LoggingBehavior.cs` | The logging step |
| `src/Aurum.App.Application/Common/Behaviors/ValidationBehavior.cs` | The validation step |
| `src/Aurum.App.Application/Common/Behaviors/TransactionBehavior.cs` | The transaction step |
| `src/Aurum.App.Infrastructure.Data/Repositories/IUnitOfWork.cs` | Saving, and running work in one transaction |
| `src/Aurum.Api.Tests/Common/DbContextBoundaryTests.cs` | Fails when code outside the Data project uses `AurumDbContext` (D-34) |
| `src/Aurum.Api.Tests/Common/EntityBoundaryTests.cs` | Fails when code outside the Data project names an entity (D-35) |
| `src/Aurum.App.DTOs/` | Every DTO and input record, by area (D-35) |
| `src/Aurum.App.SharedKernel/Common/CursorPage.cs` | `CursorPage<T>` and `Cursor`, for lists that come back one page at a time |
| `src/Aurum.App.SharedKernel/Common/Pagination.cs` | `PaginationHelper.ClampPageSize`, which keeps a page size between 1 and 500 |
| `src/Aurum.App.Logging/` | App logging, in its own project (D-24). It's not a command/query feature. Every controller uses it. |
| `src/Aurum.App.ServiceRegistration/CqrsRegistration.cs` | Where MediatR, FluentValidation and the pipeline steps are set up (D-39) |
| `src/Aurum.Api/Program.cs` | Calls the `AddAurum*` registrations in order, and sets up sign-in (`AddSessionAuthentication`) |
| `src/Aurum.App.Application/Sessions/`, `Users/` | The features with commands: sign-in, sign-out, sign out everyone, register, first-login setup, profiles, passwords and status (D-31, D-38, D-44) |
| `src/Aurum.Api/Auth/SessionClaims.cs` | Reading the signed-in user's id and session in a controller |
| `docs/code-overview.md`, section 13 | How sign-in works, and why the commands lock rows first |
