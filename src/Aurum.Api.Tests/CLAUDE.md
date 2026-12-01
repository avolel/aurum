# Tests

Tests run against a **real Postgres and a real Redis** via Testcontainers, not an in-memory or SQLite
provider — hypertables and vector columns behave differently enough that a mock would validate
nothing. One of each per collection (`PostgresCollection` carries both `PostgresFixture` and
`RedisFixture`), migrated once; tests share the database and clean up their own rows in
`InitializeAsync`. Tests that use Redis connect with `allowAdmin=true` and `FLUSHDB` first.

`InternalsVisibleTo` is set on `Infrastructure.Data`, `Infrastructure.Pricing`, `Infrastructure.AI`,
`Infrastructure.Auth` and `Aurum.Api` so tests reach internal seams — `PostgresQuotaGovernor.ResolvePeriod`,
`SourceCircuit`, `SourceCircuitStore`'s constructor and `For()` (the class itself is public),
`FailoverPriceFeed`, `Program.AddPriceSource<T>`, `Program.AddSessionAuthentication`,
`RedisSessionStore`, `PasswordService` — without widening any public surface.

**Every endpoint but sign-in, register, health and the OpenAPI document requires sign-in (D-31).** A
test of a protected endpoint through `AurumApiFactory` uses `CreateSignedInClientAsync()`, which puts a
session straight into the store (the handler reads only Redis, so no `users` row is needed). A test
about signing in goes through `POST /api/v1/sessions` instead.

Several tests pin a decision rather than find a bug — `Transport_failure_still_spends_the_lease` is
the executable form of "no refunds". Deleting one because it "tests nothing" removes the guard.

Concurrency tests give each caller its own `DbContext` — it is not thread-safe, and the concurrency
under test is between database transactions. A concurrency test that passes on the first try should
be checked for whether it is actually racing before it is believed.

## What every feature's tests must cover

Framework: xUnit + Moq. **Every new CQRS feature needs controller, handler and validator test
files.** One test file per class, named after the class: `Controllers/{ControllerName}Tests.cs`,
`Handlers/{HandlerName}Tests.cs`, `Validators/{ValidatorName}Tests.cs` (e.g.
`GetPriceHistoryQueryHandlerTests.cs`, `GetPriceHistoryQueryValidatorTests.cs`).
Methods: `{MethodName}_{Scenario}_{ExpectedResult}` (e.g. `Handle_WithValidId_ReturnsDto`).

- **Controllers:** mock `IMediator` and `IAppLogService<TController>`, never services. Set
  `ControllerContext` with `HttpContext` and claims for auth tests. Arrange/Act/Assert.

  | Endpoint | Required tests |
  |---|---|
  | GET by ID | 200 valid ID, 404 invalid ID, 500 on exception |
  | GET list | 200 with data, 200 empty list, 500 on exception |
  | POST | 200/201 valid input, 400 invalid input, 500 on exception |
  | PUT | 200 valid update, 404 not found, 500 on exception |
  | DELETE | 200 valid ID, 404 not found, 500 on exception |

  Moq: `_mockMediator.Setup(m => m.Send(It.IsAny<TQuery>(), It.IsAny<CancellationToken>()))` with
  `.ReturnsAsync(value)`, `.ReturnsAsync((T?)null)` or `.ThrowsAsync(new Exception(...))`;
  `_mockMediator.Verify(..., Times.Once)`.
- **Command handlers:** mock `IUnitOfWork` and the feature's repository. Test success (entity saved,
  correct return), not found (false/null), and that `SaveChangesAsync` is called.
- **Query handlers:** ones that read only memory mock what they read
  (`GetLivePriceQueryHandlerTests`); ones that read the database use the Postgres collection
  (`GetPriceHistoryQueryHandlerTests`). Test data returned, empty result, null for missing ID.
- **Validators:** instantiate directly (`new CreateXCommandValidator()`), call `ValidateAsync`, assert
  `result.IsValid` and `result.Errors`. Required: valid input passes, each required field empty
  fails, max length exact and max length + 1.

## Ticks and the 30-day retention

**Tests that store ticks must date them within 30 days of the real clock.** TimescaleDB's retention
job drops old chunks by the server's real time, not the fake clock, so a fixed old date loses rows
whenever the job runs mid-test and the test fails only sometimes. Every class that stores ticks dates
them from `PostgresFixture.RecentMinute`, real time cut to the whole minute.

## Per-class notes

- **`ResilienceWiringTests`** calls **the production registration**, `Program.AddPriceSource<T>`, and
  swaps only the primary handler for a counting stub. Hand-composing the chain would re-declare the
  order under test. It uses `TimeProvider.System`: `AddResilienceHandler` hands the container's
  `TimeProvider` to Polly, so a `FakeTimeProvider` makes backoff wait on a clock nothing advances and
  the test hangs rather than failing.
- **The backoff check is split in two** so a failure says which side moved.
  `PriceSourcesOptionsTests.MinimumTotalTimeout_sums_an_exponential_schedule` tests the formula with
  hand-worked expectations and no clock; `Backoff_schedule_matches_what_MinimumTotalTimeout_models`
  measures Polly at three base/attempt rows (~1.6s of real waiting). Keep expectations typed by hand
  — a `base × 2^i` loop re-implements the formula. Every other wiring test overrides
  `RetryBackoffBase` to 1ms, so `Resilience_defaults_are_the_shipped_attempt_count_and_backoff` is
  what notices the production default changing.
- **`SourceCircuitTests`, `FailoverPriceFeedTests`, `LatestQuoteCacheTests`** need **no container**
  and run in milliseconds — the payoff of measuring time by comparing two `TimeProvider` reads
  instead of holding a timer or eviction, and half of D-14's case against Polly's breaker.
- **`LatestQuoteCacheTests.Concurrent_records_leave_a_consistent_entry`** runs rounds on dedicated
  threads behind a `Barrier` and checks after every round. Its first version checked only the final
  state and **passed every run against a deliberately broken check-then-set implementation**. Do not
  collapse it into one long run, and do not swap the threads for `Task.Run`: pool threads arrive at
  the barrier staggered.
- **`LatestQuoteCacheWarmupTests`** inserts ticks with **seeded** source codes
  (`price_ticks.SourceCode` has a foreign key to `price_sources`) and deletes *every* tick in
  `InitializeAsync`, because warm-up reads the newest row per symbol whatever its source.
- **`PricePollingServiceTests`** needs Postgres because the `price_sources` projection is half its
  subject. It deletes every tick (a newer leftover row would be warmed first and the cache would drop
  the test's quote as older). `A_poll_writes_the_cache_before_it_persists` makes the save fail with an
  unseeded source code so the foreign key rejects it — no mocked `DbContext`. `WaitForCachedAsync` is
  `WaitUntilAsync` for the cache. **The waits are the fragile part:**
  `ScriptedPriceFeed.WaitForCallAsync` completes when the feed is *entered*, and the poller writes the
  tick afterwards, so asserting straight after it races the save. `WaitUntilAsync` polls the database
  for the side effect instead. Both this class and the warm-up class rely on the collection running
  one class at a time.
- **`PricePollingServiceTests` and `PriceEventSqlTests`** delete every `price_events` row in
  `InitializeAsync`; the waiting-period check reads across sources, so a leftover row suppresses the
  test's insert.
- **`PriceHubTests`** needs **no container**: an in-test `WebApplication` on `TestServer` with
  `AddSignalR`, `MapHub<PriceHub>`, the real cache and `DeltaEngine` on a `FakeTimeProvider`, and a
  real `HubConnection`. Transport is **long polling** via `server.CreateHandler()` — `TestServer` has
  no socket — so "nothing arrived" assertions wait 250ms. The fake clock is passed by constructor and
  **not registered in the container**, so SignalR's own timers stay on real time. Messages are
  received as `JsonElement` so assertions check the wire (camelCase, nulls inside the dictionary). It
  does not use `Program.cs`.
- **`AurumApiFactory`** (`WebApplicationFactory<Program>`) boots the real `Program.cs` against the
  collection's Postgres and Redis. `RedisFixture` is a second fixture on `PostgresCollection`, so the
  whole collection shares one Redis container. It **removes `PricePollingService`, `MacroPollingService`,
  `NewsPollingService` and `OllamaStartupCheck`, replaces every `IPriceSource` with a faulting
  `ScriptedPriceSource`, and replaces `IOllamaClient` with its `Ollama` property, a
  `FakeOllamaClient`**: a timer in a test fires on its own and spends real requests (or calls the
  real FRED, BLS or news feeds), and `appsettings.json` points Ollama at `localhost:11434`, where the
  compose Ollama listens. `The_test_host_has_no_real_Ollama` checks the swap. So nothing fills the cache; a test that needs a held price calls
  `ILatestQuoteCache.Record` itself. Settings go in with `UseSetting`, not
  `ConfigureAppConfiguration` — `Program.cs` reads the connection string before `Build()`, and only
  host settings are visible that early. API keys are set per config key (`GoldApiIo`, …) and
  `Macro:Fred:ApiKey` and `Macro:Bls:ApiKey` are set, because blank keys refuse to boot (D-9).
  `AurumApiFactoryTests.A_non_positive_news_interval_stops_the_app` builds on it with
  `WithWebHostBuilder` and a bad `News:Polling:Interval`, and expects `OptionsValidationException`
  from `factory.Services`.
- **`Modules/Auth/`** (D-31):
  - **`EndpointAuthorizationTests`** lists every endpoint marked open in the real `Program.cs` and
    compares it with a fixed list (sign-in, register, `/health`, `/health/ready`, the OpenAPI
    document). **A new `[AllowAnonymous]` fails it**; add to the list only on purpose. It also checks
    every protected route, hub negotiate included, returns 401 without a token.
  - **`TokenNeverLoggedTests`** registers, fails a sign-in, fails validation, signs in, calls a
    protected GET, connects to the hub with `?access_token=`, changes the password, signs out, then
    tries the hub again with the ended token. It stops the host (the log drain writes what is queued)
    and searches every `app_logs` row as text (`app_logs::text`) for the token and all four passwords.
    **The last hub attempt is what makes it bite on the URL**: a good hub connection writes no log
    row, so without a refused one, logging the query string would go unnoticed (mutation-checked). It
    also fails if a password-holding command loses its `ToString()` override and something logs the
    request (mutation-checked).
  - **`SessionAuthenticationHandlerTests`** drives `Program.AddSessionAuthentication` in an in-test
    app over the collection's Redis, with probe endpoints. No Program.cs.
  - **`AuthEndpointsTests`**: the sign-in round trip through Program.cs. Each deletes every `users` row
    first (register is open only on an empty table).
  - **`RedisSessionStoreTests`** checks key expiry with real Redis time and a one-minute margin; the
    `FakeTimeProvider` only feeds `ExpiresAt`.
- **`UserRepositoryTests`** has three "the other writer waits" tests (`FOR UPDATE` by id and by name,
  and the advisory lock). Each holds a transaction open, starts the second writer, checks it hasn't
  finished after 500 ms, commits, then waits for it. All three were mutation-checked.
- **Handler tests for the session and user commands** use the real `PasswordService` with one hash
  shared per class (hashing is deliberately slow), and mock `IUserRepository`, `ISessionStore` and
  `IUnitOfWork`. The order tests (`..._TakesTheAdministrationLock...`) record calls in a list.
- **`FakeOllamaClient`** answers what a test sets up, per job: `Answer(job, value)` or
  `Fail(job, exception)`, kept until replaced, and `Embed(text, vector)` per exact text. **A call with
  nothing set up throws**, naming the job or text, rather than inventing an answer. `ChatAsync` and
  `EmbedAsync` are `async` and start with `Task.Yield()`, so a failure is in the task, as with the real
  client. `RawJson` is serialized with `Strict`. Its answer settings are fixed constants
  (`FakeOllamaClient.ContextWindow`, `Seed`, …), not `appsettings.json`'s. It records every call in
  `Calls` and is locked, because a background worker can call while the test reads. There is no
  "fail once, then succeed": a retry test switches with `Answer` between calls.
  `FakeOllamaClientTests` pins this.
- **`Modules/AI/`** needs **no container**:
  - **`OllamaClientTests`** calls **the production registration**, `Program.AddOllama`, and swaps
    only the primary handler (`ConfigureHttpClientDefaults(...ConfigurePrimaryHttpMessageHandler)`) for
    `OllamaStub`, the `ResilienceWiringTests` pattern: the lock and retry tests are about where the
    lock sits relative to the real resilience handler. The stub holds a request open with a
    `TaskCompletionSource` and records `MaxInFlight`. The three lock tests fail with the lock removed
    (checked); the no-lock `GetModelInfoAsync` test fails within 5 s if the GETs ever take it. The
    retry test waits the real 2 s `RetryDelay`. **A failing lock test takes 30 s**: the stub's
    `release.Task` ignores cancellation.
  - **`OllamaAnswersTests`** checks the answer shapes as Ollama sees them (`AnswerSchema<T>.Value`)
    and as the client reads them (`JsonSerializerOptions.Strict` directly, not through `ChatAsync`).
    `AnswerSchemas_HaveNoRefs` guards against a `$ref` nobody has checked Ollama follows.
  - **`OllamaStartupCheckTests`** runs the check as the host does, `StartAsync` then awaiting
    `ExecuteTask`, so an escaping exception fails the test. Moq `IOllamaClient`, `ListAppLog`. The two
    "does not throw" failure tests fail with the catch-all removed (checked).
  - **`PromptTemplateTests`**: the `Load_ShippedPrompt_…` theory reads the real `prompts/` folder in
    the test output, so it also proves the csproj copies `ops/prompts/` through a project reference.
    The rest use a temp folder through the internal `Load(folder, name)`.
- **`BlsClientTests`** needs **no container**: `BlsClient` over a `CountingHandler` stub; the test's
  callback keeps the `POST` body. `Modules/Macro/bls-2026.json` is a real BLS answer for all four series from
  2026-11-11. The refusal body is BLS's real one, key included, so the scrub test is honest.
- **`FredClientTests`** needs **no container**: the real `QueryKeyAuthHandler` over a
  `CountingHandler` stub. `Modules/Macro/fred-*.json` are real FRED answers from 2026-11-07, except
  `fred-release-dates-cpi.json` (release 10's 2026 dates, saved 2026-11-16). The csproj copies them
  to the test output. CPI and 10-year contain real `"."` rows (October 2025 CPI, two market
  holidays); the payrolls file has October 2025 published late, with November. Re-save them with a
  real call rather than editing by hand, and check a new file for the key before committing it.
- **`RssClientTests`** needs **no container**: `RssClient.Parse` directly, and `GetAsync` over a
  `CountingHandler` stub. `Modules/News/*.xml` are real answers from all three feeds, saved
  2026-11-21; the csproj copies them to the test output. Investing.com's file has no extracts and its
  own date format; FXStreet's has extracts over 300 characters, so the cut runs on real data. No file
  has HTML in an extract or a `+0000` date, so those cases are inline XML. Re-save with a real call
  rather than editing by hand. Most tests read only the usable items through the `Items(xml)`
  helper; the `ItemsInFeed` and `NoneUsable` tests call `Parse` directly.
- **`GoldNewsTests`** and **`NewsPollingServiceTests`** need **no container**. The second covers
  `NewsPollingService.Track` only (warn once, recover once, an empty read changes nothing, feeds
  tracked separately); nothing drives the loop itself, as with `MacroPollingServiceTests`.
- **`NewsImporterTests`** uses the Postgres collection and deletes every `news_articles` row in
  `InitializeAsync`. Each save gets a fresh `DbContext`, as each pass would.
  `Second_save_of_same_items_inserts_nothing` checks `UpdatedAt` didn't move, like
  `FredImporterTests`. Its first test reads `PublishedAt` back from Postgres to prove it's stored
  as UTC.
- **`FredImporterTests`** uses the Postgres collection and deletes every `macro_series` row in
  `InitializeAsync` (observations go with them by cascade), and every `macro_releases` row. Each save gets a fresh `DbContext`, as
  each poll would. Warnings are the `ListAppLog` entries at `LogLevel.Warning`.
  `Second_run_with_same_rows_writes_nothing` also checks `UpdatedAt` didn't move, so it proves no
  `UPDATE` ran rather than trusting the count.
  **`FredImporterReleasedAtTests`**, in the same file, needs **no container**: it checks a series
  takes its release's time. **`FredReleaseTests`** (no container) pins 08:30 New York in winter
  (13:30Z) and summer (12:30Z), and that every release series is in exactly one release.
  **`FomcCalendarTests`** (no container) pins 14:00 New York, that `fomc` is not a `FredRelease`
  code, and when `HasMeetingAfter` turns false (the `FomcCalendarStale` warning). It also checks
  every date is a Wednesday, the only check against a mistyped date.
- **`GetMacroSnapshotQueryHandlerTests`** uses the Postgres collection and also deletes every
  `macro_series` row in `InitializeAsync`, so it and `FredImporterTests` rely on the collection
  running one class at a time. Its fixed `Now` is the 2026-11-13 CPI morning before 08:30.
- **`DeltaEngineReplayTests`** replays `Modules/Pricing/DeltaEngineReplay.csv` through `DeltaEngine`
  and `SignificanceClassifier` on a fake clock and asserts the exact event list (D-21). Rows are
  **stretches** (`fromMinute,toMinute,fromMid,toMid,source`); `TickReplay` expands them to one price
  a minute plus seeded mulberry32 noise (a port of `app/src/fixture/rng.ts`). Each stretch's `#` note
  says what it is for and which thresholds it clears, by how much — keep every margin above the noise
  ($0.20 a price). The test owns its thresholds rather than reading `appsettings.json`. The expected
  list has repeats: the classifier has no waiting period; that lives in the insert (D-18).
- **`QuotaHandlerTests`** drives the handler through a real `HttpClient` over a stub inner handler,
  because `HttpClient` does its own exception handling on the way out — bypassing it would not prove
  `QuotaExhaustedException` reaches `PricePollingService`'s catch.
- **`Infrastructure/ListAppLog.cs`** is an `IAppLogService<T>` that keeps every call, used wherever a
  class under test needs a log service. Tests read its `Entries` where the row *is* the deliverable:
  the governor's denial `Details` (`QuotaGovernorTests`) and `FredImporter`'s changed-value warning.
  It is locked, because a background service can log while the test reads. `ResilienceWiringTests`
  registers it as the open generic `IAppLogService<>`. The controller and pipeline tests mock
  `IAppLogService<T>` with Moq instead. A new optional parameter on it breaks their `Verify`
  expressions, because an expression tree must name every argument.
