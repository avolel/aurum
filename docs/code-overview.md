# Code overview

Numbers in brackets, like (D-7), point to entries in the [decision log](../ops/decisions/decisions.md).

## Contents

- [1. What the app does today, in one paragraph](#1-what-the-app-does-today-in-one-paragraph)
- [2. The repository, folder by folder](#2-the-repository-folder-by-folder)
  - [How the projects depend on each other](#how-the-projects-depend-on-each-other)
  - [What is in each project](#what-is-in-each-project)
- [3. Startup: what `Program.cs` does, in order](#3-startup-what-programcs-does-in-order)
  - [How long each object lives](#how-long-each-object-lives)
- [4. One poll, from start to finish](#4-one-poll-from-start-to-finish)
  - [Zoom 1: the whole poll](#zoom-1-the-whole-poll)
  - [Zoom 2: inside ★, one service call](#zoom-2-inside--one-service-call)
  - [A worked example: the first service times out](#a-worked-example-the-first-service-times-out)
  - [What the diagrams leave out](#what-the-diagrams-leave-out)
- [5. The price services](#5-the-price-services)
  - [`PriceQuote.Normalize` — the last check before a price is trusted](#pricequotenormalize--the-last-check-before-a-price-is-trusted)
  - [The three failure types](#the-three-failure-types)
- [6. What happens to one web request: the per-service pipeline](#6-what-happens-to-one-web-request-the-per-service-pipeline)
- [7. The request counter (quota governor)](#7-the-request-counter-quota-governor)
  - [How `QuotaHandler` uses it](#how-quotahandler-uses-it)
  - [Why the counter uses raw SQL](#why-the-counter-uses-raw-sql)
  - [Reading the table](#reading-the-table)
- [8. Memory: the circuit breaker, the latest price and the price moves](#8-memory-the-circuit-breaker-the-latest-price-and-the-price-moves)
  - [The circuit breaker (`SourceCircuit`)](#the-circuit-breaker-sourcecircuit)
  - [The latest price (`LatestQuoteCache`)](#the-latest-price-latestquotecache)
  - [Price moves (`DeltaEngine`)](#price-moves-deltaengine)
  - [From a move to a saved event (`SignificanceClassifier`, `IPriceEventRepository`)](#from-a-move-to-a-saved-event-significanceclassifier-ipriceeventrepository)
  - [From saved events to one move (`PriceMoveGrouping`)](#from-saved-events-to-one-move-pricemovegrouping)
  - [The store of past moves (`PastMoves/`, D-33)](#the-store-of-past-moves-pastmoves-d-33)
  - [Explaining a move (`Explanations/`, D-36)](#explaining-a-move-explanations-d-36)
- [9. Live updates to apps (`PriceHub`)](#9-live-updates-to-apps-pricehub)
- [10. Settings](#10-settings)
  - [What makes the app refuse to start](#what-makes-the-app-refuse-to-start)
- [11. The database](#11-the-database)
  - [Running `dotnet ef` by hand](#running-dotnet-ef-by-hand)
- [12. The read endpoints, the request pipeline and app logging](#12-the-read-endpoints-the-request-pipeline-and-app-logging)
  - [The four read endpoints (item 8, D-20)](#the-four-read-endpoints-item-8-d-20)
  - [The economic-figures endpoint (Phase 2 item 1, D-27)](#the-economic-figures-endpoint-phase-2-item-1-d-27)
  - [The explanation endpoints (Phase 2 item 7, D-37)](#the-explanation-endpoints-phase-2-item-7-d-37)
  - [App logging](#app-logging)
- [13. Signing in (D-31)](#13-signing-in-d-31)
  - [Where each piece lives](#where-each-piece-lives)
  - [The sign-in and user endpoints](#the-sign-in-and-user-endpoints)
  - [What happens on sign-in](#what-happens-on-sign-in)
  - [What happens on every other request](#what-happens-on-every-other-request)
  - [Lock, unlock, deactivate and password changes](#lock-unlock-deactivate-and-password-changes)
  - [First-login setup and profiles (D-44)](#first-login-setup-and-profiles-d-44)
  - [Why the commands lock rows first](#why-the-commands-lock-rows-first)
  - [Keeping passwords and tokens out of the logs](#keeping-passwords-and-tokens-out-of-the-logs)
  - [What sign-in does not handle](#what-sign-in-does-not-handle)
- [14. Tests](#14-tests)
- [15. The app (`app/`)](#15-the-app-app)
- [16. Where to look when…](#16-where-to-look-when)
- [17. What the other docs describe that is not built yet](#17-what-the-other-docs-describe-that-is-not-built-yet)
- [18. Word list](#18-word-list)

---

## 1. What the app does today, in one paragraph

Aurum tracks the price of gold. It has two parts: a back-end service (an "API", a program other
programs talk to over the web) and a web app that shows what the service knows. This section is about
the service; the web app is described at the end of it. Every minute the service asks GoldAPI, an outside price
service, for the current gold price. Two backup services can be switched on, and the app tries them in
order when GoldAPI fails. Both are off today (D-47). It saves every price it gets into a
Postgres database, keeps the newest price in memory, and works out how much the price has moved over
the last 1 minute, 5 minutes, 15 minutes, 1 hour, 4 hours and 1 day. When one of those moves is big
enough to matter, it saves it to the database as a price event. After each saved price it sends the
price and its moves to every connected app that subscribed to that symbol. It also counts every
request it sends to each price service, in the database, so it never goes over the monthly
limit set for each one.

**Apps can listen for prices, or ask for them.** The live connection is at `/hubs/price` (section
9). Four ordinary web addresses under `/api/v1` serve the held price, saved prices, saved events and
the state of each price service (section 12). None of them asks a price service for anything. The
two health checks are `/health` and `/health/ready`.

**Everything except signing in needs a signed-in user** (D-31). An app signs in with a user name
and password at `POST /api/v1/sessions` and gets back a token, a random string it sends with every
later request. The token's session is kept in Redis (a fast in-memory store) and ends after 8 hours
with no request. Accounts live in the `users` table. The first account to register becomes the
Admin; after that only an Admin can add users, lock them or reset their passwords. Five wrong
passwords in a row lock an account (section 13).

**It also keeps economic figures** such as consumer prices, the jobs report and Treasury yields.
`MacroPollingService` reads them from FRED every six hours, and from BLS a minute after each CPI or
jobs release. The Fed's rate decision days are saved too, from a list kept by hand, so an
explanation can tell that the Fed decided that day (D-28). `/api/v1/macro/snapshot` returns the newest figure of
each series, with its age (section 12).

**And it collects gold news.** `NewsPollingService` reads three RSS feeds (Investing.com
commodities, FXStreet and CNBC Finance) at startup and every 5 minutes. It keeps only articles
whose headline or extract mentions gold or something that moves it, and saves each link once in
`news_articles` (D-29). Explanations cite them. News has no web address of its own; an Admin sees
the articles an explanation cites, and nobody else does (D-37).

**And it explains each big move with a local AI model.** `IOllamaClient` sends requests to Ollama,
the program that runs AI models on this machine, one at a time, and accepts only answers that fit a
fixed shape exactly (D-30). Each new price move is queued as a `Waiting` row in `explanations`.
`ExplanationWorker` gathers the news, economic figures and similar past moves around it, asks the
model for an explanation, asks it again to check that explanation, and saves the result. It then
adds the move to the store of past moves and tells connected apps (section 8, D-36).
`/api/v1/explanations` lists them, and `/api/v1/explanations/{id}` returns one (section 12, D-37).

**The web app shows all of this in a browser** (section 15). After signing in, you see the live
price, a chart, the big moves, the explanations and the economic figures. An Admin can also manage
users there. `docker compose up` serves it at `http://localhost:8000`.

This is one poll. **`PricePollingService` drives every step.** Each solid arrow is one call the
poller makes, numbered in order. The label says what goes in and what comes out. An arrow with a head
at both ends is a call that returns something. The dashed arrows are the only calls other pieces
make, lettered under the step they belong to: 1a–1c happen inside ①, and 5a–5c inside ⑤.

```mermaid
flowchart TD
    X[Outside price services<br/>GoldAPI, plus API Ninjas and<br/>MetalpriceAPI when switched on]
    Q[QuotaHandler<br/>in each service's web client]
    F[FailoverPriceFeed<br/>tries services in order]
    P(((PricePollingService<br/>drives every step)))

    subgraph memory["In memory, rebuilt from price_ticks at startup"]
        C[LatestQuoteCache<br/>stores newest LatestQuote]
        D[DeltaEngine<br/>stores ~36 h of Samples]
    end

    S[SignificanceClassifier<br/>decides, saves nothing]
    B[SignalRPriceBroadcaster]
    DB[(Postgres)]
    A[Connected apps]

    F <-- "① in: symbol XAUUSD<br/>out: PriceFeedResult" --> P
    Q <-. "1a in: one web request per try<br/>out: PriceQuote" .-> F
    X <-. "1b in: request<br/>out: JSON" .-> Q
    Q -. "1c counts the try<br/>api_quota_windows" .-> DB

    P -- "② in: PriceFeedResult" --> C
    P -- "③ in: PriceQuote" --> D
    P -- "④ in: PriceTick row<br/>+ price_sources times" --> DB
    P -- "⑤ in: symbol only" --> B
    B <-. "5a out: LatestQuoteSnapshot<br/>built on read" .-> C
    B <-. "5b out: DeltaSnapshot<br/>built on read" .-> D
    B -. "5c PriceUpdate" .-> A
    P <-- "⑥ in: symbol<br/>out: DeltaSnapshot, built again" --> D
    P <-- "⑦ in: DeltaSnapshot + settings<br/>out: list of PriceEvent" --> S
    P -- "⑧ in: each NewPriceEvent<br/>via IPriceEventRepository, then<br/>grouped by PriceMoveGrouping" --> DB
```

| Step | Who calls whom | In | Out | Why |
|---|---|---|---|---|
| ① | Poller → feed | The symbol | A `PriceFeedResult`: the quote, plus every service tried and what happened | The poller does not choose a service. The feed does. The poller later writes the outcomes to `price_sources`. |
| 1a–1c | Feed → `QuotaHandler` → service, once per try | One web request | JSON, which the source class turns into a `PriceQuote` | The counter sits inside the retry loop, so every try is counted in `api_quota_windows` (section 6). |
| ② | Poller → cache | The whole `PriceFeedResult` | Nothing | The cache needs to know whether a backup answered. |
| ③ | Poller → engine | Only the `PriceQuote` | Nothing | The engine keeps only a time, a price and a service number (a 40-byte `Sample`). |
| ④ | Poller → database | A `price_ticks` row, and the success or failure time for each service tried | Nothing | This happens after ② and ③, so a failed save cannot hide the price (D-16). |
| ⑤ | Poller → sender | **Only the symbol** | Nothing | The sender reads the price itself, so the hub's `Subscribe` and the sender build the message the same way (D-19). |
| 5a–5b | Sender → cache, engine | The symbol | A `LatestQuoteSnapshot` and a `DeltaSnapshot` | Neither snapshot is stored. Each is a new object, built from what is stored plus the clock. |
| 5c | Sender → apps | One `PriceUpdate`, built by `PriceUpdate.From` | Nothing | The only place pricing records become app messages (section 9). |
| ⑥ | Poller → engine | The symbol | The `DeltaSnapshot`, built again | **The engine works out the snapshot twice per poll**, at 5b and here. It is cheap: six searches over about 2,200 prices, once a minute. |
| ⑦ | Poller → classifier | The snapshot and the settings | A list of `PriceEvent`s | The classifier only decides which moves count. It has no clock and no database, so it is tested without either. |
| ⑧ | Poller → database | Each event, through `IPriceEventRepository.InsertUnlessRecentAsync`, then `PriceMoveGrouping.AttachAsync` | The new event's id, or nothing if it was skipped; then its move's id | The insert is skipped if the same window fired within its waiting period (D-18). Each saved event joins a move or opens one, and a new move is queued for explanation (D-32). One poll's events are all kept or all undone. |

---

## 2. The repository, folder by folder

```
aurum/
├── Aurum.slnx                     ← the solution file; `dotnet build` builds all of it
├── docker-compose.yml             ← runs postgres, redis, ollama, the api and the web app together; its two
│                                    volumes are created by hand once (README, "Running it"). Redis has none
│                                    on purpose: a restart signs everyone out
├── .env                           ← your secrets and connection strings (not committed)
├── ops/
│   ├── bench/                     ← the model speed and memory measurements behind D-6, and
│   │                                `fred_delay.py`: how late FRED and BLS post a figure (D-22, D-23)
│   ├── db/init/01-extensions.sql  ← turns on TimescaleDB and pgvector, once, on an empty database
│   ├── decisions/decisions.md     ← the decision log
│   ├── phase-1-todo.md            ← Phase 1's work list, all done
│   ├── phase-2-todo.md            ← Phase 2's work list
│   ├── phase-3-todo.md            ← Phase 3's work list (more news sources), not started
│   ├── phase-4-todo.md            ← Phase 4's work list (the web app)
│   └── prompts/                   ← the instructions sent to the AI model, `{name}.v{n}.md` (D-30)
├── docs/                          ← this file, the web app tutorial, the best-practice guides, `cqrs-guide.md`
│                                    and `timescaledb_guide.md`
├── app/                           ← the web app, built with Expo (section 15); phones come later
└── src/
    ├── Aurum.App.SharedKernel/            ← small types every project can use
    ├── Aurum.App.Infrastructure.Data/     ← the database: tables, migrations, saving
    ├── Aurum.App.Logging/                 ← app logging: rows queued, then saved to `app_logs` in the background
    ├── Aurum.App.Infrastructure.Pricing/  ← fetching, counting, caching and measuring prices
    ├── Aurum.App.Infrastructure.AI/       ← the Ollama client, the prompt loader, the startup check
    ├── Aurum.App.Infrastructure.Auth/     ← password hashing, and sign-in sessions kept in Redis
    ├── Aurum.App.Application/             ← the endpoints' logic, request plumbing, past moves
    ├── Aurum.App.ServiceRegistration/     ← registers the app's objects, one method per area (D-39)
    ├── Aurum.Api/                         ← the program that starts; calls the registrations in order
    └── Aurum.Api.Tests/                   ← every test, run against a real Postgres and Redis
```

### How the projects depend on each other

An arrow means "can use code from".

```mermaid
flowchart TD
    Api[Aurum.Api<br/>starts the app, checks tokens]
    Reg[Aurum.App.ServiceRegistration<br/>registers every object, one method per area]
    App[Aurum.App.Application<br/>endpoints' handlers, request pipeline]
    Pricing[Aurum.App.Infrastructure.Pricing<br/>price services, counter, cache, moves]
    Log[Aurum.App.Logging<br/>app log service, queue, background writer]
    Data[Aurum.App.Infrastructure.Data<br/>DbContext, tables, migrations, repositories]
    Dtos[Aurum.App.DTOs<br/>DTOs and input records]
    AI[Aurum.App.Infrastructure.AI<br/>Ollama client, prompts, startup check]
    Auth[Aurum.App.Infrastructure.Auth<br/>password hashing, Redis sessions]
    Kernel[Aurum.App.SharedKernel<br/>ApiResponse, constants, base entity]

    Api --> Reg
    Api --> App
    Api --> Pricing
    Api --> Log
    Api --> Data
    Api --> Kernel
    Api --> Auth
    Reg --> App
    Reg --> Pricing
    Reg --> Log
    Reg --> Data
    Reg --> AI
    Reg --> Auth
    App --> Data
    App --> Pricing
    App --> Log
    App --> Auth
    App --> AI
    Auth --> Data
    Auth --> Kernel
    Pricing --> Data
    Pricing --> Log
    AI --> Log
    AI --> Kernel
    Log --> Data
    Log --> Kernel
    Data --> Dtos
    Data --> Kernel
    Dtos --> Kernel
```

Every project above Data also uses `Aurum.App.DTOs`. Those arrows are left out to keep the picture
readable.

`Aurum.App.ServiceRegistration` uses every project whose classes it registers: it is where the
app's objects are set up, one method per area (section 3, D-39). `Aurum.Api` uses it, plus the
projects its own code names: controllers, the Session handler, the hubs and `DatabaseMigrator`. It
no longer uses the AI project. `Aurum.App.Infrastructure.Pricing` is a project the layer table in
`docs/best-practices-api.md` does not list. It exists because calling outside web services and
running a background timer are neither "database code" nor "business rules", which are the only two
boxes that table offers. `Aurum.App.Application` uses it so the endpoint handlers can read the
latest-price cache, the circuit breakers, the request counter and the service settings (D-20).

`Aurum.App.Logging` sits below both of them so both can write to the app log. It used to be a folder
in Application. The pricing code couldn't use it there: Application already uses Pricing, and two
projects can't use each other, because the build refuses a loop (D-24).

`Aurum.App.Infrastructure.AI` is the other project the layer table doesn't list. It holds the client
for Ollama, the local AI model, and a cloud AI client would sit beside it if Aurum goes live (D-6,
D-30). It uses Logging and SharedKernel only and writes nothing to the database. Application uses it
too, since Phase 2 item 5: the store of past moves embeds its text through `IOllamaClient` (D-33).

`Aurum.App.Infrastructure.Auth` holds the two outside pieces sign-in needs: password hashing and
the session store in Redis (D-31). It references Data and DTOs, but its code uses neither: the
hasher works on plain strings, so it never sees a user row (D-35). It doesn't use Logging, because nothing in it logs. Application uses it directly,
the same way the price handlers use Pricing (D-20): the sign-in and user handlers call the hasher
and the session store themselves. Its classes are `internal` (hidden outside the project), and only
`Aurum.App.ServiceRegistration` and the tests may see them, so they can be registered (D-39).

### What is in each project

**`Aurum.App.SharedKernel`** — tiny, used everywhere.

| File | What it is |
|---|---|
| `Common/ApiResponse.cs` | The single wrapper every endpoint returns: `Success`, `Data`, `Message`, `StatusCode`, `Errors`. |
| `Common/Pagination.cs` | `PaginationHelper.ClampPageSize`: 50 rows when the caller asks for none, at most 500. |
| `Common/CursorPage.cs` | `CursorPage<T>` (one page plus `NextCursor`) and `Cursor`, the bookmark the history and events endpoints page with. |
| `Constants/ErrorMessages.cs` | Messages the endpoints send back, such as the 503 "no price yet" text. |
| `Constants/SupportedSymbol.cs` | The price symbols: `XAUUSD` (gold in US dollars) and `XAGUSD` (silver). `All` lists both. `Find` matches a symbol typed in any case and returns the stored spelling. |
| `Constants/PriceEventDirection.cs` | `"Up"` and `"Down"`, for the `price_events` and `price_moves` tables. |
| `Constants/ExplanationStatus.cs` | The values of `explanations.Status`: `Waiting`, `Published`, `AwaitingConfirmation`, `Failed` (D-36). |
| `Constants/MacroReleaseCodes.cs` | `fomc`, the release code of the Fed's rate decisions, shared by `FomcCalendar` and the explanation background. |
| `Constants/FredConstants.cs` | FRED's date format (`yyyy-MM-dd`) and the `"."` it sends for a period with no figure. |
| `Constants/BlsConstants.cs` | BLS's success status (`REQUEST_SUCCEEDED`), the `"-"` it sends for a period with no figure, and `M13`, its annual average, which the client skips. |
| `Constants/NewsArticleConstants.cs` | The size of each `news_articles` text column: source 64, title 512, link 2,048, extract 300. The table setup and `RssClient` both read it. `RssClient` cuts titles and extracts to fit and skips an article whose link is too long, because one value that is too long fails the whole feed's save. |
| `Constants/AppLogColumnLengths.cs` | The size of each `app_logs` text column. The table setup and `AppLogService` both read it, and the service cuts every field to fit, because one value that is too long fails the whole batch. |
| `Constants/UserRoles.cs`, `Constants/UserStatuses.cs` | The values stored in `users.Role` (`Admin`, `User`) and `users.Status` (`Active`, `Locked`, `Deactivated`). |
| `Constants/AuthConstants.cs` | The sign-in rules: the `Admin` policy name, passwords of 12 to 128 characters, 5 failed sign-ins before a lock, 15 minutes for an Admin's automatic lock, and 8 hours with no request before a session ends. |
| `Constants/UserConstants.cs` | The size of each `users` and `user_profiles` text column: user name 64, password hash 256, role and status 16, each profile name 64, email 254. The table setup and the validators both read it, so a name that is too long gets a 400, not a database error. |
| `Constants/UserErrorMessages.cs` | The messages the sign-in and user endpoints send back. Every refused sign-in gets the same one. |
| `Entities/AuditableEntity.cs` | Base class that gives every table `CreatedAt` and `UpdatedAt`. |

**`Aurum.App.Infrastructure.Data`** — the database layer. **It's the only project that may use
`AurumDbContext`** (D-34), **and no entity leaves it** (D-35). Everything else reaches the database
through its repositories and `IUnitOfWork`, and gets DTOs back. `DbContextBoundaryTests` and
`EntityBoundaryTests` fail on any file outside it that breaks either rule.

| File | What it is |
|---|---|
| `AurumDbContext.cs` | The Entity Framework (EF, the library that maps C# classes to tables) context. Defines every table, column size and index. Fills in `CreatedAt`/`UpdatedAt` on save, using the injected clock. |
| `AurumDbContextFactory.cs` | Used only by the `dotnet ef` command-line tool, so migrations can run without starting the app. Never runs in production. |
| `DatabaseMigrator.cs` | `MigrateAsync`, which `Program.cs` calls at startup to apply the migrations. |
| `Entities/Pricing/*.cs` | `PriceTick`, `PriceSource`, `PriceEvent`, `PriceMove`, `ApiQuotaWindow`. A `PriceMove` is one real move made of several events (D-32). |
| `Entities/Explanations/*.cs` | `Explanation`, one move's explanation: a `Waiting` row is the move's place in the queue (`AddPriceMoves`), and the result fills the rest (`AddExplanationResults`). `ExplanationFactor`, one cause with its confidence. `ExplanationSource`, one cited news article (D-36). |
| `Entities/Macro/*.cs` | `MacroSeries`, `MacroObservation` (the first migration creates their tables) and `MacroRelease`, one calendar row (`AddMacroReleases`). `FredImporter` writes all three, called by `MacroPollingService`. |
| `Entities/News/NewsArticle.cs` | One saved news article: feed, headline, link, extract, publish time (`AddNewsArticles`). `NewsImporter` writes it, called by `NewsPollingService`. |
| `Entities/Logging/AppLog.cs` | One row of the app's own durable log. |
| `Entities/Users/User.cs` | One account (`AddUsers`). Never deleted. `User.NormalizeUserName` trims a name and puts it in capitals, so "Admin" and " admin" are one account. |
| `Entities/Users/UserProfile.cs` | One user's name and optional email (`AddUserProfiles`, D-44). At most one per user. |
| `Repositories/IUnitOfWork.cs` | `IUnitOfWork` and `UnitOfWork`: save changes, or run work inside one database transaction. |
| `Repositories/Users/IUserRepository.cs` | `IUserRepository` and `UserRepository`: the reads and writes the sign-in and user commands need, including the two that lock a user's row and the one that takes the user-administration lock (section 13). |
| `Repositories/Prices/` | `IPriceTickRepository`, `IPriceEventRepository` (including the one-statement "save unless too recent", D-18), `IPriceMoveRepository`, `IPriceSourceRepository`. |
| `Repositories/Explanations/`, `Quota/`, `Macro/`, `News/`, `PastMoves/`, `Logging/` | One repository each: `IExplanationRepository` (the queue: read the waiting rows, count an attempt, save a result, mark failed), `IQuotaWindowRepository` (the counter's raw SQL, D-7), `IMacroRepository`, `INewsArticleRepository`, `IMoveEmbeddingRepository` (the `move_embeddings` SQL, D-33), `IAppLogRepository`. |
| `Migrations/` | Fourteen migrations: initial schema, extra price-service rows, app logs, price events, dropping the unused `price_sources.IsEnabled` and `price_sources.Priority` columns (one each), the log level column, the release calendar, news articles, users, price moves with their waiting explanations, the store of past moves (written by hand, D-33), the explanation results (D-36), and user profiles with `MustChangePassword` (D-44). |

Each repository file holds the interface and its class. Reads return DTOs, writes take input
records, and the fields are copied by hand. A write that a method doesn't save itself is saved by
the caller's `IUnitOfWork`.

**`Aurum.App.DTOs`** — the records passed between layers (D-35). It uses SharedKernel only.
Folders by area: `Prices/`, `Users/`, `Sessions/`, `Macro/`, `PastMoves/`, `Logging/`, `News/`,
`Quota/`, `Explanations/`. A `...Dto` or `...Row` record is what a repository or endpoint returns (`PriceTickDto`,
`PriceSourceRow`). A `New...` record is what a repository saves (`NewPriceTick`, `NewAppLog`).
`UserCredentials` carries a password hash, so it is only ever returned by the two "lock and read"
methods and never sent by a controller (D-31).

**`Aurum.App.Infrastructure.Pricing`** — almost all of the real logic lives here.

```
Aurum.App.Infrastructure.Pricing/
├── PricingOptions.cs                   ← the settings classes (sources, polling, retries)
├── PriceSourcesOptionsValidator.cs     ← refuses bad price-service settings at startup
├── PriceFeedCircuitOptionsValidator.cs ← refuses bad circuit-breaker settings at startup
├── Jobs/
│   ├── PricePollingService.cs          ← the one-minute timer; the heart of the app
│   ├── MacroPollingService.cs          ← the 6-hour FRED refresh, plus the release-morning BLS and FRED reads
│   └── NewsPollingService.cs           ← reads the three news feeds at startup and every 5 minutes (D-29)
├── Sources/
│   ├── IPriceSource.cs                 ← "one price service"
│   ├── GoldApiIoSource.cs              ← GoldAPI
│   ├── ApiNinjasSource.cs              ← API Ninjas
│   ├── ApiNinjasGoldResponse.cs        ← the shape of API Ninjas' JSON answer
│   ├── MetalPriceApiSource.cs          ← MetalpriceAPI
│   ├── MetalApiGoldResponse.cs         ← the shape of MetalpriceAPI's JSON answer
│   ├── QueryKeyAuthHandler.cs          ← adds MetalpriceAPI's or FRED's key to the web address
│   ├── RegisteredPriceSource.cs        ← one service code `AddPriceSource<T>` registered, for the startup checks
│   ├── IPriceFeed.cs                   ← "get me a price from anyone"
│   ├── FailoverPriceFeed.cs            ← tries each service in order
│   ├── SourceCircuit.cs                ← one service's circuit breaker
│   ├── SourceCircuitStore.cs           ← holds one circuit per service
│   ├── CircuitSnapshot.cs              ← one circuit's state, read under one lock, for `/sources`
│   ├── PriceFeedCircuitOptions.cs      ← `PriceFeedCircuit` settings: failures to open, break length
│   ├── PriceQuote.cs                   ← a price, checked and cleaned up
│   ├── PriceFeedResult.cs              ← a price plus which services were tried
│   ├── SourceAttempt.cs                ← what happened when one service was tried
│   ├── SourceAttemptOutcome.cs         ← success, failure, out of allowance, or skipped (breaker open)
│   └── PriceSourceException.cs         ← the three failure types
├── Quota/
│   ├── IQuotaGovernor.cs               ← "may I send one more request?"
│   ├── PostgresQuotaGovernor.cs        ← the answer, kept in the database
│   └── QuotaHandler.cs                 ← asks the governor before every request leaves
├── Cache/
│   ├── ILatestQuoteCache.cs            ← "the newest price per symbol"; the endpoint handlers read it
│   ├── LatestQuoteCache.cs             ← newest price per symbol, in memory
│   └── LatestQuote.cs                  ← what is held, and the snapshot with its age worked out on read
├── Realtime/
│   └── IPriceBroadcaster.cs            ← "send this symbol to connected apps"; no SignalR here
├── Macro/                              ← economic figures; MacroPollingService fetches and saves them
│   ├── FredSeries.cs                   ← the ten FRED series, and which are releases
│   ├── FredRelease.cs                  ← CPI, jobs and PCE: FRED's release id, New York time, series
│   ├── FomcCalendar.cs                 ← the Fed's decision days, kept by hand, at 14:00 New York (D-28)
│   ├── NewYorkTime.cs                  ← the one place that turns New York time into UTC and back
│   ├── FredClient.cs                   ← asks FRED for a series, or a release's dates, and reads the answer
│   ├── FredImporter.cs                 ← saves one series' rows (adds new, overwrites changed) and new calendar rows
│   ├── FredObservation.cs              ← one period's value, and its publish date for a release
│   ├── FredOptions.cs                  ← `Macro:Fred` settings: web address and key
│   ├── MacroPollingOptions.cs          ← `Macro:Polling` settings: how often, and how far back to start
│   ├── BlsSeries.cs                    ← the four BLS series, each tied to the FRED series it fills
│   ├── BlsClient.cs                    ← one request for a year of all four; checks BLS's status
│   ├── BlsObservation.cs               ← one month's value, or none when BLS sends "-"
│   └── BlsOptions.cs                   ← `Macro:Bls` settings: web address and key
├── News/                               ← gold news; NewsPollingService reads and saves it (D-29)
│   ├── NewsFeed.cs                     ← the three feeds and their codes, stored as each article's source
│   ├── RssClient.cs                    ← reads one feed: three exact date formats, http(s) links only, HTML removed, cut to fit
│   ├── RssRead.cs                      ← one read: the usable articles, how many the feed had, and "none usable"
│   ├── RssItem.cs                      ← one usable article: headline, link, extract, publish time in UTC
│   ├── GoldNews.cs                     ← the whole-word keyword check for "gold-related"
│   ├── NewsImporter.cs                 ← saves the related articles whose link isn't stored yet
│   └── NewsPollingOptions.cs           ← `News:Polling` settings: how often
└── Deltas/
    ├── IDeltaEngine.cs                 ← "how far did the price move"; the hub and handlers read it
    ├── DeltaEngine.cs                  ← works out price moves over six windows
    ├── DeltaEngineOptions.cs           ← `DeltaEngine` settings: memory size and the closeness rule
    ├── Sample.cs                       ← one held price: time, middle price, service number (40 bytes)
    ├── TickRingBuffer.cs               ← a fixed-size list of recent prices
    ├── DeltaWindow.cs                  ← the six windows: 1m, 5m, 15m, 1h, 4h, 1d
    ├── DeltaSnapshot.cs                ← the result: one move per window, or "no answer"
    ├── SignificanceOptions.cs          ← the threshold and waiting period per window, and the two move limits (settings)
    ├── SignificanceClassifier.cs       ← decides which moves are big enough to be events
    └── PriceMoveGrouping.cs            ← puts a saved event into a move, and queues a new move (D-32)
```

**`Aurum.App.Logging`** — the app's own log, saved to the `app_logs` table (see "App logging" in
section 12).

| File | What it is |
|---|---|
| `IAppLogService.cs` | `IAppLogService<T>`, the interface every class in the app logs through, and the `LogType` list. |
| `AppLogService.cs` | Builds each row, fills in the request details, cuts each field to its column size, and queues it. |
| `IAppLogQueue.cs` | The queue between the caller and the background writer. It holds up to 10,000 `NewAppLog` rows. |
| `AppLogDrainService.cs` | The background writer: saves queued rows in batches of up to 100, each through `IAppLogRepository` and `IUnitOfWork` from its own scope. |
| `IRequestContextAccessor.cs` | How a row gets the user, address and request id without this project knowing about web requests. `Aurum.Api` supplies the real one. |

**`Aurum.App.Infrastructure.AI`** — the connection to the local AI model (D-30). Everything is in
`Ollama/`.

| File | What it is |
|---|---|
| `IOllamaClient.cs` | The one way in: `ChatAsync<T>` (an answer shaped like the record `T`), `EmbedAsync` (one embedding for one text), `GetModelInfoAsync` (a model's digest and Ollama's version, read fresh each call), `LoadAsync` (load a model without asking it anything). Also the `OllamaAnswer<T>` and `OllamaModelInfo` records. |
| `OllamaClient.cs` | The client. One for the whole app, holding a lock that lets one chat, embedding or load through at a time; retries happen inside it. Builds each answer's JSON schema from its record and reads the answer back strictly. Refuses an answer when the prompt filled the context window or the answer stopped part-way. |
| `OllamaWire.cs` | The shapes of Ollama's own requests and replies. |
| `OllamaOptions.cs` | `Ollama` settings: address, the job-to-model map, `KeepAlive`, time limit, attempts, temperature, seed. Works out the total time limit. |
| `OllamaOptionsValidator.cs` | Refuses bad Ollama settings at startup (section 10). |
| `OllamaAnswerException.cs`, `OllamaModelMissingException.cs` | An answer that didn't fit or was cut off, with the raw answer kept; a model that isn't downloaded. |
| `Answers/` | The answer records: `ExplanationAnswer`, `CauseAnswer`, `CheckAnswer`, and `Cause`, FR-2.5's ten categories, sent and read by name. |
| `PromptTemplate.cs` | Loads the highest version of a prompt from `prompts/` beside the app's files, copied there from `ops/prompts/`. Public, so the explanation pipeline in Application can load `explain` and `check`. |
| `OllamaStartupCheck.cs` | Runs once in the background at startup: checks each job's model is downloaded, loads it, and logs the result. Never stops the app. |

**`Aurum.App.Infrastructure.Auth`** — password hashing and sign-in sessions (D-31, section 13).

| File | What it is |
|---|---|
| `Passwords/IPasswordService.cs`, `PasswordService.cs` | `Hash` and `Verify`, using ASP.NET's `PasswordHasher<object>`: the type is never part of the hash, so hashes stored before D-35 still verify. It uses PBKDF2, a hash made slow on purpose and mixed with a random salt (extra random bytes), so two users with one password get different hashes. `Verify` counts "right password, but the hash uses older settings" as right. |
| `Sessions/ISessionStore.cs`, `RedisSessionStore.cs` | Sessions in Redis: `CreateAsync` (sign in), `GetAndSlideAsync` (check a token and restart its 8 hours), `FinishSetupAsync` (first-login setup is done, D-44), `RevokeAsync` (sign out one session), `RevokeAllAsync` (end all of a user's sessions) and `RevokeOthersAsync` (end all but the caller's). Only the token's hash is stored, never the token. |

**`Aurum.App.Application`** — the logic behind the endpoints, and the steps every request passes
through.

| Folder | What it is |
|---|---|
| `Prices/` | Four queries, their handlers and input checks (validators) (section 12). The records they return are in `Aurum.App.DTOs`. |
| `Macro/` | One query, the economic-figures snapshot, with its handler and input check (section 12, D-27). |
| `Sessions/` | Three commands, `SignInCommand`, `SignOutCommand` and `SignOutEveryoneCommand`, with their handlers and validators. The `SessionDto` reply is in `Aurum.App.DTOs` (section 13). |
| `Users/` | Six commands (`RegisterCommand`, `CompleteSetupCommand`, `SaveOwnProfileCommand`, `ChangeOwnPasswordCommand`, `SetUserPasswordCommand`, `SetUserStatusCommand`), two queries (`GetCurrentUserQuery`, and `GetUsersQuery` for the Admin's list, which has no input and so no validator), their handlers and validators, and the request bodies, which stay here because they carry a raw password (D-35). The `UserCommandOutcome` list of results is in `Aurum.App.DTOs` (section 13). |
| `PastMoves/` | The store of past moves: the text a move is described with, and the one-off seed from a daily price file (section 8, D-33). The SQL for `move_embeddings` is in `IMoveEmbeddingRepository`, in Data. |
| `Explanations/` | The explanation pipeline: the worker, one attempt at one move, the background given to the model, and the rules its answer must follow (section 8, D-36). |
| `Validation/ValidationErrors.cs` | Turns a failed input check into the `Errors` list of an `ApiResponse`. |
| `Common/CQRS/` | `ICommand<T>` (a request that changes data) and `IQuery<T>` (a request that only reads). CQRS stands for "command query responsibility segregation", which here means reads and writes are separate request types. |
| `Common/Behaviors/` | Three steps every request passes through before its handler: logging, validation, and a database transaction for commands. |

**`Aurum.App.ServiceRegistration`** — registers the app's objects, one file and one method per area
(D-39). It can't reference `Aurum.Api`, which would be a loop, so anything that names a class in
`Aurum.Api` is registered in `Program.cs` instead.

| File | What it registers |
|---|---|
| `DataRegistration.cs` | `AddAurumData`: `AurumDbContext`, `IUnitOfWork` and the eleven repositories. The one file outside Data allowed to name the context (D-34). |
| `ReplyLimits.cs` | `AddReplyLimits`: how long the news, FRED and BLS clients wait for a reply, and the largest reply they accept (D-13). |
| `TimerInterval.cs` | The startup check on how often each background job runs: more than zero and at most 49 days. .NET timers refuse waits longer than about 49.7 days. |
| `RedisRegistration.cs` | `AddAurumRedis`: the one `IConnectionMultiplexer`. |
| `AuthRegistration.cs` | `AddAurumAuthServices`: `PasswordService` and `RedisSessionStore`. |
| `CqrsRegistration.cs` | `AddAurumCqrs`: MediatR, the validators and the three pipeline steps, in order. |
| `AppLoggingRegistration.cs` | `AddAurumAppLogging`: the log queue, `IAppLogService<T>` and the background writer. |
| `PricingRegistration.cs` | `AddAurumPricing`: the pricing settings and their checks, the pricing objects, the three price services and the poller. Also `AddPriceSource<T>`. |
| `MacroRegistration.cs` | `AddAurumMacro`: FRED and BLS settings and clients, `FredImporter`, the macro timer. |
| `NewsRegistration.cs` | `AddAurumNews`: the news settings, `RssClient`, `NewsImporter`, the news timer. |
| `OllamaRegistration.cs` | `AddAurumOllama`: the Ollama settings, web client, `OllamaClient` and the startup check. |
| `PastMovesRegistration.cs` | `AddAurumPastMoves`: `PastMoveSeeder` and the startup seed. |
| `ExplanationsRegistration.cs` | `AddAurumExplanations`: the pipeline, the worker and `ExplanationWorkerState`. |

**`Aurum.Api`** — the program you start.

| File | What it is |
|---|---|
| `Program.cs` | Calls the `AddAurum*` methods in order, registers what names a class in this project (sign-in, health checks, SignalR, logging, the endpoint description), runs migrations, starts the web server. |
| `HttpRequestContextAccessor.cs` | Reads the signed-in user's id, the address and the request id from the current web request, for log rows. |
| `Auth/SessionAuthenticationHandler.cs` | Reads the token from each request, looks up its session in Redis, and marks the request as that user (section 13). |
| `Auth/SessionClaims.cs` | Reads the user id and the session's hash back off a signed-in request, for the controllers. |
| `Auth/BearerSecuritySchemeTransformer.cs` | Adds the token to the endpoint description, so the Swagger page has an Authorize button. |
| `Controllers/PricesController.cs` | `/api/v1/price/live`, `/history` and `/sources` (section 12). |
| `Controllers/PriceEventsController.cs` | `/api/v1/events` (section 12). |
| `Controllers/MacroController.cs` | `/api/v1/macro/snapshot` (section 12). |
| `Controllers/ExplanationsController.cs` | `/api/v1/explanations` and `/api/v1/explanations/{id}` (section 12). |
| `Controllers/SessionsController.cs` | `/api/v1/sessions`: sign in, sign out, and sign out everyone else (section 13). |
| `Controllers/UsersController.cs` | `/api/v1/users`: register, the list of users, the current user, passwords and status (section 13). |
| `Hubs/PriceHub.cs` | The live connection apps subscribe to, at `/hubs/price` (section 9). |
| `Hubs/IPriceClient.cs` | The two messages the server sends: `PriceUpdated` and `ExplanationReady`. |
| `Hubs/PriceUpdate.cs` | The message records (`PriceUpdate`, `QuoteMessage`, `WindowMessage`) and the one method that builds them. |
| `Hubs/SignalRPriceBroadcaster.cs` | The real `IPriceBroadcaster`: sends to a symbol's group from outside the hub. |
| `Hubs/ExplanationReady.cs`, `Hubs/SignalRExplanationBroadcaster.cs` | The "explanation ready" message, and the real `IExplanationBroadcaster` that sends it to a symbol's group (D-36). |
| `Health/ExplanationWorkerHealthCheck.cs` | Makes `/health/ready` report "Degraded" once the explanation worker has stopped on a bug. |
| `appsettings.json` | Default settings. Environment variables override them. |
| `Dockerfile` | How the `api` container is built. |

---

## 3. Startup: what `Program.cs` does, in order

`src/Aurum.Api/Program.cs` runs startup. Registration means telling .NET's dependency injection
container (the part of .NET that creates objects and hands them to whoever asks for them) which
class to create for each interface, and how long each one lives. Most of it lives in
`Aurum.App.ServiceRegistration`, one `AddAurum*` method per area, and `Program.cs` calls them one
per line in the order below (D-39). A class that names something in `Aurum.Api` is registered in
`Program.cs` itself, because the registration project can't reference `Aurum.Api`. If you add a new
class that needs creating, it goes in its area's file; a new area gets a new file and a new call.

1. **Logging** (`Program.cs`). Serilog writes the framework's own lines (ASP.NET, EF and each web request) to the
   console as JSON. The app's own lines don't go there: they're saved in `app_logs` (step 8, D-25).
2. **Controllers** (`Program.cs`). `AddControllers()` finds every controller in `Aurum.Api`, and after the app is
   built `MapControllers()` gives each one its web address. A new controller needs no other
   registration (D-20). `AddOpenApi()` registers the description of every endpoint, with
   `BearerSecuritySchemeTransformer` adding the token to it. Only in Development does the app serve
   it, with a Swagger page (a web page for trying the endpoints). Its Authorize button takes the
   token from `POST /api/v1/sessions`.
3. **The clock** (`Program.cs`). `TimeProvider.System` is registered once. Every timestamp the app writes comes
   from it, which lets tests swap in a fake clock.
4. **The database.** Reads `ConnectionStrings:DefaultConnection`. **If it is empty, the app refuses
   to start.** `docker-compose.yml` fills it from `.env`'s `ConnectionStrings__Aurum`. The check is
   in `Program.cs`; `AddAurumData` registers `AurumDbContext`, `IUnitOfWork` and the eleven
   repositories.
5. **Redis.** Reads `Redis:ConnectionString`. **If it is empty, the app refuses to start.** Compose
   fills it with `redis:6379` unless `.env` sets another. The check is in `Program.cs`;
   `AddAurumRedis` registers one `IConnectionMultiplexer`
   (StackExchange.Redis's connection to Redis) for the whole app. It connects on first use, with
   `AbortOnConnectFail` off, so a Redis that is down fails the call that needs it, not the app, and
   the client keeps trying to reconnect. StackExchange.Redis is held at 2.12.4, because the Redis
   health check package (`AspNetCore.HealthChecks.Redis` 9.0.0) is built against version 2.
6. **Sign-in.** `AddAurumAuthServices` registers `PasswordService` and `RedisSessionStore`, one each
   for the whole app.
   Then `Program.AddSessionAuthentication` sets up the `Session` sign-in scheme, handled by
   `SessionAuthenticationHandler`; the `Admin` policy (a named rule: the user's role must be Admin);
   and a fallback policy, the rule for every endpoint that names none, which requires a signed-in
   user. So a new endpoint is closed unless it is opened on purpose with `[AllowAnonymous]`. It is a
   method on `Program`, not inline, so the sign-in tests run this exact setup (section 13).
7. **The request pipeline.** `AddAurumCqrs` registers MediatR (the library that routes a request object to its
   handler), every FluentValidation validator, and the three pipeline steps. The order of those
   three lines is the order a request passes through them.
8. **App logging.** `Program.cs` registers the request-details reader (`HttpRequestContextAccessor`,
   which lives in `Aurum.Api`). `AddAurumAppLogging` registers the log queue and the log service,
   one each for the whole app, and the background job that writes queued rows to `app_logs`.
9. **Settings.** `AddAurumPricing` does steps 9 to 12. It binds six settings sections and registers the checks for each. `ValidateOnStart()`
   means a bad setting stops the app at startup, with a message naming the setting, instead of
   failing later.
10. **Pricing objects.** The circuit store, latest-price cache and price-move engine are created
    once for the whole app, because they hold state between polls. The request counter and the
    failover feed are created fresh for each poll.
11. **The three price services.** `PricingRegistration.AddPriceSource<T>` is called once per service. It sets up
    that service's web client with timeouts, retries, the request counter and the step that adds the
    service's API key (section 6).
12. **The poller.** `PricePollingService` is registered as a background job.
13. **Economic data** (`AddAurumMacro`). Binds `Macro:Fred` and checks it at startup, so a blank FRED key stops the
    app. Registers `FredClient`'s web client with the standard retry setup and `QueryKeyAuthHandler`
    for the key. It has no request counter: FRED has no monthly allowance, only 120 requests a
    minute (D-22). Then the same for `Macro:Bls` and `BlsClient`, which fetches the newest month
    of CPI and jobs figures from BLS (the Bureau of Labor Statistics) on release morning, because
    FRED posts them 40 minutes or more later (D-23). BLS takes its key in the request body, so it
    has no `QueryKeyAuthHandler`, and no request counter either: its limit is 500 requests a day.
    Binds and checks `Macro:Polling`, registers `FredImporter` (one per scope) and adds
    `MacroPollingService` as a background job. It refreshes every FRED series and the release
    calendar straight away, then every `RefreshInterval`. Between those passes it wakes for each
    calendar row: `BlsClient` a minute after a CPI or jobs release, FRED an hour after every release
    (D-26). Each pass also saves the Fed's decision days from `FomcCalendar`. Nothing is fetched
    for them, and once the last day has passed each pass logs an `FomcCalendarStale` warning (D-28).
14. **News** (`AddAurumNews`). Binds `News:Polling` and checks it at startup, so a zero or negative interval stops the
    app. Registers `RssClient`'s web client with the standard retry setup. It has no request counter,
    because the feeds have no allowance, and no base address, because each feed's full address is
    the request. Registers `NewsImporter` (one per scope) and adds `NewsPollingService` as a
    background job. It reads every feed straight away, then again `Interval` after each pass ends
    (D-29).
15. **The AI model.** `AddAurumOllama` binds `Ollama` and checks it at startup, so a missing job
    or a bad time limit stops the app. It registers the named web client `Ollama` with the standard
    retry setup: 3 minutes an attempt, 2 attempts, a fixed 2-second wait, and the web client's own
    limit 5 seconds longer than all of that, so a reply that stalls part-way can't hold the lock
    forever (D-13). It registers `OllamaClient` once for the whole app, and adds
    `OllamaStartupCheck` as a background job. The client tests call it, so they run this exact setup
    (D-30).
16. **Past moves and explanations** (`AddAurumPastMoves`, `AddAurumExplanations`). Binds `PastMoves`, registers `PastMoveSeeder` (one per scope)
    and adds `PastMoveSeedService`, which seeds the store of past moves once at startup (D-33).
    Binds `Explanations` and checks it at startup: a value outside its range, or a `PollInterval`
    that isn't positive, stops the app. Registers `ExplanationPipeline` (one per scope), adds
    `ExplanationWorker` as a background job, and registers `ExplanationWorkerState`, which the
    worker sets when a bug stops it (D-36).
17. **Health checks** (`Program.cs`). `/health` always answers "Healthy" if the process is running. `/health/ready`
    also checks it can reach Postgres and Redis, and reports "Degraded" (still a 200) once the
    explanation worker has stopped on a bug. The Redis check uses the app's own
    `IConnectionMultiplexer`, so it tests the connection the app really uses. Both addresses are
    open without signing in, so Docker and other monitors can call them.
18. **Live updates** (`Program.cs`). `AddSignalR()`, then `SignalRPriceBroadcaster` as the one `IPriceBroadcaster`
    and `SignalRExplanationBroadcaster` as the one `IExplanationBroadcaster`. There is no do-nothing
    stand-in to replace (D-19). In Development only, `AddCors` comes next. CORS (Cross-Origin
    Resource Sharing) is the browser rule that stops a page from one address reading answers from
    another, unless that other address allows it. This setup allows `http://localhost:8081`, where
    Expo's development server runs the web app, and nothing else. It allows credentials too, because
    SignalR's browser client sends them and can't connect without it (D-41).
19. **After the app is built: the order each request passes through.** Serilog's request log first,
    so a refused request (401 or 403) is still logged. In Development, the Swagger page and
    `UseCors` come next. `UseCors` has to run before the sign-in check: before some calls the browser
    sends a question of its own, "may this page call you?", and that question carries no token. Then
    `UseAuthentication` (who is this?) and `UseAuthorization` (may they do this?), before any
    endpoint. In Development the endpoint
    description at `/openapi/v1.json` is opened to everyone, because Swagger must load it before
    anyone can sign in. Then `MapHub<PriceHub>` puts the hub at `/hubs/price`, `MapControllers()`
    adds the controllers, and the two health checks are added, open to everyone.
20. **Migrations.** `MigrateAsync` applies any pending database migrations, then the web server
    starts. This is only safe with one copy of the app running; two copies migrating at once would
    clash.

### How long each object lives

This matters, because getting it wrong causes bugs that only show up under load.

| Object | Lifetime | Why |
|---|---|---|
| `TimeProvider`, `SourceCircuitStore`, `LatestQuoteCache`, `DeltaEngine`, `IAppLogQueue` | One for the whole app ("singleton") | They hold memory that must survive between polls or requests. |
| `IAppLogService<T>`, `IRequestContextAccessor` | Singleton | They hold no state, and the request details are read fresh on every call. One copy for the whole app lets the poller, the cache and other singletons log (D-25). |
| `OllamaClient` (as `IOllamaClient`) | Singleton | Its lock must be the only one in the app, so only one request reaches the graphics card at a time. A second copy would have its own lock (D-30). |
| `IConnectionMultiplexer` | Singleton | StackExchange.Redis's connection is safe to share between threads and meant to be shared. A copy per request would open a new connection to Redis each time. |
| `PasswordService` (as `IPasswordService`), `RedisSessionStore` (as `ISessionStore`) | Singleton | Neither holds request state. The store keeps everything in Redis and uses the one shared connection. |
| `ExplanationWorkerState` | Singleton | The worker writes it and the health check reads it, so both must see the one copy. |
| `SignalRPriceBroadcaster`, `SignalRExplanationBroadcaster` | Singleton | The poller is a singleton and holds the first. It keeps no state; SignalR's hub context, which it uses, is a singleton too. |
| `PriceHub` | New for every call from an app | SignalR creates a hub for each call and throws it away. Anything that must last goes in the cache, the engine or SignalR's groups. |
| `AurumDbContext`, `IUnitOfWork`, every repository, `IQuotaGovernor`, `IPriceFeed`, `FredImporter`, `NewsImporter`, `PastMoveSeeder`, `ExplanationPipeline` | One per scope ("scoped") | A `DbContext` is not safe to share between threads. A scope is one web request, one poll, one series or feed in the macro and news timers, one waiting explanation, or one batch of log rows. Everything one piece of work writes comes from its one scope, so it shares one context and one transaction (D-34). |
| Each price service class, `FredClient`, `BlsClient` and `RssClient` | New every time ("transient") | It holds a web client, and .NET recycles the network connections behind those every few minutes. |

**The singletons never hold a `DbContext`.** When they need the database (for warm-up at startup),
they create a short scope, use it, and throw it away. If you add a singleton that reads the
database, do the same.

---

## 4. One poll, from start to finish

This is the most important flow in the app. `PricePollingService` runs it once at startup and then
every `PricePolling:PollInterval` (1 minute as shipped, D-47).

It is shown at two zoom levels. The first diagram is the whole poll, with each service treated as a
black box. The second opens up the box marked ★ and shows what happens inside one service call.
Read each one from top to bottom and follow the labelled arrows.

### Zoom 1: the whole poll

```mermaid
flowchart TD
    A(["⏰ Timer fires"]) --> B["Get the list of services<br/>enabled ones, sorted by Priority<br/><i>goldapi.io → api-ninjas → metalprice-api<br/>only goldapi.io is switched on today</i>"]
    B --> C{"Any service left<br/>on the list?"}

    C -- "yes, take the next one" --> D{"Is its circuit<br/>breaker open?"}
    D -- "yes: skip it,<br/>don't call it" --> C
    D -- "no" --> E["★ Ask it for a price<br/><i>see Zoom 2</i>"]

    E --> F{"What came back?"}
    F -- "a price ✅" --> G["Save to memory<br/>latest-price cache + price-move engine"]
    G --> H["Save to database<br/>new row in price_ticks,<br/>times in price_sources"]
    H --> SEND["Send price and moves<br/>to subscribed apps<br/><i>a failure is logged, not fatal</i>"]
    SEND --> E2["Check each window's move<br/>against its threshold;<br/>save the big ones to price_events"]
    E2 --> GR["Put each saved event into a move<br/>in price_moves; queue a new move<br/>in explanations<br/><i>one transaction with the save above</i>"]
    GR --> Z(["Wait for the next timer"])

    F -- "out of allowance" --> C
    F -- "any other failure ❌" --> I["Add one failure<br/>to its breaker"]
    I --> C

    C -- "no: every service failed" --> J["Save each failure reason<br/>to price_sources"]
    J --> K{"Were ALL of them<br/>out of allowance?"}
    K -- "yes" --> L(["Sleep until the first<br/>allowance resets"])
    K -- "no" --> Z
```

Which class owns each box:

| Box | Class |
|---|---|
| Timer, the two "Save" boxes, the "every service failed" branch | `PricePollingService` |
| "Send price and moves" | `PricePollingService.TryPublishAsync` calls `IPriceBroadcaster`, which is `SignalRPriceBroadcaster` |
| "Check each window's move" | `SignificanceClassifier` decides, `IPriceEventRepository.InsertUnlessRecentAsync` saves, `PricePollingService` calls both |
| "Put each saved event into a move" | `PriceMoveGrouping.AttachAsync`, called by `PricePollingService.SaveEventsAsync` with the poll's own repositories and unit of work, inside the same transaction as the event saves (section 8, D-32) |
| "Get the list", the loop over services, the breaker checks | `FailoverPriceFeed` |
| "Is its circuit breaker open?", "Add one failure" | `SourceCircuit` |
| ★ "Ask it for a price" | `ApiNinjasSource`, `GoldApiIoSource` or `MetalPriceApiSource`, plus the layers in Zoom 2 |

**"Out of allowance" never adds a failure to the breaker.** The service is healthy; it has only
used up its requests for the month. Opening the breaker would keep it off the list even after its
allowance comes back.

### Zoom 2: inside ★, one service call

```mermaid
flowchart TD
    A["Service class sends its request<br/><i>e.g. GET v1/goldprice</i>"] --> B["Start a try<br/><i>try 1, 2 or 3</i>"]
    B --> C{"Request counter:<br/>any allowance left<br/>this month?"}
    C -- "no" --> OUT(["Return: out of allowance"])
    C -- "yes: count 1 request" --> D["Send it over the network<br/><i>this try gets 10 s</i>"]

    D --> E{"What did the<br/>service answer?"}
    E -- "402, or 429 on a plan<br/>with a monthly limit" --> F["Mark this month as<br/>refused by the service"]
    F --> OUT
    E -- "timeout, network error,<br/>408 or 5xx" --> G{"Tries left, and still<br/>under 40 s in total?"}
    G -- "yes: wait 2 s,<br/>then 4 s" --> B
    G -- "no" --> FAIL(["Return: failure"])
    E -- "any other error status<br/><i>e.g. 401 bad key, or 429<br/>from GoldAPI Pro</i>" --> FAIL
    E -- "200 OK" --> H{"Is there a price, and<br/>is it between $100<br/>and $50,000?"}
    H -- "no" --> FAIL
    H -- "yes" --> OK(["Return: the price ✅"])
```

The three round ends are the three answers Zoom 1 checks for at "What came back?".

Which class owns each box:

| Box | Class |
|---|---|
| "Start a try", the retry decision, the 10 s and 40 s limits | Polly retry and timeouts, set up in `PricingRegistration.AddPriceSource<T>` |
| "Request counter", "Mark this month as refused" | `QuotaHandler`, which calls `PostgresQuotaGovernor` |
| "Send it over the network" | .NET's `HttpClient`, after the key step adds the API key |
| "Is there a price…" | The service class and `PriceQuote.Normalize` |

**Every try is counted, including retries.** A poll where the first service needs all three tries
costs three requests from its allowance, not one.

### A worked example: the first service times out

**This needs a backup switched on, and both are off as shipped** (D-47). Here API Ninjas is on. GoldAPI is
slow and every try times out. API Ninjas answers on the first try.

| # | What happens | Zoom | Requests counted |
|---|---|---|---|
| 1 | The timer fires. The list is goldapi.io, api-ninjas. | 1 | |
| 2 | goldapi.io: breaker closed, so call it. | 1 | |
| 3 | Try 1: counter says yes, the request times out after 10 s. Wait 2 s. | 2 | goldapi.io: 1 |
| 4 | Try 2: counter says yes, times out after 10 s. Wait 4 s. | 2 | goldapi.io: 2 |
| 5 | Try 3: counter says yes, times out after 10 s. No tries left. Return: failure. | 2 | goldapi.io: 3 |
| 6 | Back in Zoom 1: "any other failure", so goldapi.io gets **one** failure on its breaker (1 of 3). | 1 | |
| 7 | api-ninjas: breaker closed. Try 1 answers 200 OK with a price of 4,412.30. | 2 | api-ninjas: 1 |
| 8 | Save to memory, then to the database. | 1 | |

That poll took about 36 seconds and spent 4 requests. It saves these two rows in `app_logs` (the
`Details` column; price and lag made up). The first is at the `Warning` level:

```
Primary goldapi.io did not serve this poll; api-ninjas did after goldapi.io -> api-ninjas.
Tick XAUUSD mid=4412.30 from api-ninjas, 640ms stale.
```

Step 6 is worth noticing: **three failed tries count as one breaker failure.** The breaker sees whole
calls, not tries. So a service that fails twice and works on the third try looks healthy to the
breaker, while it quietly costs three times the requests. The startup check in section 10 assumes the
worst case for exactly this reason.

### What the diagrams leave out

- **Warm-up, first run only.** Before the first poll, the poller loads the newest saved price into
  the cache and the last 36 hours of saved prices into the price-move engine. If either load fails,
  it logs the error and carries on. Memory then fills from the first poll.
- **Memory is saved before the database** (D-16). If the database save fails, the app still holds the
  price it fetched a moment ago.
- **Apps are told after the price is saved** (D-19), so an app never hears of a price the database
  failed to keep. The send has its own error handling: a failed send is logged and the events are
  still saved.
- **Events are saved after the send** (D-18, D-19), so a poll whose price fails to save never saves an
  event, and a failed event can't stop apps hearing the price. A later event can still start or end on
  that unsaved price, because it stays in memory. The event row holds its own copy of both prices. If
  saving an event fails, the poll's normal error handling logs it, and the next poll measures again.
- **One poll's events and their moves are saved together, or not at all** (D-32). They share one
  database transaction. If grouping fails, the events are undone too, because an event with no move
  would never be explained. The price saved before them stays. The "Price event" log lines are written
  only after the transaction is saved.
- **Successes are saved too.** Each service that was called gets its `LastSuccessAt` or `LastFailureAt`
  updated in `price_sources`. A skipped service gets nothing written, so the failure that opened its
  breaker stays visible.
- **"Every service failed" never stops the timer.** Unless every service is out of allowance, the
  next poll runs on schedule. Faults and open breakers clear in minutes, so a long sleep would only
  lose prices.

Here is the poller's loop, trimmed to show the shape:

```csharp
// src/Aurum.App.Infrastructure.Pricing/Jobs/PricePollingService.cs

using var timer = new PeriodicTimer(polling.Value.PollInterval, clock);

do   // poll once straight away, then every interval
{
    try
    {
        await PollOnceAsync(stoppingToken);
    }
    catch (AllSourcesFailedException ex)
        when (ex.AllQuotaExhausted && ex.EarliestResetsAt is { } resetsAt)
    {
        // Every service is out of allowance: sleep until the first one resets
        await Task.Delay(resetsAt - clock.GetUtcNow(), clock, stoppingToken);
    }
    catch (AllSourcesFailedException ex)
    {
        // A fault or an open breaker: wait for the next tick
        await logger.LogErrorAsync(nameof(PricePollingService), ex,
            details: "Every source failed this poll; will retry on the next interval.",
            logType: LogType.SystemLog, ct: stoppingToken);
    }
    // … shutdown and unexpected errors are also caught, so the loop never dies
}
while (await timer.WaitForNextTickAsync(stoppingToken));
```

What a healthy start and first poll save in `app_logs` (the `Details` column of each row, all at the
`Information` level):

```
Primary goldapi.io at 00:01:00: 44640 polls, up to 133920 of 150000 requests per period.
Warmed XAUUSD from stored tick: goldapi.io, observed 2026-10-06T14:12:00Z, 00:00:31 old.
Warmed XAUUSD price history: 2160 of 2160 stored ticks since 2026-10-05T02:12:31Z.
Price event XAUUSD 15m Up 0.452100% (magnitude >= 0.40%).
Tick XAUUSD mid=4412.30 from goldapi.io, 812ms stale.
```

Each switched-on backup adds a "Backup" line, which says how many days it could cover on its own. No
backup is on, so there are none here.

The "Price event" line only appears on a poll where a move crossed its threshold and was saved. It is
written once the poll's events and moves are saved, so it comes before the `Tick` line, which ends
the poll.

(The numbers above are made up to show the format.)

---

## 5. The price services

Each outside service has one class that implements `IPriceSource`:

```csharp
// src/Aurum.App.Infrastructure.Pricing/Sources/IPriceSource.cs
public interface IPriceSource
{
    string Code { get; }   // "api-ninjas", "goldapi.io", "metalprice-api"
    Task<PriceQuote> GetLatestQuoteAsync(string symbol, CancellationToken ct);
}
```

A source class does one thing: send one web request, read the answer, and turn it into a
`PriceQuote`. It does not save, cache, retry or count. Those happen above or below it.

| | `ApiNinjasSource` | `GoldApiIoSource` | `MetalPriceApiSource` |
|---|---|---|---|
| Code | `api-ninjas` | `goldapi.io` | `metalprice-api` |
| Tried | 2nd (`Priority: 2`), off as shipped | 1st (`Priority: 1`) | 3rd (`Priority: 3`), off as shipped |
| Monthly limit (setting) | 10,000, the free plan's | 150,000, my own cap: the Pro plan has no limit (D-47) | 1,000, the free plan's |
| Web address | `v1/goldprice` | `api/XAU/USD` | `v1/latest?base=XAU&currencies=USD` |
| How it sends its key | `X-Api-Key` header | `x-access-token` header | `api_key` added to the web address by `QueryKeyAuthHandler` |
| Gives buy/sell prices? | No, one price | Yes | No, one price |
| Symbols | Gold only | Any `XXXYYY` pair | Gold only |

All three follow the same steps:

1. Gold-only services check the symbol **before** sending anything, so asking for silver costs no
   request. They throw `PriceSourceException`, not `ArgumentException`, so the feed moves on to a
   service that might carry silver.
2. Send the request. A non-success status becomes a `PriceSourceException`.
3. Note the time the answer arrived (`ReceivedAt`).
4. Read the JSON. If it cannot be read, or has no positive price, throw `PriceSourceException`.
5. Read the service's own timestamp for the price (`ObservedAt`). If it is missing, use
   `ReceivedAt` and log a warning. (Using zero would make it look like a price from 1970.)
   If it is too large to be a date, for example because the service sent milliseconds instead of
   seconds, throw `PriceSourceException` so the feed tries the next service.
6. Pass everything to `PriceQuote.Normalize`.

### `PriceQuote.Normalize` — the last check before a price is trusted

```csharp
// src/Aurum.App.Infrastructure.Pricing/Sources/PriceQuote.cs

// Use the service's own middle price; if it has none, the halfway point between buy and sell;
// failing that, whichever one of buy or sell exists.
var mid = providerMid
    ?? (bid.HasValue && ask.HasValue ? (bid.Value + ask.Value) / 2m : (decimal?)null)
    ?? bid
    ?? ask
    ?? throw new PriceSourceException(sourceCode, "Response contained no usable price (no mid, bid or ask).");

// A sanity range per symbol: gold must be between $100 and $50,000 an ounce.
// This catches a figure read the wrong way up (ounces per dollar instead of dollars per ounce).
if (PlausibleMid.TryGetValue(symbol, out var band) && (mid < band.Min || mid > band.Max))
    throw new PriceSourceException(sourceCode, $"Mid {mid} for {symbol} is outside the plausible band …");

// A price dated more than 5 minutes (MaxClockSkew) after it arrived has a wrong time on it.
if (observedAt > receivedAt + MaxClockSkew)
    throw new PriceSourceException(sourceCode, $"Observed at {observedAt:O} is more than {MaxClockSkew} after …");
```

The range is wide on purpose. It is there to catch wrong units, not to judge real market moves.
Silver has a range too, $1 to $5,000, for the day a service carries it.
MetalpriceAPI's answer contains both dollars-per-ounce and ounces-per-dollar; reading the wrong one
gives about 0.0002, which this check refuses.

**The time check protects the memory.** The latest-price cache and the price-move engine keep only
prices newer than the one they hold. One price dated tomorrow would block every real price until
tomorrow. The 5 minutes allow for a service whose clock runs a little ahead.

### The three failure types

All in `Sources/PriceSourceException.cs`:

| Exception | Meaning | What the feed does |
|---|---|---|
| `PriceSourceException` | The service answered, but the answer was unusable. | Counts a circuit-breaker failure, tries the next service. |
| `QuotaExhaustedException` | This service's allowance is used up until `ResetsAt`. | Tries the next service. **No** breaker failure. |
| `AllSourcesFailedException` | No service produced a price. Has an `Attempts` list. | Thrown to the poller. |

---

## 6. What happens to one web request: the per-service pipeline

Every web request a source class sends passes through a stack of layers before it leaves the
process. `PricingRegistration.AddPriceSource<T>` builds this stack, the same way for every service. Only the
step that adds the API key differs.

```
  GoldApiIoSource.GetLatestQuoteAsync
          │  http.GetAsync("api/XAU/USD")
          ▼
  ┌─ Total timeout (TotalTimeout, 40s) ────────────────────────────────┐
  │  ┌─ Retry: up to MaxAttempts (3) tries, waits 2s then 4s ───────┐  │
  │  │  ┌─ Per-try timeout (RequestTimeout, 10s) ────────────────┐  │  │
  │  │  │   QuotaHandler  — asks the request counter first       │  │  │
  │  │  │      │                                                 │  │  │
  │  │  │   Key step      — adds the API key                     │  │  │
  │  │  │      │                                                 │  │  │
  │  │  │   The network                                          │  │  │
  │  │  └────────────────────────────────────────────────────────┘  │  │
  │  └──────────────────────────────────────────────────────────────┘  │
  └────────────────────────────────────────────────────────────────────┘
```

Read it from the outside in:

1. **Total timeout** caps the whole sequence of tries.
2. **Retry** (from the Polly library, which handles retries and timeouts) tries again after a
   timeout, a network error, a `408 Request Timeout`, or any `5xx` server error. It does **not**
   retry on an allowance problem, or on a bad answer body; those are caught higher up.
3. **Per-try timeout** gives each try its own 10 seconds.
4. **`QuotaHandler`** asks the request counter for permission. **Because it sits inside the retry,
   every try is counted separately**, which matches how the services bill. If these two were swapped,
   retries would be free in the app's count and still billed by the service, and the app would run
   out early without knowing why. `ResilienceWiringTests` exists to catch that swap (D-7, D-13).
5. **The key step** adds the API key. For MetalpriceAPI this is `QueryKeyAuthHandler`, which puts
   the key in the web address. It is done this deep down so the key never appears in anything the
   source class logs or throws.

**The layers above are finished once the reply's headers arrive.** The web client reads the body
afterwards, so it has two limits of its own (D-13):

- **Time:** `TotalTimeout` plus 5 seconds. If a service sends headers and then goes silent, the read is
  cancelled and the app tries the next service, if one is switched on.
- **Size:** 64 KB. A larger reply is refused.

Neither failure is retried, so neither spends more of the allowance. The news, FRED and BLS clients
have the same two limits, set by `AddReplyLimits`: 35 seconds each, and 1 MB, 5 MB and 1 MB.

The registration that builds this, simplified:

```csharp
// src/Aurum.App.ServiceRegistration/PricingRegistration.cs — inside AddPriceSource<T>

clientBuilder.AddResilienceHandler("price-source", (pipeline, context) =>
{
    pipeline.AddTimeout(options.TotalTimeout);           // 1. whole sequence
    pipeline.AddRetry(new HttpRetryStrategyOptions
    {
        MaxRetryAttempts = resilience.MaxAttempts - 1,   // the setting counts tries; Polly counts retries
        BackoffType = DelayBackoffType.Exponential,
        Delay = resilience.RetryBackoffBase,
        UseJitter = false,                               // must stay false (D-15)
    });
    pipeline.AddTimeout(options.RequestTimeout);         // 3. each try
});

// Registered after the line above, so it sits inside it: each retry passes through it again.
clientBuilder.AddHttpMessageHandler(sp => new QuotaHandler(/* … */));

configureAuth(clientBuilder, GetOptions);                // 5. the key step
```

`UseJitter = false` matters because Polly's web retry settings turn on random extra waiting by
default. The startup check (section 10) works out the minimum total timeout from a fixed wait
schedule; random waits would make that number wrong.

---

## 7. The request counter (quota governor)

Each price service has a monthly request limit in the settings. GoldAPI's Pro plan has no limit of its
own, so its 150,000 is a cap I chose to stop a runaway loop (D-47). The backups' limits are their free
plans' real ones. A counter that only lives in memory resets whenever the app restarts, so it could
spend a month's allowance in an afternoon of restarts. The app's counter lives in the database instead, in the `api_quota_windows` table.

**One row per service per period.** A period is a calendar month for all three services today, so
the row for GoldAPI in January 2027 has `PeriodKey = '2027-01'`.

| Column | Meaning |
|---|---|
| `SourceCode`, `PeriodKey` | Which service, which month. Unique together. |
| `RequestLimit` | The allowance, copied from settings when the row is created. |
| `RequestsUsed` | How many requests the app has sent. Only ever goes up. |
| `ProviderRejectedAt` | Set when the service itself said "you're over" (HTTP 402, or HTTP 429 when `TooManyRequestsEndsMonth` is true). |
| `PeriodStartsAt`, `PeriodEndsAt` | When the period began and when the allowance comes back. |

### How `QuotaHandler` uses it

```csharp
// src/Aurum.App.Infrastructure.Pricing/Quota/QuotaHandler.cs — simplified

var lease = await governor.AcquireAsync(sourceCode, ct);       // take one request from the allowance
if (!lease.Granted)
    throw new QuotaExhaustedException(sourceCode, lease.ResetsAt);  // never touches the network

var response = await base.SendAsync(request, ct);              // send it

if (response.StatusCode is HttpStatusCode.PaymentRequired
    || (response.StatusCode is HttpStatusCode.TooManyRequests && tooManyRequestsEndsMonth))
{
    await governor.ReportProviderRejectionAsync(sourceCode, ct);   // the service says the app is out
    throw new QuotaExhaustedException(sourceCode, status.ResetsAt);
}
```

A request that is sent and then fails is still counted. There are no refunds, because the service
counts it too.

### Why the counter uses raw SQL

`PostgresQuotaGovernor.AcquireAsync` calls `IQuotaWindowRepository.TryAcquireAsync`, which runs one
SQL statement that both checks and adds one, in a single step:

```sql
-- src/Aurum.App.Infrastructure.Data/Repositories/Quota/IQuotaWindowRepository.cs — AcquireSql, shortened
INSERT INTO api_quota_windows (... "RequestsUsed" ...) VALUES (..., 1, ...)
ON CONFLICT ("SourceCode", "PeriodKey") DO UPDATE
   SET "RequestsUsed" = api_quota_windows."RequestsUsed" + 1
 WHERE api_quota_windows."RequestsUsed" < api_quota_windows."RequestLimit"   -- still has budget
   AND api_quota_windows."ProviderRejectedAt" IS NULL                        -- service hasn't refused
RETURNING "RequestLimit" - "RequestsUsed";
```

- No row yet for this month: the `INSERT` creates it with `RequestsUsed = 1`. That is how a new month
  starts. No scheduled job is needed.
- Row exists and has budget: the `UPDATE` adds one and returns what is left. **Permission granted.**
- Row exists and is spent or refused: the `WHERE` stops the update, nothing is returned.
  **Permission refused.**

Postgres locks the row while it does this, so two requests at the same moment cannot both take the
last request. Rewriting this as "load the row in Entity Framework, check it in C#, save it" would
leave a gap between the check and the save where both could slip through. **Do not "simplify" it.**
`QuotaGovernorTests.Concurrent_acquires_never_oversubscribe` guards it.

### Reading the table

`Limit - Used` is **not** always what is left. If `ProviderRejectedAt` is set, nothing is left,
whatever the count says. A row reading "4,000 used of 150,000, rejected" is deliberate: it is the only
evidence that the app's count and the service's count disagree.

**HTTP 429 ("too many requests") means different things on different plans** (D-48). On a free plan the
month is used up, so the row is marked and the app stops asking. On GoldAPI Pro it only means "slow
down", so the app treats it as an ordinary failure: the row isn't marked, and three in a row open the
circuit breaker. Each service's `TooManyRequestsEndsMonth` setting says which one applies.

---

## 8. Memory: the circuit breaker, the latest price and the price moves

Three objects keep state in memory for the life of the process. None of them is reloaded from a
saved copy of itself; two of them rebuild from `price_ticks` at startup. The last part of this
section covers the price events made from those moves, which are the opposite: they keep nothing in
memory.

### The circuit breaker (`SourceCircuit`)

One per service, held in `SourceCircuitStore`. It stops the app calling a service that keeps
failing.

```
          3 failures in a row
 CLOSED ───────────────────────► OPEN  (service skipped, not called)
   ▲                               │
   │ next try succeeds             │ 3 minutes pass (BreakDuration)
   │                               ▼
   └──────────────────────── CLOSED again, but one failure away from OPEN
```

- Settings: `PriceFeedCircuit:FailureThreshold` (default 3) and `PriceFeedCircuit:BreakDuration`
  (default 15 minutes). `appsettings.json` sets `BreakDuration` to 3 minutes, so a failing
  service sits out two or three polls. With no backup on, there is no price during that time (D-47). It
  does not set `FailureThreshold`, so the code's default of 3 applies.
- After a break, the next normal poll is the test. One more failure re-opens it at once.
- Only failures the feed sees count: bad answers, network errors, timeouts. Running out of allowance
  does not count.
- **It starts empty on every restart, on purpose (D-14).** A failure is something this process saw
  recently. A fresh process has seen nothing, so it starts by trusting every service. The request
  counter is the opposite: a spent request stays spent.
- I wrote this instead of using Polly's circuit breaker. Polly's sits at the web-request level and
  only sees status codes. A service that answers `200 OK` with garbage looks healthy to it. This one
  sits in `FailoverPriceFeed`, where the garbage is found.

### The latest price (`LatestQuoteCache`)

Holds the newest price per symbol so `/api/v1/price/live` can answer without reading the database.

```csharp
// What a reader gets back from cache.Get("XAUUSD")
public sealed record LatestQuoteSnapshot(
    LatestQuote Value,   // the price, whether a backup supplied it, which services were tried
    TimeSpan Age,        // now − the time the service says the price was taken
    bool IsStale);       // Age > StaleAfter (default: twice PollInterval, so 2 minutes)
```

Rules worth knowing:

- **Only a newer price replaces the held one**, judged by `ObservedAt`. An older or same-time price
  is dropped quietly.
- **Age is worked out each time it is read**, never stored. It is measured from `ObservedAt` (when the
  service says the price was taken), not `ReceivedAt` (when the app got it). Otherwise a service
  that keeps sending the same old price would look fresh forever.
- It is a plain dictionary, not .NET's `IMemoryCache`, because that one throws entries away. A price
  eight hours old would then look the same as no price at all, and the age is the point.

### Price moves (`DeltaEngine`)

Works out how far the price moved over six fixed windows: 1m, 5m, 15m, 1h, 4h and 1d. The
classifier in the next part reads from this to decide which moves are big enough to save.

It keeps one `TickRingBuffer` per symbol. A ring buffer is a fixed-size list where, once full, each
new entry overwrites the oldest. Each entry is a `Sample`: the time, the middle price, and a small
number standing for the service it came from.

For each window, it works out:

```
                 window length (e.g. 1h)
        ◄──────────────────────────────────────►
  ──●───────●──────●──────●──────●──────●──────●───► time
    │       ▲                                  ▲   ▲
    │     start = last price at or            end  now
    │     before (now − 1h)                        (the clock, not the newest price)
```

1. **Start** = the last saved price at or before `now − window`. Never the first one after, which
   would quietly shorten the window.
2. **End** = the newest price.
3. Both must be close enough to where they should be: within half the window length by default
   (`DeltaEngine:ToleranceFraction = 0.5`). For the 1-hour window, the start must be within 30
   minutes of "an hour ago", and the newest price within 30 minutes of now.
4. If either rule fails, or there are not two prices, **the answer for that window is `null`, meaning
   "no answer"**. Never zero. A zero would say "the price did not move", which is a claim the app
   cannot make (D-17).

The result for one window:

```csharp
// src/Aurum.App.Infrastructure.Pricing/Deltas/DeltaSnapshot.cs
public sealed record WindowDelta(
    DeltaWindow Window,
    Sample Start, Sample End,
    decimal DeltaAbsolute,            // End.Mid − Start.Mid, in dollars
    decimal DeltaPercent,             // the same, as a percent of Start.Mid
    decimal VelocityPercentPerMinute, // DeltaPercent ÷ real minutes between Start and End
    double? Volatility,               // spread of step-to-step changes; null below 5 prices
    int SampleCount,
    bool CrossSource,                 // Start and End came from different services
    string StartSourceCode,           // e.g. "goldapi.io"; saved on events
    string EndSourceCode);
```

Each `Sample` stores only a small per-process number for its service, to keep it at 40 bytes. The
engine turns that number back into the service's code when it builds a `WindowDelta`, because an
event row needs the real code.

**With the shipped 1-minute poll, every window can have an answer.** The 1m window may still be `null` now
and then. Its newest price must be at most 30 seconds old, and its start price at most 30 seconds
earlier than "a minute ago", so one late or missed price is enough to empty it.

`CrossSource` is a warning, not a correction. Two services can disagree by a few dollars, so a move
measured across a switch from one to another may be partly that gap.

At startup the engine loads 36 hours of saved prices, not 24. The 1d window's start price can sit up
to 12 hours before "one day ago", so stopping at 24 hours would leave the 1d window empty for a day
after every restart.

### From a move to a saved event (`SignificanceClassifier`, `IPriceEventRepository`)

After each poll's price is saved, the poller asks the engine for the symbol's snapshot and passes it
to `SignificanceClassifier.Classify`. That is a plain function with no clock and no database: it
takes the six moves and the settings, and returns the events as `NewPriceEvent` records.

For each window, it fires when:

```
|DeltaPercent| >= MinPercent                                       (both prices from one service)
|DeltaPercent| >= MinPercent × CrossSourceMagnitudeMultiplier      (prices from two services)
```

A window with no answer (`null`) never fires. Neither does a window that has no entry in
`Significance:Windows`; leaving one out is how to switch it off.

Worked example with the shipped settings (5m threshold 0.25%, multiplier 2.0):

| 5-minute move | Prices from | Needed | Event? |
|---|---|---|---|
| +0.30% | one service | 0.25% | Yes, `Up` |
| +0.30% | two services | 0.50% | No |
| −0.60% | two services | 0.50% | Yes, `Down` |

Each event row also saves `ThresholdProfile` (the name of the threshold set, `default-v1`) and
`TriggeredRule`, the rule as text, e.g. `magnitude >= 0.50% (0.25% x2 cross-source)`. So an old row
still says why it fired after someone changes the numbers.

**The waiting period is checked by the database, not held in memory.** After an event, the same
symbol and window stay quiet for that window's `Cooldown`. `IPriceEventRepository.InsertUnlessRecentAsync`
does the check inside the insert:

```sql
-- src/Aurum.App.Infrastructure.Data/Repositories/Prices/IPriceEventRepository.cs — simplified
INSERT INTO price_events (...)
SELECT ...
WHERE NOT EXISTS (                       -- skip if this window already fired within the waiting period
    SELECT 1 FROM price_events
     WHERE "Symbol" = @symbol AND "WindowCode" = @window
       AND "WindowEndedAt" > @windowEndedAt - @cooldown)
ON CONFLICT ("Symbol", "WindowCode", "WindowEndedAt") DO NOTHING   -- skip an exact repeat
```

Why not remember the last event in memory, like the other objects in this section? Because a
restart would forget it. Say a 2.4% daily move fires at 10:00 and the app restarts at 10:40. The
10:45 poll measures the same daily move, but with a newer end price, so the unique rule alone would
not match and a second identical event would be saved. The database check survives the restart
(D-18).

The waiting period is measured on the prices' own times (`WindowEndedAt`), not the clock, so
replaying old prices gives the same events.

Things to know:

- **Windows inside each other each fire.** A big 1-day move usually means a big 1-hour move too, so
  one poll can save several events. They stay separate rows, and are grouped into one move (next
  section).
- **Only one copy of the app may poll.** Two copies inserting at the same moment could both pass the
  `NOT EXISTS` check. The unique rule still stops exact repeats.
- **`InsertUnlessRecentAsync` returns the new event's id**, or nothing when the waiting period or the unique rule
  held it back. Grouping needs the id. The SQL ends in `RETURNING "Id"`.

### From saved events to one move (`PriceMoveGrouping`)

One real price move saves several events: the 15-minute and 1-hour windows in one poll, then the
15-minute window again once its waiting period ends. Item 6 explains moves, not events, so each saved event is put
into a move, a row in `price_moves` (D-32).

`PriceMoveGrouping.Joins` is the rule. Like the classifier, it is a plain function with no clock and
no database. An event joins the newest move with the same symbol **and the same direction** when both
hold:

```
event.WindowEndedAt − move.LastEventAt  <= MoveJoinGap     (30 minutes)
event.WindowEndedAt − move.FirstEventAt <= MoveMaxLength   (2 hours)
```

Otherwise the event opens a new move. A move has no "closed" flag. It is closed when no event can
join it any more. Every time is the prices' own time, never the clock, so replaying old prices gives
the same moves.

Worked example with the shipped settings:

| Event ends at | Event | What happens |
|---|---|---|
| 10:00 | 15m Up and 1h Up | The first opens move A and queues it. The second joins A. |
| 10:15 | 15m Up | Joins A: 15 minutes after A's last event. |
| 10:45 | 15m Up | Joins A: exactly 30 minutes, which still counts. |
| 11:30 | 15m Up | Opens move B: 45 minutes after A's last event. |
| 11:45 | 5m Down | Opens move C: there is no Down move to join. |

`PriceMoveGrouping.AttachAsync` does the writes for one saved event:

1. Read the newest move for the event's symbol and direction from the database. Nothing is held in
   memory, so a restart doesn't lose an open move.
2. If the event joins it, move `LastEventAt` later and `StartedAt` earlier when the event needs it.
   Neither ever moves the other way, so an older event can't shrink a move.
3. Otherwise, save a new move, then a `Waiting` row in `explanations` for it. That row is the move's
   place in item 6's queue. A unique index on `explanations.MoveId` means the database refuses a second
   row for one move.
4. Set the event's `MoveId`.

Each step is a repository call: `IPriceMoveRepository` (`GetNewestAsync`, `AddAsync`,
`ExtendMoveAsync`), `IExplanationRepository.AddWaiting` and `IPriceEventRepository.SetMoveIdAsync`.
`AddAsync` saves straight away, because the waiting row needs the new move's id.

`PricePollingService.SaveEventsAsync` runs the inserts and `AttachAsync` for all of one poll's events
inside one transaction, through `IUnitOfWork.ExecuteInTransactionAsync`. `AttachAsync` has its own
transaction too, but when one is already open it joins it instead of starting a second. So either
every event, move and waiting row from the poll is kept, or none is.

That only works because the poll gets `IUnitOfWork` and every repository from its one scope and
passes them down. They share the scope's one context, so the transaction wraps every write. If
`AttachAsync` got them from a scope of its own, its writes would be saved even when the poll's roll
back. `Failed_poll_leaves_no_event_move_or_waiting_row` fails if that happens.

Things to know:

- **A move that grows after it is queued keeps its one explanation.** Events that join later are
  linked to it but don't queue another.
- **A 1-day event that opens a move sets `StartedAt` 24 hours back**, so item 6's news search is wide
  for that move.
- **Events saved before this change have no `MoveId`.** They were never grouped and won't be.

### The store of past moves (`PastMoves/`, D-33)

The explanation pipeline gives the model "similar past moves" as background. They are found by
comparing embeddings, the lists of numbers an AI model makes from a text, so two texts can be
compared by meaning. The code is in `src/Aurum.App.Application/PastMoves/`. Only the seed and the
explanation pipeline call it.

| File | What it does |
|---|---|
| `MoveFacts.cs` | The facts a text is written from: direction, size in percent, length, start time, and the macro snapshot at that time. Built by `FromDailyCloses` (a seed day) or `FromLiveMove` (a `PriceMoveDto` and its events). |
| `MoveText.cs` | `Describe(facts)`: the one way a move becomes text, for seed and live moves alike. No clock and no database. |
| `DailyPriceCsv.cs` | Reads Stooq's daily CSV. Uses only the date and the close. A row it can't read stops the import and names the line. |
| `PastMoveSeeder.cs` | One seed pass: read the file, pick the days, and for each new day get the snapshot, write the text, embed it and save it. |
| `PastMoveSeedService.cs` | Runs the seeder once at startup in the background, then stops. Never stops the app. |
| `PastMovesOptions.cs` | `PastMoves:SeedFile`, the path of the price file. |

The SQL that touches `move_embeddings` (insert, find nearest, and list the seed days already
stored) is in `IMoveEmbeddingRepository`, in the Data project. It is raw SQL, because EF can't map a
`vector` column without another package.

A text looks like this (an invented day):

```text
clustering: Gold fell 2.4% over one day. Size: large. Released the same day before the move:
consumer prices (CPI). Latest daily figures: 10-year yield 4.3%, 2-year yield 4.7%, VIX 18.3,
dollar index 121.4.
```

The VIX is an index of how much traders expect US stock prices to swing.

The seed, at each startup:

1. No file at `PastMoves:SeedFile` (`/seed/xauusd_d.csv` in the container, `ops/data/xauusd_d.csv`
   on the host): one `PastMoveSeedFileMissing` warning, and the app carries on.
2. Not every economic series has a figure from the first year of `Macro:Polling:HistoryStart`: one
   `PastMoveSeedWaiting` row. The next restart tries again.
3. Otherwise every day since `HistoryStart` whose close moved at least
   `Significance:Windows:1d:MinPercent` from the day before is embedded and saved, unless it's
   already stored for the current model or its 17:00 New York close hasn't passed yet. One `PastMovesSeeded` row says how many.
4. Any error: one `PastMoveSeedFailed` row. Saved rows stay, and the next restart carries on.

Things that will catch you out:

- **Seed and live moves must go through `MoveText.Describe`.** A second way of writing the text
  would make the search compare wording, not moves.
- **Every seed move is one day long,** and its time is an assumed 17:00 New York close.
- **The text names no news and no Fed decisions,** for seed or live moves, because seed moves can't
  have them.
- **The search only looks at rows made by the current Embed model.** Changing the model needs a new
  migration (the length is part of the column) and a re-seed.
- **A live move is added only after its explanation is saved** (next section). A move that fails
  never joins the store.

### Explaining a move (`Explanations/`, D-36)

The code is in `src/Aurum.App.Application/Explanations/`.

| File | What it does |
|---|---|
| `ExplanationWorker.cs` | The background job. At startup, then `Explanations:PollInterval` after each pass ends, it reads every `Waiting` row, oldest first, and gives each one attempt, in a new scope. |
| `ExplanationPipeline.cs` | One attempt at one row: count the attempt, gather the background, write, check, save. Then add the move to the store of past moves and tell connected apps. |
| `BackgroundBuilder.cs`, `Background.cs` | Turns the move and everything read around it into the text the model is given. Numbers the news articles from 1, and cuts the background to fit. No clock and no database. |
| `AnswerRules.cs` | The rules Ollama's shape check can't express. `Problem` returns the first one broken, or null. |
| `ExplanationOptions.cs` | `Explanations` settings (section 10). |
| `ExplanationWorkerState.cs` | Set when a bug stops the worker; `/health/ready` reads it. |
| `IExplanationBroadcaster.cs` | "Tell connected apps this explanation is ready." The SignalR version is in `Aurum.Api` (section 9). |
| `Queries/`, `Handlers/Queries/`, `Validators/` | The two read endpoints (section 12, D-37). |

One attempt, in order:

1. **Count the attempt** (`AddAttemptAsync`), saved alone before any work, so an attempt that
   crashes the app still counts. Past `MaxAttempts`, the row is marked `Failed` and nothing else
   runs.
2. **Read the move and its events.** A missing move marks the row `Failed` at once.
3. **Find similar past moves.** The move is described with `MoveText.Describe`, embedded, and the
   `SimilarMoves` nearest are read from `move_embeddings`.
4. **Build the background.** News from 8 hours before the move's start, releases and released
   figures from 4 hours before it, both read up to when the move was queued; the daily figures as
   they stood at the start; the similar moves. `BackgroundBuilder` then leaves out any release or
   released figure later than the move's first event. Cut to `BackgroundCharBudget` characters, news first. A
   cut is logged as `ExplanationBackgroundCut`.
5. **Write.** The Write job gets `explain.v1.md` and the background, and returns an
   `ExplanationAnswer`. If `AnswerRules` finds a problem, the attempt fails like an answer that
   doesn't fit.
6. **Check.** The Check job gets `check.v1.md`, the background and the answer, and returns a score,
   whether it found advice, and a reason.
7. **Decide the status.** `Published`, or `AwaitingConfirmation` when fewer than 3 articles are
   cited, the score is below `CheckPassScore`, or advice was found. `Reason` lists each.
8. **Save, in one transaction:** the `explanations` row's results, its causes and its sources. Only
   this, or `Failed`, takes a row out of `Waiting`. `ExplanationSaved` is logged.
9. **After the save,** each on its own: add a `live` row to `move_embeddings`, reusing the
   embedding from step 3, then send `ExplanationReady`. A failure is logged and the explanation
   stays saved.

What a failure does:

| Failure | Result | Logged as |
|---|---|---|
| Ollama down or slow, an answer that doesn't fit, a database error | The attempt is used; the row stays `Waiting` for the next pass. On the last attempt it is `Failed`. | `ExplanationAttemptFailed`, then `ExplanationFailed` |
| The move is missing | `Failed` at once | `ExplanationFailed` |
| A bug (any other exception) | The row stays `Waiting`, and the worker stops until the next restart. `/health/ready` reports "Degraded". | `ExplanationWorkerStopped` |
| The database fails while reading the queue, outside any attempt | Nothing changes; the next pass tries again | `ExplanationPassFailed` |

Things that will catch you out:

- **Each row needs its own scope.** A failed save leaves the explanation, causes and sources in EF's
  memory; a shared context would write them with the next row. `Failed_save_is_not_written_by_the_next_row`
  fails if the worker shares one scope.
- **An Ollama outage uses up attempts.** With the shipped settings, about 2 minutes of Ollama
  refusing connections fails every waiting row. A failed row is never retried on its own.
- **`ExplanationPipeline.IsTransient` decides what counts as outside trouble.** An exception it
  doesn't list stops the worker. A new kind of outside failure needs adding there.
- **The model cites articles by number.** The app turns the numbers back into `news_articles` ids. A
  number for an article cut from the background is refused, because the model never saw it.
- **Editing a prompt in place keeps its version** (D-30). The saved prompt text still shows what was
  sent.

---

## 9. Live updates to apps (`PriceHub`)

SignalR is the library that keeps a connection open from the server to an app, so the server can
send messages without being asked. A **hub** is the server end of that connection: a class whose
public methods an app can call. A **group** is a named list of connections the server can send to in
one go.

There is one hub, `PriceHub`, at `/hubs/price`, and one group per symbol, named `price:XAUUSD`.

**Connecting needs a signed-in user**, like every other endpoint (D-31). `PriceHub` carries
`[Authorize]`. An app sends its token as `Authorization: Bearer <token>`. A browser can't set that
header on a WebSocket (the kind of connection SignalR prefers), so on `/hubs/*` only, the app also
accepts the token in the address as `?access_token=<token>`. Anywhere else the address is not
read, because an address ends up in browser history and proxy logs. A connection with no token or
an unknown one gets a 401 and never reaches the hub. Over a WebSocket the token is checked when
the app connects, so signing out or being locked doesn't close a connection that is already open.
Nothing in the app sets SignalR to close it.

```
app                                    server
───                                    ──────
connect to /hubs/price      ─────────► the token is checked (section 13)
  ?access_token=<token>
Subscribe("xauusd")         ─────────► PriceHub.Subscribe
                                         1. match the symbol ignoring case → "XAUUSD"
                                         2. join group "price:XAUUSD"
                                         3. send the held price and moves to this app only
PriceUpdated(...)           ◄─────────

            … every poll that saves a price …

                                       PricePollingService → TryPublishAsync("XAUUSD")
                                         → SignalRPriceBroadcaster: send to group "price:XAUUSD"
PriceUpdated(...)           ◄─────────

            … each explanation that is saved …

                                       ExplanationPipeline → PublishReadyAsync("XAUUSD", id, status)
                                         → SignalRExplanationBroadcaster: send to group "price:XAUUSD"
ExplanationReady(...)       ◄─────────
```

`ExplanationReady` carries only `symbol`, `explanationId` and `status` (`Published` or
`AwaitingConfirmation`). An app fetches the text over HTTP, from item 7's endpoints. Nothing is sent
for a `Failed` row (D-36).

**The pricing code never sees SignalR.** The poller only knows `IPriceBroadcaster`, declared in
`Aurum.App.Infrastructure.Pricing/Realtime/`. The SignalR version lives in `Aurum.Api/Hubs/` and is
registered once in `Program.cs` (D-19).

**Both paths build the message the same way.** The hub on subscribe and the sender after a poll each
read `ILatestQuoteCache.Get` and `IDeltaEngine.GetSnapshot`, then call `PriceUpdate.From`. That is the
only place pricing records become app messages:

```csharp
// src/Aurum.Api/Hubs/PriceUpdate.cs
public sealed record PriceUpdate(
    string Symbol,
    QuoteMessage? Quote,                                     // null: the app holds no price yet
    IReadOnlyDictionary<string, WindowMessage?> Windows);    // always "1m" … "1d"; null = no answer
```

What an app receives, with two prices 15 minutes apart (SignalR sends property names starting
with a small letter; some fields left out):

```json
{
  "symbol": "XAUUSD",
  "quote": { "mid": 4010, "bid": null, "ask": null, "observedAt": "2026-06-01T12:00:00+00:00",
             "sourceCode": "goldapi.io", "isFallback": false, "age": "00:00:00", "isStale": false },
  "windows": {
    "1m": null, "5m": null,
    "15m": { "deltaPercent": 0.25, "deltaAbsolute": 10, "sampleCount": 2, "crossSource": false },
    "1h": null, "4h": null, "1d": null
  }
}
```

Rules worth knowing:

- **Join the group, then send.** Sending first leaves a gap in which a new price goes to the group
  before the app is in it, and the app misses it. **No test catches this order**; only the comment in
  `Subscribe` protects it (D-19).
- **The symbol is changed to its stored spelling.** Group names are case-sensitive, so without this
  `xauusd` would be its own group that never gets a price. An unknown symbol throws a `HubException`
  listing the supported ones, and the app sees that message.
- **A window with no answer is `null`, and its key is always there** (D-17). Leaving the key out would
  look like "this window isn't supported".
- **The hub reads the cache and the engine directly**, not through MediatR. A hub call is not a web
  request with a database transaction, and a query that only read the cache would be a handler that
  only passes the call on. Item 8 kept it that way (D-20).
- **The list of services tried is not sent.** `/api/v1/price/live` serves it (section 12).

Not handled yet: closing an open connection when its session ends, sending events, and more than one
server. Rarely, the subscribe message and a poll's message can arrive in either order; an app should
keep the one with the newer `observedAt`.

A web page on another address can't connect, with one exception: in Development the API allows
Expo's development server (section 3, step 18). The built web app reaches the hub through its own
address, so it needs no exception (section 15, D-41).

---

## 10. Settings

Settings come from `src/Aurum.Api/appsettings.json`, overridden by environment variables. A double
underscore in a variable name stands for a nested section, so
`PriceSources__GoldApiIo__ApiKey` sets `PriceSources:GoldApiIo:ApiKey`.

**`docker-compose.yml` passes on only the variables it lists**, not everything in `.env`. A setting
put in `.env` without a matching line there never reaches the app, and nothing warns you. The list
is: `ASPNETCORE_ENVIRONMENT` (Production unless `.env` sets it, so Swagger stays off),
`ASPNETCORE_HTTP_PORTS` (fixed at 8080), the connection string, `Redis__ConnectionString`
(`redis:6379` unless `.env` sets another), the three price-service keys, `Macro__Fred__ApiKey`, `Macro__Bls__ApiKey`, each service's `Enabled`, GoldAPI's
`MonthlyRequestLimit`, `PricePolling__PollInterval`, `PriceFeed__Resilience__MaxAttempts`,
`Ollama__BaseUrl`, the three model names (`Ollama__Jobs__Write__Model`, `Ollama__Jobs__Check__Model`
and `Ollama__Jobs__Embed__Model`), and `PastMoves__SeedFile`. Anything else is changed in `appsettings.json`, or by adding a line to
`docker-compose.yml`.

| Section | Key settings | Default | What it controls |
|---|---|---|---|
| `ConnectionStrings` | `DefaultConnection` | not set — **must be set** | The database. Compose fills it from `.env`'s `ConnectionStrings__Aurum`. `appsettings.json` has no connection string. |
| `Redis` | `ConnectionString` | not set — **must be set**; compose sets `redis:6379` | Where sign-in sessions are kept. `.env` may set `Redis__ConnectionString`; compose uses `redis:6379`, its own Redis service, when it doesn't. The compose Redis listens on 127.0.0.1:6379 only and keeps no data on disk. The sign-in rules themselves (5 failures, 8 hours and so on) are constants in `AuthConstants`, not settings. |
| `PriceSources:<Name>` | `SourceCode`, `ApiKey`, `BaseUrl`, `Priority`, `Enabled`, `MonthlyRequestLimit`, `TooManyRequestsEndsMonth`, `QuotaPeriod`, `RequestTimeout`, `TotalTimeout` | see `appsettings.json` | One entry per service. `<Name>` is a friendly key (`GoldApiIo`); `SourceCode` is what the code matches on. |
| `PricePolling` | `PollInterval`, `StaleAfter` | 1 min, unset (= 2 min) | How often to poll; when the cached price counts as old. |
| `PriceFeed:Resilience` | `MaxAttempts`, `RetryBackoffBase` | 3, 2 seconds | Tries per request, and the first wait between them. |
| `PriceFeedCircuit` | `FailureThreshold`, `BreakDuration` | 3, 3 min (`appsettings.json`; the code's own default is 15 min) | The circuit breaker. |
| `DeltaEngine` | `MaxSamplesPerSymbol`, `ToleranceFraction`, `MinSamplesForVolatility` | 8,640, 0.5, 5 | Price-move memory size and rules. |
| `Significance` | `ThresholdProfile`, `CrossSourceMagnitudeMultiplier`, `MoveJoinGap`, `MoveMaxLength`, `Windows:<code>:MinPercent`, `Windows:<code>:Cooldown` | `default-v1`, 2.0, 30 minutes, 2 hours, see below | Which moves become events, and how long a window stays quiet after one. `MoveJoinGap` and `MoveMaxLength` decide which events are grouped into one move (section 8, D-32). They are not secrets, so they have no compose line. |
| `Macro:Fred` | `BaseUrl`, `ApiKey` | `https://api.stlouisfed.org/fred/`, blank — **must be set** | FRED, for economic figures. `BaseUrl` must end in a slash, or the request path replaces `/fred`. Compose fills the key from `.env`'s `Macro__Fred__ApiKey`. |
| `Macro:Bls` | `BaseUrl`, `ApiKey` | `https://api.bls.gov/publicAPI/v2/`, blank — **must be set** | BLS, for the newest month of CPI and jobs figures on release morning (D-23). `BaseUrl` must end in a slash, or the request path replaces `/v2`. Compose fills the key from `.env`'s `Macro__Bls__ApiKey`. |
| `Macro:Polling` | `RefreshInterval`, `HistoryStart` | 6 hours, `2006-01-01` | How often `MacroPollingService` refreshes FRED. `HistoryStart` is where a series with no saved rows starts; a series that has rows re-reads from 60 days before its newest one. |
| `News:Polling` | `Interval` | 5 minutes | How often `NewsPollingService` reads the three feeds, counted from the end of the last pass. Only in `appsettings.json`: the feeds need no key, so there's no `.env` or compose line (D-29). |
| `Ollama` | `BaseUrl`, `KeepAlive`, `RequestTimeout`, `MaxAttempts`, `Temperature`, `Seed` | `http://localhost:11434` (compose: `http://ollama:11434`), `-1`, 3 minutes, 2, 0, 42 | The local AI model (D-30). `KeepAlive` `-1` means Ollama never unloads a model. `RequestTimeout` is per attempt; the total is worked out from it, 6 minutes 2 seconds with the shipped values. Local models are for this personal build; production would use a paid cloud AI service instead (D-6). |
| `Explanations` | `PollInterval`, `MaxAttempts`, `CheckPassScore`, `BackgroundCharBudget`, `SimilarMoves` | 1 minute, 3, 60, 40,000, 5 | The explanation worker (D-36). `PollInterval` is the wait after each pass, and so the gap between a failing row's attempts. A check score below `CheckPassScore` publishes with a warning. `BackgroundCharBudget` is about 10,000 of the model's word-pieces. Only in `appsettings.json`, so there is no compose line. |
| `PastMoves` | `SeedFile` | `/seed/xauusd_d.csv` | The daily gold price file the store of past moves is seeded from (section 8, D-33). Compose makes `ops/data/` on your machine readable as `/seed` in the container, and passes the setting on from `.env`. |
| `Ollama:Jobs:<Job>` | `Model`, `ContextWindow` | Write and Check: `gemma4:12b-it-qat`, 16,384. Embed: `nomic-embed-text`, 2,048 | Which model does each job, and how much text it reads at once. Compose passes on each `Model` from `.env`; `ContextWindow` is only in `appsettings.json`. |

The shipped thresholds, from `appsettings.json`. Each waiting period equals its window's length.

| Window | 1m | 5m | 15m | 1h | 4h | 1d |
|---|---|---|---|---|---|---|
| `MinPercent` | 0.15 | **0.25** | 0.40 | 0.75 | 1.25 | 2.00 |

**Only the 5m value comes from the requirements (BR-02).** The other five are placeholders until
there are real numbers for gold. There are no defaults in code: the settings reader can add windows
but not remove them, so a coded default could never be switched off.

To look up one service's settings in code, use `PriceSourcesOptions.RequireByCode(code)`. It throws if
the service is not configured. Never write a `switch` on the code with a default branch; a made-up
default allowance is worse than a crash.

### What makes the app refuse to start

These checks run before the app reports itself healthy. Each failure message names the setting to
fix.

| Check | Where |
|---|---|
| `ConnectionStrings:DefaultConnection` is empty. | `Program.cs` |
| `Redis:ConnectionString` is empty. A Redis that is set but down does **not** stop the app; see section 13. | `Program.cs` |
| An enabled service has no `ApiKey`, no `BaseUrl`, or a `MonthlyRequestLimit` below 1. | `PriceSourcesOptionsValidator` |
| A registered service has no settings entry, or two entries share a `SourceCode`. | `PriceSourcesOptionsValidator` |
| An enabled settings entry has no service class registered for its `SourceCode`. | `PriceSourcesOptionsValidator` |
| An enabled service uses `RollingThirtyDays` without a `PeriodAnchor` (the date its 30 days count from). | `PriceSourcesOptionsValidator` |
| No service is enabled, or two share the lowest `Priority`. | `PriceSourcesOptionsValidator` |
| **The first service's allowance can't pay for a whole month of polls**, counting every try. | `PriceSourcesOptionsValidator` |
| `RequestTimeout` is not positive, or `TotalTimeout` is not longer than it. | `PriceSourcesOptionsValidator` |
| `TotalTimeout` is too short for `MaxAttempts` tries plus the waits between them. | `PriceSourcesOptionsValidator.MinimumTotalTimeout` |
| `TotalTimeout` is not shorter than `PollInterval`, so one poll could still be retrying when the next starts. | `PriceSourcesOptionsValidator` |
| `PriceFeed:Resilience:MaxAttempts` is outside 1 to 5. | `[Range]` on `PriceFeedResilienceOptions` |
| `PollInterval` is not positive, or `StaleAfter` is not longer than it. | `PricingRegistration.cs` / `PricePollingOptions` |
| `FailureThreshold` is below 1, or the circuit break is not longer than `PollInterval`. | `PriceFeedCircuitOptionsValidator` |
| `MaxSamplesPerSymbol` can't hold 36 hours of prices at `PollInterval`. | `DeltaEngineOptions.BufferCoversLongestWindow` |
| A `Significance:Windows` key isn't one of the six window codes (a typo would switch that window off). | `SignificanceOptions.WindowKeysAreKnown` |
| A `MinPercent` or `Cooldown` is zero or less, or `CrossSourceMagnitudeMultiplier` is below 1. | `SignificanceOptions.ValuesAreInRange` |
| `Significance:ThresholdProfile` is empty, which includes the whole section being missing. | `[Required]` on `SignificanceOptions` |
| `MoveJoinGap` is zero or less, or `MoveMaxLength` is shorter than it. A setting left out reads as zero, so this also catches a missing one, which would open a new move for nearly every event. | `SignificanceOptions.MoveLimitsAreInRange` |
| `MoveJoinGap` is shorter than `PollInterval`, so every poll would open a new move. | `SignificanceOptions.JoinGapCoversPollInterval`, wired in `PricingRegistration.cs` |
| `Macro:Fred:ApiKey` is blank, or `Macro:Fred:BaseUrl` is missing. | `[Required]` on `FredOptions` |
| `Macro:Bls:ApiKey` is blank, or `Macro:Bls:BaseUrl` is missing. | `[Required]` on `BlsOptions` |
| `Macro:Polling:RefreshInterval` is not positive, or `HistoryStart` is not a past date. | `MacroRegistration.cs` |
| `News:Polling:Interval` is not positive. A zero wait would read every feed again and again with no pause. | `NewsRegistration.cs` |
| `Ollama:BaseUrl` is missing, or `KeepAlive` is blank. | `[Required]` on `OllamaOptions` |
| One of the three jobs is missing from `Ollama:Jobs`, a job's `Model` is blank, or its `ContextWindow` is not positive. | `OllamaOptionsValidator` |
| `Ollama:RequestTimeout` is not positive, `MaxAttempts` is below 2 (the retry library refuses zero retries), or `Temperature` is negative. | `OllamaOptionsValidator` |
| `PastMoves:SeedFile` is blank. A path with no file behind it is allowed: the seed is skipped with a warning (section 8). | `[Required]` on `PastMovesOptions` |
| `Explanations:PollInterval` is not positive. | `ExplanationsRegistration.cs` |
| `Explanations:MaxAttempts` is outside 1 to 10, `CheckPassScore` outside 0 to 100, `BackgroundCharBudget` outside 1,000 to 200,000, or `SimilarMoves` outside 1 to 20. A missing value reads as 0, so a missing section stops the app too. | `[Range]` on `ExplanationOptions` |

A missing or unreachable model does **not** stop the app. The startup check writes an
`OllamaModelMissing` or `OllamaStartupCheckFailed` row to `app_logs` instead, so prices keep working
when the AI is down.

The month check, worked through with the shipped values: 31 days ÷ 1 minute = 44,640 polls. Each
poll can take up to 3 tries, so up to 133,920 requests. GoldAPI's limit is set to 150,000, so it passes
(D-10, D-15, D-47). Neither backup could go first at this rate: API Ninjas allows 10,000 and
MetalpriceAPI 1,000. Only the first service has to pass. A switched-on backup is allowed to run out during a long outage; the counter stops it when it does.

---

## 11. The database

Postgres 17 with two add-ons, in the `timescale/timescaledb-ha` image. `docker-compose.yml` pins the exact
build, and `PostgresFixture.cs` uses the same one for the tests (D-3):

- **TimescaleDB** stores `price_ticks` split by time behind the scenes, and deletes rows older than
  30 days by dropping whole chunks at once.
- **pgvector** stores the lists of numbers AI models use to compare text, in `move_embeddings` (D-33).

`ops/db/init/01-extensions.sql` turns both on the first time an empty database starts.

| Table | One row is | Written by | Read by |
|---|---|---|---|
| `price_ticks` | One price from one service. Key is `(ObservedAt, Id)`. Kept 30 days. | `PricePollingService` | Cache and delta warm-up at startup; `/api/v1/price/history` |
| `price_sources` | One price service: name, last success, last failure and why. | Seeded in migrations; `PricePollingService` updates the times | `/api/v1/price/sources`, and people looking at the database |
| `api_quota_windows` | One service's request count for one month. | `PostgresQuotaGovernor` | `PostgresQuotaGovernor`, which `/api/v1/price/sources` also asks |
| `price_events` | A price move over one window that crossed its threshold. Not split by time, so never deleted after 30 days. Unique on `(Symbol, WindowCode, WindowEndedAt)`. `MoveId` points at its move in `price_moves`; it is empty on events saved before moves existed. | `IPriceEventRepository.InsertUnlessRecentAsync`, called by `PricePollingService`; `PriceMoveGrouping` sets `MoveId` | The same insert, for the waiting-period check; `/api/v1/events` |
| `price_moves` | One real price move, made of one or more events of one symbol and direction: `StartedAt` (earliest window start of its events), `FirstEventAt` and `LastEventAt` (the end times of its first and latest events). No "closed" flag (D-32). | `PriceMoveGrouping`, called by `PricePollingService` | `PriceMoveGrouping`, to find the newest move to join |
| `explanations` | One move's explanation, and its place in the queue. `Status` (`Waiting`, `Published`, `AwaitingConfirmation`, `Failed`), `Attempts`, `Reason`, the summary, the main cause's confidence, the check score, and what's needed to trace it: model, digest, Ollama version, both prompt versions, temperature, seed, window size, the text sent to both steps and both raw answers. All but `MoveId`, `Status` and `Attempts` are empty while it waits. **Unique on `MoveId`**, so one move never gets two. `CreatedAt` is when the move was queued; `FinishedAt` when it was saved or failed (D-36). | `PriceMoveGrouping` adds the `Waiting` row; `ExplanationPipeline` fills it | `ExplanationWorker`, for the waiting rows; `/api/v1/explanations` (D-37) |
| `explanation_factors` | One cause of one explanation: `Cause` (one of FR-2.5's ten, by its C# name), `Confidence`, `IsMain`. Unique on `(ExplanationId, Cause)`, and a partial unique index allows only one main cause per explanation. | `ExplanationPipeline`, in the save's transaction | `/api/v1/explanations`: the main cause in the list, every cause by id |
| `explanation_sources` | One cited article: `ExplanationId`, `NewsArticleId`, `Position`. Unique on `(ExplanationId, NewsArticleId)`. The title and link come from `news_articles`, not a copy. | `ExplanationPipeline`, in the save's transaction | `/api/v1/explanations`: the count for everyone, the articles by id for Admins only (D-37) |
| `move_embeddings` | One past move's text and its embedding: `MoveId` (null for a seed row), `Source` (`seed` or `live`), `OccurredAt`, `Text`, `Model`, `Embedding` (`vector(768)`). HNSW index on `Embedding` by cosine distance. **One seed row per day per model, one live row per move per model.** Not in EF's model: its migration is written by hand. | `IMoveEmbeddingRepository.InsertAsync`, called by `PastMoveSeeder` and, for live rows, `ExplanationPipeline` | `IMoveEmbeddingRepository.FindNearestAsync`, called by `ExplanationPipeline` |
| `app_logs` | One durable log entry. | `AppLogDrainService` | Nothing in code — for people |
| `macro_series`, `macro_observations` | Economic data series and their values. A release figure's `ReleasedAt` is its release's New York time (08:30 for all three today) on its publish date; a daily market figure's is empty. On release morning BLS writes the month's row and FRED's value replaces it later (D-23). | `FredImporter`, called by `MacroPollingService` | `FredImporter`, to compare before it writes; `MacroPollingService`, for each series' newest date; `/api/v1/macro/snapshot` |
| `macro_releases` | One CPI, jobs or PCE release at its publish time, or one Fed rate decision (`fomc`, 14:00 New York), in UTC. Unique on `(ReleaseCode, ScheduledAt)`. Never deleted, so a date FRED or the Fed later moves stays behind. | `FredImporter.SaveReleaseDatesAsync` and `SaveReleaseTimesAsync`, called by `MacroPollingService` | `MacroPollingService`, to decide when to wake; it skips `fomc` rows (D-26, D-28) |
| `news_articles` | One gold-related article: `Source` (the feed's code), headline, link, extract (at most 300 characters; null when the feed has none), `PublishedAt` in UTC. **Unique on `Url`, the only duplicate check**, across all feeds. `PublishedAt` is indexed for item 6's time-range search. Rows are never updated or deleted yet. | `NewsImporter`, called by `NewsPollingService` | `NewsImporter`, to find links already saved; `ExplanationPipeline`, for the news around a move (D-29); `/api/v1/explanations/{id}`, for Admins only (D-37) |
| `users` | One account: `UserName` as typed, `NormalizedUserName` (trimmed, in capitals; **unique**, so "Admin" and "admin" are one account), `PasswordHash`, `Role` (`Admin` or `User`), `Status` (`Active`, `Locked` or `Deactivated`), `FailedLoginCount` (wrong passwords in a row), `LockedUntil` (set only for an Admin's automatic lock), `DeactivatedAt` (empty again after a reactivation) and `MustChangePassword` (true while the password is one an Admin chose, D-44). **Never deleted.** | `RegisterCommandHandler`, and the sign-in, password and status handlers through `UserRepository` | `UserRepository`, `GetCurrentUserQueryHandler`, `GetUsersQueryHandler` (section 13) |
| `user_profiles` | One user's profile: `FirstName`, `LastName`, and optional `DisplayName` and `Email`. `UserId` is both the key and the link to `users`, so a user has at most one. Emails are not unique. Deleted with its user, which only the tests do (D-44). | `UserRepository.SaveProfileAsync`, called by the setup and profile handlers | `UserRepository`, with the user it belongs to (section 13) |

Sign-in sessions are not in Postgres. They are in Redis, which keeps them in memory only, so
restarting the Redis container signs everyone out (section 13).

Things that will catch you out:

- **`price_ticks` has a two-column key, `(ObservedAt, Id)`.** TimescaleDB refuses any unique index
  that leaves out the time column it splits on.
- **`price_sources` does not say which services run or in what order.** Settings decide both, and
  `/api/v1/price/sources` reports them from the settings. The table used to have `IsEnabled` and
  `Priority` columns that copied the settings. Nothing read them, and `Priority` had drifted to the
  wrong order, so both were deleted (D-20).
- **`price_events` is an ordinary table on purpose (D-18).** Do not turn it into a TimescaleDB table
  or give it the 30-day deletion. Events are the app's history and must outlive the prices.
- **A move can't be deleted while its events, its explanation or its `move_embeddings` row point at
  it.** Every link refuses the delete, and so do the links from `explanation_factors` and
  `explanation_sources`. Delete in this order: `explanation_sources`, `explanation_factors`,
  `explanations`, `move_embeddings`, the events (or clear their `MoveId`), then the move. A news
  article cited by an explanation can't be deleted either. The tests delete in that order.
- **The first migration does more than create tables.** It also turns `price_ticks` into a
  TimescaleDB table, sets the 30-day deletion, and adds the GoldAPI row. Read it before adding a
  migration that touches `price_ticks`.
- **Every timestamp comes from the injected clock.** `AurumDbContext` takes a `TimeProvider` and uses
  it to fill `CreatedAt` and `UpdatedAt`. A new row keeps a `CreatedAt` its repository already set,
  and gets the same `UpdatedAt`. Only `AppLogRepository` does this, so `app_logs.CreatedAt` is when
  the log call ran, not when the drain saved it. Raw SQL skips all of this, so raw SQL must pass those two values
  itself, as `IQuotaWindowRepository` and `IPriceEventRepository` do. The app's own SQL never uses the SQL
  `now()` function. The two migrations that add `price_sources` rows do use it, because a migration
  runs outside the app and the app's clock can't reach it.
- **The two add-ons are listed in two places**: `ops/db/init/01-extensions.sql` and
  `AurumDbContext.OnModelCreating`. That works because the first file runs first, and the
  migration skips an add-on that already exists. The app's database user is a superuser (a user with
  full rights) today. A less powerful user could not turn on pgvector itself, so the first file must
  stay.

### Running `dotnet ef` by hand

`dotnet ef` is the command-line tool for migrations. Run it from the repository root, with no
`--startup-project`:

```bash
dotnet ef migrations add <Name>       --project src/Aurum.App.Infrastructure.Data
dotnet ef migrations list             --project src/Aurum.App.Infrastructure.Data
dotnet ef migrations script --idempotent --project src/Aurum.App.Infrastructure.Data
dotnet ef database update             --project src/Aurum.App.Infrastructure.Data   # rarely needed: the app migrates at startup
```

`AurumDbContextFactory` finds the connection string. It uses the first of these that is set:

1. `ConnectionStrings__Aurum`, exported in the terminal.
2. `AURUM_DESIGN_CONNECTION` in `.env`.
3. `ConnectionStrings__Aurum` in `.env`.

**Commands that connect to the database, such as `database update`, need the second one.** The third
says `Host=postgres`, a name that only works inside Docker. `AURUM_DESIGN_CONNECTION` points at the same
database as `Host=localhost`.

---

## 12. The read endpoints, the request pipeline and app logging

Every web request to a controller takes this path:

```
Web request
  → Serilog request log             one console line per request, written when the reply leaves
  → UseCors                         Development only: lets Expo's development server call the API
  → UseAuthentication               reads the token, finds its session in Redis (section 13)
  → UseAuthorization                no sign-in → 401; Admin-only and not an Admin → 403;
                                    first-login setup not done → 403 (D-44)
  → Controller                      thin: builds a command or query, calls _mediator.Send()
  → LoggingBehavior                 times it, writes a row to app_logs (Warning if over 500ms)
  → ValidationBehavior              runs the FluentValidation rules; throws if any fail
  → TransactionBehavior             commands only: wraps the handler in one database transaction
  → Handler                         the actual logic; gets DTOs from repositories and returns them
  → ApiResponse<T>                  the one response shape every endpoint returns
```

The steps before the controller are set up in `Program.cs` (section 3, step 19). The three
behaviors (`LoggingBehavior`, `ValidationBehavior`, `TransactionBehavior`) are in
`src/Aurum.App.Application/Common/Behaviors/`. They run in the order `AddAurumCqrs` registers them.
`TransactionBehavior` saves a command's changes only after its handler returns, which is why the
user commands lock rows first (section 13).

### The four read endpoints (item 8, D-20)

All four only read what the app already holds. **None of them asks a price service for anything**,
because every request to a service spends part of a monthly allowance and an app can reload these
as often as it likes. All four need a signed-in user: their controllers carry `[Authorize]`, and a
call with no token or an unknown one gets a 401 (section 13). `symbol` is optional everywhere and
means `XAUUSD` when left out.

| Address | Handler reads | Answer |
|---|---|---|
| `GET /api/v1/price/live?symbol=` | `ILatestQuoteCache` | `LivePriceDto`: the price, `AgeSeconds`, `IsStale`, `IsFallback`, and the services tried (empty for a price loaded at startup). **503** with `ErrorMessages.NoPriceMessage` when nothing is held. |
| `GET /api/v1/price/history?symbol=&from=&to=&limit=&cursor=` | `price_ticks` | Saved prices, oldest first, from `from` up to but not including `to` (`to` left out means now). **400** when `from` is older than `PriceTickConstants.Retention` (30 days). |
| `GET /api/v1/events?symbol=&window=&minPercent=&limit=&cursor=` | `price_events` | Saved events, newest first. `minPercent` is compared with the size of the move, so a fall counts the same as a rise. |
| `GET /api/v1/price/sources` | settings, `price_sources`, `SourceCircuitStore`, `IQuotaGovernor` | Every configured service in priority order, switched-off ones included, with its breaker and requests used, limit, remaining and reset time. |

The handlers are in `Aurum.App.Application/Prices/`. The live price follows the same rule as
the hub: the controller only passes the request on, and the handler reads the cache.

```csharp
// src/Aurum.Api/Controllers/PricesController.cs — GetLive, trimmed
symbol ??= SupportedSymbol.Gold;                                // no symbol means gold
var price = await mediator.Send(new GetLivePriceQuery(symbol), ct);

var response = price is null
    ? ApiResponse<LivePriceDto>.CreateError(ErrorMessages.NoPriceMessage, StatusCodes.Status503ServiceUnavailable)
    : ApiResponse<LivePriceDto>.CreateSuccess(price);
return StatusCode(response.StatusCode, response);
```

Rules worth knowing:

- **Long lists come in pages, using a bookmark rather than a page number.** The bookmark (`Cursor`)
  is the last row's time and id, sent as a text string. The next page starts strictly after it,
  comparing the time first and the id when two rows share a time. A page holds 50 rows by default
  and never more than 500; a bigger `limit` is cut down, not refused. `NextCursor` is null on the
  last page. A page number would skip or repeat rows whenever a new row arrives between two pages.
- **"Remaining" is 0 once a service has turned the app away**, whatever the count says (section 7).
- **`/sources` only asks the request counter about switched-on services.** A switched-off one may be
  half set up, so its `Quota` is null. `Circuit` is null for a service in the settings with no code
  behind it.
- **The symbol is matched with `SupportedSymbol.Find`**, ignoring case, and then compared exactly
  in the database so the `(Symbol, ObservedAt)` index is used.
- **A request the caller cancels is not logged as an error.** The controllers let the cancellation
  through instead of answering 500.
- **Not handled:** caching responses, a bookmark reused with a different symbol or range (it starts from that point), and a malformed
  date such as `from=yesterday`, which gets the web framework's own error format instead of
  `ApiResponse`.

`docs/best-practices-api.md` holds the full rules for controllers, handlers, validators and their tests.

### The economic-figures endpoint (Phase 2 item 1, D-27)

`GET /api/v1/macro/snapshot?asOf=` returns the newest saved figure of each series in
`FredSeries.All`, as it was known at `asOf`. Left out, `asOf` means now. Like the price endpoints, it
needs a signed-in user, only reads the database and never calls FRED or BLS; `MacroPollingService`
fills the tables.

| Series kind | Counted as known at `asOf` when | `AgeDays` counts from |
|---|---|---|
| Release (CPI, jobs, PCE) | `ReleasedAt` is at or before `asOf` | `ReleasedAt` |
| Daily market figure (yields, VIX, the dollar index) | `ObservedOn` is before `asOf`'s New York date, because a day's figure isn't final until that day ends | `ObservedOn` |

- **This is what stops a figure from the future.** The explanation pipeline passes a move's start
  time, so a CPI figure published after the move can't be used to explain it.
- Rows with no value (FRED's `"."`) are skipped, so the row before them is returned.
- A series with no qualifying row is left out, not returned as empty.
- `AgeDays` is worked out in the handler only, so the endpoint and item 6's prompt can't disagree.
- **400** when `asOf` is in the future, checked against the injected clock.

The code is in `Aurum.App.Application/Macro/`.

### The explanation endpoints (Phase 2 item 7, D-37)

Both only read what `ExplanationWorker` saved (section 8). They need a signed-in user, and they
never call Ollama.

| Address | Answer |
|---|---|
| `GET /api/v1/explanations?symbol=&status=&limit=&cursor=` | `ExplanationListItemDto`s, every status, newest queued first. `status` is an `ExplanationStatus` value, matched exactly. Paged like `/api/v1/events`. |
| `GET /api/v1/explanations/{id}` | `ExplanationDto`: the list item's fields, plus attempts, the causes (main first), the sources (in cited order), `SourceCount` and the run's settings. **404** when no row has that id. |

Rules worth knowing:

- **Only an Admin gets the sources.** The controller passes `User.IsInRole(UserRoles.Admin)` from
  the session's claims as `IncludeSources`. For anyone else `Sources` is empty, `SourceCount` is
  still filled, and `news_articles` isn't read (D-29).
- **The order is `CreatedAt`, the time the move was queued, then `Id`.** `FinishedAt` can't be
  used: a `Waiting` row has none. The bookmark's time is the reply's `QueuedAt`.
- **`LargestDeltaPercent` comes from the move's events**, the highest for a rise and the most
  negative for a fall. A move has no size of its own. It is null if no event points at the move.
- **A `Waiting` row comes back with its result fields null.**
- **The saved prompts and raw answers are never returned.** Read them from the database.

The code is in `Aurum.App.Application/Explanations/` (`Queries/`, `Handlers/Queries/`,
`Validators/`), and the two reads are `GetPageAsync` and `GetByIdAsync` on `IExplanationRepository`.

### App logging

`IAppLogService<T>`, in `src/Aurum.App.Logging/`, writes rows to `app_logs` without making the
caller wait for the database. Every class in the app logs through it, web requests and background
jobs alike. Only the queue and its background writer use .NET's ordinary `ILogger<T>`, because the
log can't report its own failure through itself (D-25):

```
caller (request or job)            background
───────────────────────            ──────────
AppLogService.LogAsync
   │ builds a NewAppLog row,
   │ fills user, address, request id
   ▼
AppLogQueue (holds up to 10,000) ──► AppLogDrainService
   full? drops the new row,            reads rows, saves them in batches of up to 100
                                       through IAppLogRepository, one scope per batch
   warns at 1st, 10th, 100th drop      a failed batch is logged to the console and dropped
```

- The queue is a singleton. A per-request queue would be thrown away with its rows when the request
  ended.
- `HttpRequestContextAccessor` fills in the user and request details. Outside a web request (for
  example, in the poller) it returns empty values instead of failing.
- Every row has a `Level`: `Information`, `Warning` or `Error`. `LogErrorAsync` always writes
  `Error`. Web requests write `LogType` `ActionLog`, and background jobs write `SystemLog`. Three
  sign-in events write `SecurityLog` at `Warning`: `InvalidSession` (a token that matched no
  session), `AccountAutoLocked`, and `AllSessionsEnded` (an Admin signed everyone else out)
  (section 13).
- The `UserId` column is filled from the signed-in user, so a row from a signed-in request says
  who made it. Rows from sign-in itself, and from requests with no token, have none.
- `Action` is a short fixed name, such as `GetLive` or `BudgetExhausted`, so rows can be grouped.
  The readable message is in `Details`.
- **Nothing reaches the console**, so `docker logs` doesn't show the poller. Look in `app_logs`.
- **While Postgres is down, rows are lost.** The background writer can't save the batch, and only its
  console line about the loss remains. Nothing deletes old rows yet either.
- **Stopping the app saves the queued rows first.** A save already running is allowed to finish. If
  the database hangs, Docker stops the app after 10 seconds and the unsaved rows are lost.
- `AppLogService` cuts every text field to its column size from `AppLogColumnLengths`. One value
  that is too long would fail the whole batch, and every row in it would be lost.

---

## 13. Signing in (D-31)

Every endpoint needs a signed-in user except five: signing in, registering, the two health checks,
and the endpoint description in Development. An app signs in with a user name and password and
gets a token back. It sends the token with every later request. The server keeps a session for
each token in Redis, and the session ends after 8 hours with no request.

The token is opaque: a random string that means nothing by itself, not a signed document such as a
JWT (JSON Web Token). That keeps every session in one place the server controls, so locking a user
or changing a password ends their sessions at once.

### Where each piece lives

| Piece | Where | What it does |
|---|---|---|
| Accounts | `users` table, `User` entity, `UserRepository` | One row per account. Never deleted (section 11). |
| Profiles | `user_profiles` table, `UserProfile` entity, `UserRepository` | The person behind the account: names and an optional email (D-44). |
| Password hashing | `Infrastructure.Auth/Passwords/PasswordService.cs` | ASP.NET's `PasswordHasher<object>`: PBKDF2, a slow hash with a random salt. |
| Sessions | `Infrastructure.Auth/Sessions/RedisSessionStore.cs` | Creates, checks, extends and ends sessions in Redis. |
| Checking each request | `Aurum.Api/Auth/SessionAuthenticationHandler.cs` | Reads the token and marks the request as its user. |
| The rules | `Program.AddSessionAuthentication` | Sign-in and finished setup needed everywhere by default; the `Admin` policy for Admin-only actions. |
| The endpoints | `SessionsController`, `UsersController` | Thin, like every controller. The logic is in `Application/Sessions/` and `Application/Users/`. |

What Redis holds, for one user with two sessions:

```
aurum:session:{sha256 of token A}   → {"UserId":7,"Role":"User","SetupPending":false}   expires 8 h after the last request
aurum:session:{sha256 of token B}   → {"UserId":7,"Role":"User","SetupPending":false}   expires 8 h after the last request
aurum:user-sessions:7               → set { hash A, hash B }                              never expires
```

- **Only the token's SHA-256 hash is stored**, as hex. SHA-256 is a one-way fingerprint, so
  someone who reads Redis can't turn a key back into a token that works.
- **The per-user set has no expiry**, so it can't vanish while a session in it is still alive. If it
  did, "end all this user's sessions" would miss one. Entries for sessions that have expired are
  removed at the user's next sign-in.
- A token is 32 random bytes, written in base64url (letters, digits, `-` and `_`, safe in an
  address).

### The sign-in and user endpoints

User ids, the session's hash and the caller's role always come from the signed-in request, never
from the request body, so a caller can't act as someone else by sending another id.

| Address | Who may call | Answer |
|---|---|---|
| `POST /api/v1/sessions` | Anyone | Body `userName`, `password`. **201** with the token and `expiresAt`. **401** for every refusal, with one message, so the reply never says whether the name exists or why it failed. |
| `DELETE /api/v1/sessions/current` | Signed in, also during setup | Ends this session only; the user's others stay. **200**. |
| `DELETE /api/v1/sessions` | Admin | Ends every session of every user, other Admins and the caller's other devices included, but keeps the one that sent the request (D-38). **200**. Writes an `AllSessionsEnded` warning row. |
| `POST /api/v1/users` | Anyone while there are no users; an Admin after that | Body `userName`, `password`, `role` (optional; `User` if left out). **201** with the new user. The first account becomes Admin whatever role it asks for, so someone can manage the rest. After that: **401** with no sign-in, **403** signed in but not an Admin, **409** name already in use (ignoring case). The password is temporary for every account but the first (D-44). |
| `GET /api/v1/users` | Admin | **200** with every user, oldest first, each with the same fields as `/users/me`. Not paged: there are a handful of accounts. |
| `GET /api/v1/users/me` | Signed in, also during setup | **200** with id, name, role, status, creation time, `mustChangePassword`, and `profile` (null until it's filled in). |
| `PUT /api/v1/users/me/setup` | Signed in, only while setup is pending | Body `newPassword`, `profile`. **200**, and every other session of the user ends. **400** when the new password is the temporary one. **409** when the account is already set up. |
| `PUT /api/v1/users/me/profile` | Signed in | Body `firstName`, `lastName`, and optional `displayName` and `email`. Creates or replaces the profile. **200**. |
| `PUT /api/v1/users/me/password` | Signed in | Body `currentPassword`, `newPassword`. **200**, and every other session of the user ends. **400** when the current password is wrong. |
| `PUT /api/v1/users/{id}/password` | Admin | Body `newPassword`, a temporary password. **200**, and every session of that user ends. **404** for no such user. |
| `PUT /api/v1/users/{id}/status` | Admin | Body `status`: `Active`, `Locked` or `Deactivated`. **200**. **404** for no such user. **409** when it would lock or deactivate the only active Admin, or lock or deactivate a user who is already deactivated. `Active` brings a deactivated user back. |

Any of them can also answer **400** when an input check fails: a missing name, an email that isn't
one, or a new password shorter than 12 or longer than 128 characters. Register can't use `[Authorize]` for its
"Admin after the first user" rule, because the rule depends on whether the table is empty, so its
handler decides and returns `Forbidden`. The controller turns that into 401 or 403. A 401 or 403
from the sign-in rules themselves comes from ASP.NET, with no `ApiResponse` body; a 401 carries
`WWW-Authenticate: Bearer` to say which kind of sign-in is expected.

Every user command returns a `UserCommandOutcome` (`Done`, `NotFound`, `Forbidden`, `NameTaken`,
`WrongPassword`, `LastActiveAdmin`, `Deactivated`, `SetupNotNeeded`, `SamePassword`), and register
wraps it in `RegisterResult` with the new user. A refusal is a result, not an exception, so the controller picks the status
code and the transaction still commits.

### What happens on sign-in

`SignInCommandHandler`, inside the database transaction `TransactionBehavior` opens:

1. **Load the user and lock its row** (`GetByUserNameForUpdateAsync`, a `SELECT … FOR UPDATE`). The
   row stays locked until the transaction ends. The name is matched trimmed and in capitals.
2. **Unknown name:** hash the password anyway, then refuse. Hashing takes about as long as checking
   a real password, so the reply time doesn't give away that the name doesn't exist.
3. **An Admin's automatic lock whose time has passed is lifted:** the status goes back to `Active`
   and the failure count to 0.
4. **Check the password before the status.** Refusing a locked account then takes as long as a
   wrong password, so the timing doesn't say the account is locked.
5. **Not `Active` (locked or deactivated):** refuse. Failures while locked aren't counted.
6. **Wrong password:** add one to `FailedLoginCount` and refuse. At 5 in a row, lock the account.
   An Admin's lock lasts 15 minutes (`LockedUntil`), so the only Admin can't be shut out for good.
   Anyone else's lasts until an Admin unlocks it. Locking also ends every session the user has and
   writes an `AccountAutoLocked` warning row.
7. **Right password:** set the failure count to 0, create the session in Redis, and return the
   token. The session also records whether first-login setup is pending.

The handler returns `null` for every refusal, not an exception. An exception would roll back the
transaction, and with it the failure count, so the five-failure lock would never happen.

**The session is written to Redis before the transaction commits.** If the commit then fails, the
reply is a 500 and the client never sees the token, so the session can't be used. It expires on its
own after 8 hours.

### What happens on every other request

`SessionAuthenticationHandler` runs before any endpoint:

1. Read the token from `Authorization: Bearer <token>`. On `/hubs/*` only, also accept
   `?access_token=<token>`, because a browser can't set headers on a WebSocket.
2. **No token:** carry on as anonymous. The rules then refuse with 401 unless the endpoint has
   `[AllowAnonymous]`.
3. **A token:** hash it and look up the session with `GETEX`, a Redis command that reads a key and
   restarts its expiry in one step. So every request pushes the 8-hour limit back, and the session
   can't expire between the read and the restart.
4. **No session:** 401, and a `SecurityLog` warning row `InvalidSession`. The row holds nothing that
   identifies the token: not the token, its hash or the header.
5. **A session:** the request is marked as that user, with three claims (facts attached to the
   signed-in request): `NameIdentifier`, the user id; `Role`; and `sid`, the session's hash, never
   the token. `SessionClaims` reads them back for the controllers. Sign-out uses `sid` to end only
   this session. While setup is pending, the request gets a `setup_pending` claim instead of `Role`
   (below).

The role is copied into the session at sign-in, so the `Admin` policy needs no database read.
Changing a user's role would not reach sessions already open, but no endpoint changes roles yet.

### Lock, unlock, deactivate and password changes

| Command | What changes | Sessions ended |
|---|---|---|
| `SetUserStatusCommand` to `Locked` | Status, `LockedUntil` cleared (a lock set by hand never runs out) | All of the user's |
| `SetUserStatusCommand` to `Deactivated` | Status, `DeactivatedAt` set. After this only `Active` is accepted; `Locked` and `Deactivated` get 409 | All of the user's |
| `SetUserStatusCommand` to `Active` | Unlocks or reactivates. Status, `LockedUntil` and `DeactivatedAt` cleared, failure count 0. The password stays the same | None (a locked or deactivated user has none) |
| `SetUserPasswordCommand` (Admin) | New hash, `MustChangePassword` true. Works on a deactivated user too | All of the user's, so whoever knew the old password is signed out everywhere |
| `ChangeOwnPasswordCommand` | New hash, after the current password is checked | All but the caller's own session |
| `CompleteSetupCommand` | New hash, `MustChangePassword` false, and the profile | All but the caller's own session |
| `SignOutEveryoneCommand` (Admin) | Nothing in `users`; it locks every row | Every user's, but the caller's own session |

**The last active Admin can't be locked or deactivated**, or nobody would be left to unlock anyone.
The handler counts active Admins before changing anything.

### First-login setup and profiles (D-44)

A password an Admin chose is temporary. `users.MustChangePassword` is true after an Admin creates the
account or sets its password. It goes back to false when the user finishes setup.

1. **Sign-in** copies the flag into the session in Redis, as `SetupPending`.
2. **`SessionAuthenticationHandler`** gives each request from that session a `setup_pending` claim and
   no role.
3. **The rules in `Program.AddSessionAuthentication`** refuse a request with that claim with a 403.
   The exceptions are the three endpoints marked `[AllowDuringSetup]`: `GET /users/me`,
   `PUT /users/me/setup` and `DELETE /sessions/current`.
4. **`CompleteSetupCommandHandler`** locks the user's row, checks the flag, saves the new password and
   the profile, and ends the user's other sessions. Last, `FinishSetupAsync` clears `SetupPending`, so
   the same token now works everywhere.

- **The check is in the default rule, the fallback rule and the `Admin` policy.** `[Authorize]` uses
  the default rule, so a check in the fallback alone would block nothing.
- **There is no role during setup** because `POST /users` is open and trusts the role claim alone.
- **`FinishSetupAsync` writes only if the session still exists**, so it can't bring back one that has
  just been signed out.
- **Setup never asks for the current password**, so it must refuse an account that isn't waiting for
  it (409). Otherwise anyone holding a session could change that account's password.

`SaveProfileAsync` adds or replaces the profile in one SQL statement, so two first saves at once can't
clash. Names are trimmed, and a blank display name or email is saved as empty. Setup and
`PUT /users/me/profile` share one validator, `UserProfileValidator`.

### Why the commands lock rows first

`TransactionBehavior` saves a handler's changes only after the handler returns. So "set the status
to Locked, then end the sessions" leaves a gap. A sign-in running at the same moment still reads
the old `Active` row, and adds a new session after the old ones were ended. The locked user would
then hold a working token.

Two kinds of database lock close the gaps:

- **The user's row** (`SELECT … FOR UPDATE`). Sign-in and every command that ends sessions load the
  user this way first. The second one to reach the row waits until the first commits. So a sign-in
  under way either finishes first, and its session is then ended, or it waits and then sees the
  new status or password.
- **The user-administration lock** (`pg_advisory_xact_lock`, a named lock in Postgres that holds no
  row and is released when the transaction ends). `RegisterCommand` and `SetUserStatusCommand`
  take it first. Without it, two registers on an empty table could both find it empty and both
  become Admin. And two Admins could each lock the other at once: each would count two active
  Admins, and the result would be none.

`SetUserStatusCommand` always takes the administration lock before the row lock.
`SignOutEveryoneCommand` does the same, then locks every row in `Id` order
(`GetAllIdsForUpdateAsync`). Taking them in one fixed order means two commands can't each hold one lock while waiting for the other (a
deadlock). `UserRepositoryTests` checks that a second writer really waits for each lock.

### Keeping passwords and tokens out of the logs

The raw token exists in two places only: the sign-in reply and the request that carries it.

- Commands and request bodies that hold a password or token override `ToString()`. A C# record
  prints every property by default, so without this a logged command would print the password.
  `SessionDto` does the same for the token.
- Validators use fixed messages, never `{PropertyValue}` (FluentValidation's way of putting the
  value into the message). The message reaches both the 400 reply and the logged exception.
- Sign-in log rows don't carry the user name either: a name field often holds a mistyped password.
- Lock, unlock, deactivate and password changes each write an ordinary success row with the user id
  and outcome.
- `TokenNeverLoggedTests` registers, tries a wrong password, fails an input check, signs in, calls a
  protected endpoint, connects to the hub with `?access_token=`, saves a profile, takes a second user
  through setup, changes the password, signs out and tries the hub again with the ended token. Then
  it checks that no `app_logs` row holds the token, any of the six passwords or either email. The last hub attempt matters: a good hub connection writes no log row,
  so only the refused one can show a token leaking from the address into the log.
- **Keep Serilog's `Microsoft.AspNetCore` level at `Warning` or above.** At `Information` the
  framework's own request lines print full addresses to the console, hub tokens included.

### What sign-in does not handle

- **Limits by address.** Anyone who knows a user name can lock that account with five wrong
  passwords, which also signs its owner out.
- Refresh tokens (a second token for getting new ones), multi-factor sign-in, sending or checking
  email, resetting a forgotten password without an Admin, and tenants (separate groups of users).
- Wrong current passwords on `PUT /users/me/password` aren't counted toward a lock.
- A body with a missing field gets ASP.NET's own 400 format, not `ApiResponse`.
- **If Redis is down, any request that carries a token gets a 500**, and so does a sign-in with the
  right password (or a fifth wrong one, which has to end sessions). Requests with no token still
  reach the open endpoints, and `/health/ready` reports Redis as unhealthy.
- Changing a user's role: there's no endpoint for it.

---

## 14. Tests

Everything is in `src/Aurum.Api.Tests`. Run them with `dotnet test`. **Docker must be running**,
because many tests start a real Postgres container, and the sign-in tests a real Redis container,
using Testcontainers (a library that starts Docker containers from test code).

```
Aurum.Api.Tests/
├── Infrastructure/            ← shared test helpers
│   ├── PostgresFixture.cs     ← starts one TimescaleDB container, migrates it once; scopes, clearing, SQL checks
│   ├── TestEvents.cs          ← builds a gold NewPriceEvent for one window, and the PriceEventDto it stores as
│   ├── RedisFixture.cs        ← starts one Redis container, the same image compose runs
│   ├── ScriptedPriceSource.cs ← a fake price service that returns what the test says
│   ├── ScriptedPriceFeed.cs   ← a fake feed, for poller tests
│   ├── CountingHandler.cs     ← a fake network that counts requests
│   ├── ListAppLog.cs          ← a stand-in log service that keeps each row so a test can check it
│   ├── RecordingBroadcaster.cs ← a fake sender that remembers each send, and can look or throw
│   ├── RecordingExplanationBroadcaster.cs ← the same for "explanation ready" messages
│   ├── TickReplay.cs          ← turns the hand-written replay file into prices and feeds them in
│   ├── AurumApiFactory.cs     ← the whole API from Program.cs, with no timers and no real services
│   ├── FakeOllamaClient.cs    ← a stand-in AI client that answers what the test sets up
│   ├── FailingTickSaveInterceptor.cs        ← makes the save of one chosen price fail
│   ├── FailingExplanationSaveInterceptor.cs ← makes any save of a new explanation fail
│   ├── ExplanationSeeder.cs   ← queues, publishes and fails explanations, with their moves, events and articles
│   └── …
├── Modules/Pricing/           ← one test class per production class, roughly
├── Modules/Macro/             ← FredClientTests and BlsClientTests, with real answers saved as files; FredImporterTests; FredReleaseTests; FomcCalendarTests; MacroPollingServiceTests
├── Modules/News/              ← RssClientTests, with one real answer from each feed saved as a file; GoldNewsTests; NewsImporterTests; NewsPollingServiceTests
├── Modules/AI/                ← OllamaClientTests, OllamaOptionsValidatorTests, OllamaAnswersTests, PromptTemplateTests, OllamaStartupCheckTests
├── Modules/Explanations/      ← the explanation repository and reads, BackgroundBuilder, AnswerRules, the pipeline, the worker and its health check
├── Modules/PastMoves/         ← DailyPriceCsvTests, MoveTextTests, MoveEmbeddingRepositoryTests, PastMoveSeederTests
├── Modules/AppLogs/           ← the log service's field cutting, and the background writer
├── Modules/Auth/              ← PasswordServiceTests, RedisSessionStoreTests, SessionAuthenticationHandlerTests, AuthEndpointsTests, EndpointAuthorizationTests, TokenNeverLoggedTests
├── Modules/Users/             ← UserRepositoryTests, including the tests that a second writer waits for each lock
├── Controllers/               ← one file per controller, plus CancelledRequestTests for all of them; the mediator is faked
├── Handlers/                  ← one file per command or query handler
├── Validators/                ← one file per input check
└── Common/                    ← the paging bookmark, the page-size rules, the pipeline steps, CorsTests, and the
                                 three boundary tests, which fail when code uses something it shouldn't
```

| Needs Docker (real Postgres, Redis or both) | No container, runs in milliseconds |
|---|---|
| `QuotaGovernorTests`, `QuotaHandlerTests`, `SchemaTests`, `ResilienceWiringTests` | `SourceCircuitTests`, `FailoverPriceFeedTests` |
| `PricePollingServiceTests`, `PollRollbackTests`, `PriceEventRepositoryTests`, `QuotaWindowRepositoryTests`, `AurumApiFactoryTests` | `LatestQuoteCacheTests`, `DeltaEngineTests`, `DeltaEngineReplayTests`, `TickRingBufferTests` |
| `PriceMoveGroupingDatabaseTests` (which move an event lands in, one waiting explanation per move, the open move found after a restart, the rollback) | `PriceMoveGroupingTests` (the joining rule: nested windows, exactly at and past the gap and the length limit, a 1-day event after a gap, a fall after a rise) |
| `LatestQuoteCacheWarmupTests`, `DeltaEngineWarmupTests` | `PriceQuoteTests`, `SignificanceClassifierTests`, the `*OptionsTests` classes |
| `FredImporterTests`, `NewsImporterTests` | `FredImporterReleasedAtTests` (a series takes its release's time), `FredReleaseTests` (08:30 New York in winter and summer; each release series in exactly one release), `FomcCalendarTests` (14:00 New York; every date a Wednesday; not a FRED release; when the stale warning starts) |
| `AppLogDrainServiceTests` | `AppLogServiceTests` (each field cut to its column size), `AppLogQueueTests` (a full queue reports the row it drops) |
| `GetPriceHistory…`, `GetPriceEvents…`, `GetPriceSourcesQueryHandlerTests`, `GetMacroSnapshotQueryHandlerTests` | `PricesControllerTests`, `PriceEventsControllerTests`, `MacroControllerTests`, `GetLivePriceQueryHandlerTests`, the `Validators/` classes, and the `Common/` classes except `CorsTests` |
| `UserRepositoryTests`, `GetCurrentUserQueryHandlerTests`, `GetUsersQueryHandlerTests` (Postgres) | `PasswordServiceTests`, and the handler tests for every sign-in and user command (the repository and session store are faked) |
| `RedisSessionStoreTests`, `SessionAuthenticationHandlerTests` (Redis) | `SessionsControllerTests`, `UsersControllerTests`, and the validator tests for every command |
| `AuthEndpointsTests`, `EndpointAuthorizationTests`, `TokenNeverLoggedTests`, `CorsTests` (both) | `UserCredentialsBoundaryTests` (no reply can carry a password hash) |
| `MoveEmbeddingRepositoryTests`, `PastMoveSeederTests` | `DailyPriceCsvTests`, `MoveTextTests` |
| `ExplanationRepositoryTests`, `BackgroundReadsTests` (each time range includes both ends and leaves out a row one second outside) | `BackgroundBuilderTests` (articles numbered from 1, news cut first and reported, figures carry their age), `AnswerRulesTests` (one failing test per rule) |
| `GetExplanationsQueryHandlerTests`, `GetExplanationQueryHandlerTests` (rows seeded with `ExplanationSeeder`) | `ExplanationsControllerTests` (an Admin asks for sources, a User doesn't), `GetExplanation…ValidatorTests` |
| `ExplanationPipelineTests` (`FakeOllamaClient` and a fake clock: each status and reason, attempts and `Failed`, a failed save leaves the row `Waiting` with no causes, the live embedding and the ready message, and what a failure after the save leaves) | `ExplanationWorkerHealthCheckTests` |
| `ExplanationWorkerTests` (rows waiting at startup are explained, a failing row doesn't hold up the next, a failed save isn't written by the next row, a bug stops the worker and leaves the rows waiting) | |
| | `PriceHubTests` (a real SignalR client against an in-memory server; under a second) |
| | `CancelledRequestTests` (every controller: a caller who hangs up is not logged as an error, but a timeout inside the app is a 500. A new action with no row in its table fails a test) |
| | `FredClientTests` (a fake network; no request reaches FRED) |
| | `BlsClientTests` (a fake network; no request reaches BLS) |
| | `MacroPollingServiceTests` (where each refresh starts reading from, which fetches a calendar row gives, which BLS months are new; not the loop itself) |
| | `RssClientTests` (the three saved feeds, the date formats, skipped articles, HTML removal and cutting, a feed with a document type refused; a fake network for the request) |
| | `ReplyLimitsTests` (the time and size limits on the news, FRED and BLS clients) |
| | `GoldNewsTests` (which headlines count as gold-related, and that "Goldman" doesn't) |
| | `NewsPollingServiceTests` (the "feed can't be read" warning is written once and cleared on recovery; not the loop itself) |
| | `OllamaClientTests` (the real setup from `AddAurumOllama` over a fake network: every setting on every request, strict answers, one request at a time with retries inside the lock; the retry test waits a real 2 seconds) |
| | `OllamaOptionsValidatorTests`, `OllamaAnswersTests` (the schema lists every cause by name; a cause that isn't one is refused), `PromptTemplateTests` (the real prompt files reach the test output; the highest version wins) |
| | `OllamaStartupCheckTests` (a missing model or an unreachable Ollama is logged and never stops the app), `FakeOllamaClientTests` |

Run one class, or the tests that share a name:

```bash
dotnet test --filter "FullyQualifiedName~SourceCircuitTests"   # one class
dotnet test --filter "FullyQualifiedName~ResolvePeriod"        # one test name; its class still starts Postgres, so it needs Docker
```

`PriceHubTests` uses ASP.NET Core's `TestServer`, which runs the web server inside the test process
with no network. The SignalR client connects to it with long polling, meaning it asks the server
again and again for new messages, because `TestServer` has no socket for WebSockets. So a test that
checks a message did *not* arrive waits 250 milliseconds first. The fake clock is handed to the cache
and the engine directly and kept out of the server's container, so SignalR's own timers keep real
time. `PriceHub` requires sign-in, so this test server opens the hub with `AllowAnonymous()`: these
tests are about messages. Signing in to the hub is tested through the real `Program.cs`, in
`TokenNeverLoggedTests` and `EndpointAuthorizationTests`.

`AurumApiFactory` is the test version of the whole API. It starts the app from the real `Program.cs`,
pointed at the test database, but removes every timer and background job (the price, macro and news
timers, the Ollama startup check, the past-move seed and the explanation worker) and swaps the three price services for
stand-ins that fail without making a web request. A timer inside a test fires when it likes, so
results would change from run to run. It would also spend real requests from a 100-request month,
or read the real news feeds. Because nothing polls, the saved price starts empty. A test that needs
one records it into `ILatestQuoteCache` itself. `AurumApiFactoryTests` shows how (D-21). It also
sets stand-in FRED and BLS keys, because a blank one stops the app at startup. One of its tests
starts the app with a zero or negative `News:Polling:Interval` and checks that it refuses. It also
removes `OllamaStartupCheck` and puts `FakeOllamaClient` in place of the real AI client, as its
`Ollama` property. Without that, every API test would call the Ollama at `localhost:11434`, which is
where the compose Ollama listens. A test sets the fake's answers with `Answer`, `Fail` and `Embed`. A
call with nothing set up throws instead of inventing an answer (D-30).

The factory also takes the Redis fixture, and sets `Redis:ConnectionString` to its container. Both
fixtures belong to one test collection, `PostgresCollection`, because the factory needs both; xUnit
can give a test class only one collection. Most endpoints now need a signed-in user, so
`CreateSignedInClientAsync` returns a client already signed in as a User. It creates the session
straight through `ISessionStore`, with no `users` row, because the sign-in check reads only Redis.

The sign-in tests, from smallest to largest:

- `SessionAuthenticationHandlerTests` builds a small app in the test with
  `Program.AddSessionAuthentication`, the same setup the real app uses. It checks no token, a good
  token, an unknown or ended one, `?access_token=` on and off `/hubs/*`, and the `Admin` policy.
- `AuthEndpointsTests` goes through the real `Program.cs`: register the first user, sign in, read
  `/users/me`, sign out. A second register with no sign-in gets 401, and a wrong password gets the
  same message as an unknown name.
- `EndpointAuthorizationTests` lists every endpoint that is open without a sign-in and checks the
  list is exactly sign-in, register, the two health checks and the endpoint description. A new
  `[AllowAnonymous]` anywhere fails it, so opening an endpoint has to be done on purpose. It also
  checks that protected endpoints answer 401 with no token, and 403 while setup is pending, except the
  three marked `[AllowDuringSetup]`. Another test lists those three, so a fourth has to be added on
  purpose too (D-44).
- `TokenNeverLoggedTests` runs a whole session and searches every column of every `app_logs` row for
  the token, the six passwords and the two emails it used (section 13).

`RssClientTests` reads one real answer from each news feed, saved on 2026-11-21 in
`Modules/News/`. Investing.com's file has no extracts and writes dates in its own format.
FXStreet's has extracts longer than 300 characters, so the cutting runs on real text. No saved file
has HTML in an extract or a `+0000` time zone, so those cases are small pieces of XML written in the
test.

`FredClientTests` reads three real FRED answers saved on 2026-11-07: `fred-cpiaucsl-initial-release.json`,
`fred-payems-initial-release.json` and `fred-dgs10.json`. They are kept because FRED's answer for
first published values is the part least likely to match its documentation. The consumer-price and
10-year files contain real missing values: October 2025 consumer prices (never published, because
of the government shutdown) and two market holidays. In the jobs file, October 2025 came out late,
on the same day as November.

`BlsClientTests` reads `bls-2026.json`, a real BLS answer for all four series saved on 2026-11-11.
The fake network records the request body, so a test can check that every series, the year and the
key were sent. BLS answers a refusal (bad key, daily limit reached) with a normal 200 status and
copies the key into the message. The refusal test uses BLS's real refusal text, key included, to
prove the key never reaches the error the client throws.

`DeltaEngineReplayTests` checks the price-move feature and the classifier end to end, on seven hours
of made-up prices. The prices live in `Modules/Pricing/DeltaEngineReplay.csv`. Each row is a stretch,
not a single price: "from minute 30 to minute 34, go from $4,000 to $4,016 on `api-ninjas`". A note
above each row says what the stretch is for and how far it sits from each threshold. `TickReplay`
turns the rows into one price per minute and adds up to $0.20 of noise from a fixed seed, so the
prices are the same every run. The test checks the exact list of events that comes out. If you edit
the file, keep every move at least $0.80 away from its threshold, more than the noise can shift
two prices, or the noise decides the result (D-21).

Three tests check that a failure part-way through grouping leaves nothing half-saved (D-32). The
first two use `FailingExplanationSaveInterceptor`, a hook that runs before every save and fails the
one that adds an explanation. That is the last write saved through EF for a new move, so it leaves
the most behind if a transaction is missing.

- `Failed_explanation_insert_leaves_no_move`: `AttachAsync`'s own transaction undoes the move. The
  event stays, with no `MoveId`, because the test inserted it outside that transaction.
- `A_failed_grouping_saves_no_event`: the poller's transaction undoes the event, the move and the
  waiting row. "No rows" is true before the poll even runs, so the test waits for the interceptor's
  `Tripped` signal first. With the poller's transaction removed, this test fails.
- `Failed_poll_leaves_no_event_move_or_waiting_row` (`PollRollbackTests`) runs the real poller from
  `Program.cs`'s registrations, with only the price feed swapped. A Postgres trigger, added with
  `PostgresFixture.AddRaiseTriggerAsync`, fails the poll's last write: setting the event's `MoveId`,
  an `ExecuteUpdateAsync` an interceptor never sees. With `PriceMoveGrouping` given a scope of its
  own, this test fails, because the move and its waiting row are saved apart from the poll.

`ShippedConfigurationTests.Shipped_move_limits_are_valid_at_the_shipped_cadence` runs the two move
checks against the real `appsettings.json` and its `PollInterval`. With the two settings deleted, it
fails.

Things to know before writing a test:

1. **Why a real database, not an in-memory one?** TimescaleDB tables and the counter's locking SQL
   behave differently from any fake. A fake would prove nothing.
2. **Tests that save prices must date them near today.** Use `PostgresFixture.RecentMinute`.
   TimescaleDB's 30-day cleanup runs on the database's real clock, so a price dated months ago can
   vanish halfway through a test, and the test fails only sometimes.
3. **Most tests use a fake clock** (`FakeTimeProvider`), so "15 minutes later" takes no real time.
   `ResilienceWiringTests` is the exception: Polly's retry waits use the real clock, and a fake one
   would make the test hang.
4. **Some tests exist to lock a decision in place**, not to find a bug. For example,
   `Transport_failure_still_spends_the_lease` is the written form of "no refunds". Don't delete one
   because it looks like it tests nothing; check the decision log first.
5. **Tests that run things at the same time need one `DbContext` each.** A `DbContext` can't be shared
   between threads. If such a test passes first time, break the code on purpose and check that it fails.
   In a test outside the Data project, that means one scope each, with its own repositories.
6. **Tests share one database.** Each class deletes the rows it depends on in `InitializeAsync`, and the
   classes that use the database run one at a time.
7. **A fake feed being called doesn't mean the poll has finished.** The price is saved afterwards, so
   wait for the saved row with `WaitUntilAsync`, as `PricePollingServiceTests` does.
8. **Never edit a saved FRED, BLS or news answer by hand.** Save a new one from a real call, and check it
   for an API key before committing it.
9. **Adding an optional parameter to `IAppLogService<T>` breaks the tests that use `Verify`**, because
   Moq makes each one name every parameter.
10. **A failing lock test in `OllamaClientTests` takes 30 seconds**, so it hasn't hung.
11. **Only tests of Data-project classes use `AurumDbContext` or an entity** (D-34, D-35).
   `PostgresFixture`, the repository tests (`UserRepositoryTests`, `PriceEventRepositoryTests`,
   `QuotaWindowRepositoryTests`, `MoveEmbeddingRepositoryTests`) and `SchemaTests` may. Every other
   test gets a scope from `PostgresFixture.CreateScope()` (or `CreateScopeFactory`, or `AddDatabase`
   for a test that builds its own container) and sets up rows through repositories and
   `IUnitOfWork`. To check a column no repository returns, such as `UpdatedAt` or an event's
   `MoveId`, it uses `PostgresFixture.QueryAsync` with SQL into a small record of its own. To clear a
   table it uses `ClearAsync`. `DbContextBoundaryTests` and `EntityBoundaryTests` fail on any new use.
12. **Raw SQL in a test needs care with quotes.** Column names mix capital and small letters, so
   Postgres needs them in double quotes (`"MoveId"`), and a C# raw string can't end with a quote right before its closing `"""`:
   leave a space.

---

## 15. The app (`app/`)

The web app, built with Expo (a toolkit for building React Native apps for phones and the web). It
runs in a browser today. Every screen but sign-in needs a signed-in user.

| Address | Screen (`app/src/screens/`) | Shows |
|---|---|---|
| `/sign-in` | `SignIn.tsx` | The sign-in form |
| `/dashboard` | `Dashboard.tsx` | The live price, its six moves, a price chart (web only), the recent big moves and the latest explanations |
| `/explanations` | `Explanations.tsx` | Every explanation, with a status filter in the address (`?status=`) |
| `/explanations/<id>` | `Explanation.tsx` | One explanation in full. Sources for Admins only (D-29). |
| `/macro` | `Macro.tsx` | The economic-figures snapshot, each figure with its age in days |
| `/users` | `Users.tsx` | Admins only: every account with its name and email, with lock, unlock, deactivate, reactivate, change password, a form to create a user, and sign out everyone else |
| `/account` | `Account.tsx` | Your profile, and changing your own password, for everyone. A new password ends your other sessions; this one stays. |
| No address of its own | `Setup.tsx` | The first-login form. The `(signed-in)` layout shows it in place of every screen above while `mustChangePassword` is true (D-44). |

### Where the code lives

- `app/app/` holds the addresses. Each route file is one line pointing to a screen. `/` sends you to
  `/dashboard`, and the `(signed-in)` layout sends you to `/sign-in` if you aren't signed in. That
  layout waits for `/users/me` before it shows a screen, and shows only `Setup.tsx` until setup is
  done. It also draws the header: the links, the signed-in name and role, and "Sign out". The "Users"
  link shows for Admins only; "Account" shows for everyone. The server refuses those calls from a User anyway (section 13).
- `app/src/store/aurumStore.ts` is the Redux store, the one place shared data is kept.
- `app/src/services/api.ts` is the one place that calls the server. Every call sends the token, and
  a 401 signs you out if you were signed in. Calls carry tags (`Explanation`, `PriceEvent`, `User`), labels that say which
  saved answers to fetch again when something changes.
- `app/src/features/auth/` holds the token and the sign-in, sign-out and "who am I" calls. The token
  is kept in `localStorage`, so a reload stays signed in.
- `app/src/features/live/` holds the live connection to `PriceHub`. The store opens it on sign-in,
  closes it on sign-out, and puts each new price in `state.live` (D-42). Each new price also makes
  the dashboard reload its moves list, because the hub doesn't announce new moves.
- `app/src/features/prices/pricesApi.ts` reads the recent moves from `/api/v1/events`, and the price
  history from `/api/v1/price/history` page by page.
- `app/src/features/prices/chartPoints.ts` turns prices into chart points: times only go forward,
  and a gap of more than 30 minutes breaks the line (D-43). `PriceChart.web.tsx` draws them with
  `lightweight-charts` (D-2). Phones get a line of text instead; the phone chart isn't decided yet.
- `app/src/features/explanations/explanationsApi.ts` reads `/api/v1/explanations`. Both calls are
  tagged `Explanation`, so the hub's `ExplanationReady` reloads them (D-42). A reload fetches only
  the list's first page.
- `app/src/features/macro/macroApi.ts` reads `/api/v1/macro/snapshot` (section 12).
- `app/src/features/users/usersApi.ts` reads `GET /api/v1/users`, sends the Admin's changes and new
  users, and your own setup, profile and password change (section 13). A status change, a new user,
  setup or a saved profile marks the `User` tag out of date, so the list and the signed-in user are
  fetched again.
- `app/src/models/` holds TypeScript copies of the server's DTOs. Each names its C# class.

`docs/react-native-web-tutorial.md` walks through every file. `cd app && pnpm test` runs the app's
tests (Jest), and `pnpm exec tsc --noEmit` checks its types. The tests cover the live connection, the
chart's rules, the price, explanation and user calls, and a refused sign-in. The other sign-in calls,
the macro call and the screens have none.

### Two ways to run it

| | While developing | Built (`docker compose up`) |
|---|---|---|
| Open | `http://localhost:8081` | `http://localhost:8000` |
| Who serves the app | The Expo dev server (`pnpm web`), which rebuilds on every save | nginx in the `web` container, serving files built once |
| Where calls go | Straight to the API at `http://localhost:8080`, from `EXPO_PUBLIC_API_URL` in `app/.env.development` | To the page's own address, `/api/v1/…`; nginx passes them on |
| Needs CORS | Yes. The API allows `http://localhost:8081` only in Development (D-41). | No: the browser sees one address |

`EXPO_PUBLIC_API_URL` is read when the app is built, not when it runs. The `web` image is built
without it (`app/.dockerignore` leaves out every `.env` file), so the built app calls its own
address.

### How the `web` container serves the app (D-41)

`app/Dockerfile` has two stages. The first, on Node, installs the packages with pnpm (D-46) and then runs
`pnpm exec expo export --platform web`, which writes the finished site (one `index.html`, the JavaScript
bundle and the assets) to `dist/`. The second copies `dist/` and `app/nginx.conf` into an nginx
image. `docker-compose.yml` runs it as `web` on `127.0.0.1:8000`, and starts it only once the API is
healthy, because nginx looks up the name `api` when it starts and won't start without it.

`app/nginx.conf` sends each request one of three ways:

| Request | Goes to | Why |
|---|---|---|
| `/api/…` | `http://api:8080`, unchanged | Never falls back to `index.html`, so an unknown API path is still the API's own 404 in JSON |
| `/hubs/…` | `http://api:8080`, with the `Upgrade` and `Connection` headers passed on | SignalR's live connection is a WebSocket. Without those headers nginx would drop the switch from HTTP to WebSocket. |
| Anything else | The file, if one exists, or else `index.html` | Screen addresses such as `/explanations/12` aren't files. `index.html` loads, and the router reads the address and draws the screen, so a reload works on any screen. |

nginx's access log leaves out everything after the `?` in an address, because `/hubs/` carries the
sign-in token there. Errors under `/hubs/` aren't logged, for the same reason (D-41).

Because every request reaches the API through nginx, `app_logs` records nginx's address, not the
browser's (D-41). If the `api` container is recreated on its own, restart `web` too: nginx keeps the
address it looked up when it started.

---

## 16. Where to look when…

| You want to… | Start here |
|---|---|
| Change how often prices are fetched | `PricePolling:PollInterval` in `appsettings.json` or `.env`. The startup check tells you if the first service can't afford it. |
| Add a fourth price service | Write a class implementing `IPriceSource` (copy `ApiNinjasSource`), add an `AddPriceSource<T>` call in `AddAurumPricing` (`src/Aurum.App.ServiceRegistration/PricingRegistration.cs`), add a `PriceSources` entry, and add a migration that inserts its `price_sources` row (the tick table's foreign key needs it). |
| Turn a service off | Set `PriceSources__<Name>__Enabled=false` in `.env` (compose passes it on). GoldAPI is the only one on, so switching it off means switching a backup on and setting a longer `PricePolling__PollInterval`, or the app won't start. |
| Watch the fallback work | Switch a backup on and give GoldAPI a wrong key: `PriceSources__ApiNinjas__Enabled=true PriceSources__GoldApiIo__ApiKey=wrong docker compose up`. API Ninjas needs its own key in `.env`. `/api/v1/price/live` should then show `isFallback: true`. |
| Check the services from outside | `GET /api/v1/price/sources`, signed in: breaker state, last failure, and requests left for each one. |
| See why prices stopped | `SELECT * FROM price_sources;` for the last failure per service, then `SELECT * FROM api_quota_windows ORDER BY "UpdatedAt" DESC;` for allowance. If `ProviderRejectedAt` is set for `goldapi.io`, it answered HTTP 402 ("payment required"): check the account, then see D-8 for how to clear it. |
| See how many requests are left this month | `api_quota_windows`: `RequestLimit - RequestsUsed`, **and zero if `ProviderRejectedAt` is set**. |
| Change the circuit breaker | `PriceFeedCircuit:FailureThreshold` / `BreakDuration`, logic in `SourceCircuit.cs`. |
| Change the price-move windows | `DeltaWindow.cs`. They are fixed on purpose; the event thresholds are tuned to them. |
| Change what counts as a big move | `Significance:Windows` in `appsettings.json`. Rename `ThresholdProfile` when the numbers change, so old and new events can be told apart. |
| Change what apps receive live | `src/Aurum.Api/Hubs/PriceUpdate.cs`. Every message is built in `PriceUpdate.From`; `PriceHubTests` reads the raw JSON. |
| See recent events | `SELECT "WindowCode", "Direction", "DeltaPercent", "TriggeredRule", "WindowEndedAt" FROM price_events ORDER BY "WindowEndedAt" DESC;` |
| Add a new table | A new entity in `Entities/`, its setup in `AurumDbContext.OnModelCreating`, then `dotnet ef migrations add <Name> --project src/Aurum.App.Infrastructure.Data`. |
| Register a new class | Its area's file in `src/Aurum.App.ServiceRegistration/`. A new area gets a new file and an `AddAurum*` call in `Program.cs`, in order. Only a class that names something in `Aurum.Api` is registered in `Program.cs` itself (D-39). |
| Add a FRED series | A new field in `Macro/FredSeries.cs`, added to `All`. Set `IsRelease` to true only for a figure with a publish date, such as CPI; those come back as first published values (D-22). |
| Measure how late FRED and BLS post a figure | `ops/bench/fred_delay.py`, run by hand before 08:25 New York time on release morning. It logs one line per series per minute, with a `source` field, and ends with the gap between BLS and FRED. Each morning spends about 155 of BLS's 500 requests a day. |
| Add a release to the calendar | A new field in `Macro/FredRelease.cs`, with FRED's release id, its New York time and its series, added to `All`. Check the id against FRED's `release/dates` by hand first: release 101 looked right and listed every day (D-26). |
| Add the next year's Fed decisions | `Macro/FomcCalendar.cs`, from the Fed's calendar page. Add the last day of each meeting; `FomcCalendarTests` checks each is a Wednesday. An `FomcCalendarStale` row in `app_logs` means the list has run out (D-28). |
| See the coming releases | `SELECT * FROM macro_releases WHERE "ScheduledAt" > now() ORDER BY "ScheduledAt";` (times are UTC). |
| Add or swap a news feed | A new field in `News/NewsFeed.cs`, added to `All`. Save one real answer in `Modules/News/` and add it to `RssClientTests`. Check its dates match one of `RssClient`'s three formats, or every article is skipped. Never rename an existing `Code`: it is stored as each article's source (D-29). |
| Change what counts as gold news | The word list in `News/GoldNews.cs`, and `GoldNewsTests`. Articles already skipped aren't checked again (D-29). |
| See the latest news | `SELECT "Source", "Title", "PublishedAt" FROM news_articles ORDER BY "PublishedAt" DESC;` (times are UTC). |
| See whether the feeds are working | `SELECT "Action", "Details", "CreatedAt" FROM app_logs WHERE "Action" IN ('RefreshedNewsFeed', 'NewsFeedUnreadable', 'NewsFeedRecovered', 'NewsPollingService') ORDER BY "CreatedAt" DESC;` |
| Change which AI model does a job | `Ollama__Jobs__<Job>__Model` in `.env` (compose passes it on), then download it with `docker exec aurum-ollama ollama pull <name>`. Changing the Embed model means rebuilding the store of past moves, because embeddings from two models can't be compared (D-6). |
| Seed the store of past moves | Download the daily XAUUSD CSV from `stooq.com/q/d/?s=xauusd` into `ops/data/xauusd_d.csv` and restart. Check `SELECT "Details" FROM app_logs WHERE "Action" LIKE 'PastMove%' ORDER BY "CreatedAt" DESC;` (D-33). |
| See whether the AI models are ready | `SELECT "Action", "Details", "CreatedAt" FROM app_logs WHERE "Action" IN ('OllamaModelsLoaded', 'OllamaModelMissing', 'OllamaStartupCheckFailed') ORDER BY "CreatedAt" DESC;`, then `docker exec aurum-ollama ollama ps`. |
| See why a move wasn't explained | `SELECT "Id", "MoveId", "Status", "Attempts", "Reason", "CreatedAt", "FinishedAt" FROM explanations ORDER BY "CreatedAt" DESC;`, then `SELECT "Action", "Details", "CreatedAt" FROM app_logs WHERE "Action" LIKE 'Explanation%' ORDER BY "CreatedAt" DESC;`. An `ExplanationWorkerStopped` row means a bug stopped the worker; `/health/ready` then reports "Degraded" until a restart (D-36). |
| Try a failed explanation again | `UPDATE explanations SET "Status" = 'Waiting', "Attempts" = 0, "Reason" = NULL, "FinishedAt" = NULL WHERE "Id" = <id> AND "Status" = 'Failed';`. The next pass picks it up. Only for `Failed` rows: a saved one already has causes and sources (D-36). |
| Change a prompt | Add a new file, `ops/prompts/<name>.v<n+1>.md`; the highest version is loaded. Don't edit a version in place: its number would then stand for two different texts (D-30). |
| Add a field to an AI answer | The record in `Infrastructure.AI/Ollama/Answers/`. The schema sent to Ollama is built from it. An enum field needs `[JsonConverter(typeof(NamesOnlyEnumConverter<T>))]`, or it goes out as a number. |
| Add an endpoint | Copy the shape of `Prices/` (section 12), then the checklist in `docs/best-practices-api.md`. Every endpoint needs a controller, handler and validator test file. It needs a signed-in user unless you add `[AllowAnonymous]`; if you do, add it to the list in `EndpointAuthorizationTests` too. For an Admin-only action add `[Authorize(Policy = AuthConstants.AdminPolicy)]`. |
| Add a screen or a server call to the web app | Section 28 of `docs/react-native-web-tutorial.md`. |
| Add a command that changes data | Copy `Users/`: the command, its handler, a validator with fixed messages, and their tests. If it ends sessions, load the user with a `ForUpdate` read first (section 13). |
| Create the first account | `POST /api/v1/users` with a name and a password of 12 or more characters, before anyone else registers. It becomes the Admin. |
| Try the endpoints in Swagger | Run in Development, sign in with `POST /api/v1/sessions`, copy the `token`, and paste it into the Authorize button. |
| Unlock an account | As an Admin, press "Unlock" on the `/users` screen, or call `PUT /api/v1/users/{id}/status` with `{"status":"Active"}`. An Admin's automatic lock also lifts itself after 15 minutes. |
| Bring back a deactivated account | As an Admin, press "Reactivate" on the `/users` screen, or make the same call as for unlocking. The old password works again, so if the account was broken into, change the password first (D-44). |
| Let an endpoint work before first-login setup | Mark it `[AllowDuringSetup]` and add it to the list in `EndpointAuthorizationTests`. Everything else is refused until setup is done (D-44). |
| See failed and locked sign-ins | `SELECT "Action", "Details", "CreatedAt" FROM app_logs WHERE "LogType" = 'SecurityLog' ORDER BY "CreatedAt" DESC;` (`AccountAutoLocked`, `InvalidSession`, `AllSessionsEnded`), and `SELECT "UserName", "Status", "FailedLoginCount", "LockedUntil" FROM users;`. |
| Sign everyone else out | As an Admin, use the button on the `/users` screen, or call `DELETE /api/v1/sessions`. Every session ends but the one that sent it, your own other devices included (D-38). |
| Sign everyone out, yourself included | `docker compose exec redis redis-cli eval "for _, key in ipairs(redis.call('keys', 'aurum:session:*')) do redis.call('unlink', key) end" 0`. It deletes only the sessions and leaves anything else in Redis alone. |
| Start again from an empty database | `docker compose down`, then `docker volume rm aurum_aurum-postgres-data && docker volume create aurum_aurum-postgres-data`. `docker compose down -v` doesn't do it: both volumes are `external`, so Compose never deletes them. An empty database has no accounts, so create the first Admin straight away. |

---

## 17. What the other docs describe that is not built yet

`docs/best-practices.md`, `docs/best-practices-redux.md`, `docs/best-practices-api.md` and
`docs/cqrs-guide.md` describe how Aurum's code should look once it grows. Use them as a target, not
as a map of this repository. The examples in `best-practices.md` marked "Found in the original app"
come from another project, and their names do not exist here. The main gaps:

| The docs describe | In this repository |
|---|---|
| Controllers | Six: four serving seven read endpoints (section 12), and two for sign-in and users (section 13). |
| Commands, feature repositories, the generic repository | Six feature folders in Application. `Sessions` and `Users` have nine commands between them, each with a validator. Eleven repositories, one per group of tables (section 2). There is no generic repository. |
| A store split into `index.ts`, `rootReducer.ts` and `middleware.ts`; a `components/` folder; selector and thunk files; tests in `__tests__/` folders | Redux Toolkit, RTK Query and Expo Router are in use (section 15), in a smaller layout. The store is one file, `store/aurumStore.ts`. There is no `components/` folder and there are no selector or thunk files. Tests sit beside the code they test. |
| Mapping between database rows and DTOs (the plain classes the API sends) | Done by hand in each repository, in the Data project (D-35). AutoMapper is not used, because every version has an unfixed security advisory. |

---

## 18. Word list

| Term | Meaning here |
|---|---|
| **Poll** | One scheduled "go get the gold price" run. |
| **Tick** | One saved price: a row in `price_ticks`. |
| **Quote** | A price before it is saved (`PriceQuote`). |
| **Mid** | The middle price. The service's own figure if it gives one, otherwise halfway between buy (bid) and sell (ask). |
| **`ObservedAt` / `ReceivedAt`** | When the service says the price was valid / when the app got the answer. |
| **Source** | One outside price service. |
| **Primary / backup** | The service tried first / the ones tried after it. |
| **Lease** | One request taken from a service's monthly allowance. |
| **Quota governor** | The request counter, `PostgresQuotaGovernor`. |
| **Circuit breaker** | Stops calling a service after several failures in a row, then tries again after a rest. |
| **Failover** | Moving to the next service when one fails. |
| **Warm-up** | Loading saved prices into memory at startup. |
| **Window** | One of the six time spans a price move is measured over. |
| **Delta** | A price move over one window. |
| **Price event** | A delta big enough to save: a row in `price_events`. |
| **Price move** | One real move of the price, made of the events that belong together: a row in `price_moves`. Each move is explained once (D-32). |
| **Join gap / max length** | `MoveJoinGap` and `MoveMaxLength`: how long after a move's last event, and after its first, a new event can still join it. |
| **Threshold** | The smallest move, in percent, that counts as an event for one window (`MinPercent`). |
| **Waiting period (cooldown)** | How long one symbol and window stay quiet after an event. Checked in the database. |
| **Hypertable** | A TimescaleDB table that is stored split by time. |
| **SignalR** | The library that keeps a connection open so the server can send to apps without being asked. |
| **Hub** | The server end of a SignalR connection; `PriceHub`. Apps call its methods. |
| **Group** | A named list of connections the server sends to together; one per symbol, `price:XAUUSD`. |
| **Broadcast / publish** | Sending one symbol's price and moves to everyone in its group. |
| **Scope** | A short-lived group of objects, created for one web request or one poll and then thrown away. |
| **Ollama** | The program that runs AI models on this machine. The app talks to it over HTTP. |
| **Job** | What the AI model is asked to do: Write an explanation, Check one, or Embed text. Each job maps to a model in settings. |
| **Context window** | How much text the model reads at once, counted in word-pieces (tokens). Ollama cuts anything past it without saying so. |
| **Embedding** | A list of numbers an AI model makes from text, so two texts can be compared by meaning. |
| **Digest** | A fingerprint of a model file. Downloading a model again under the same name can change it. |
| **Session** | One signed-in app, kept in Redis. Ends after 8 hours with no request, on sign-out, or when the user is locked, deactivated or has a password changed. |
| **Token** | The random string sign-in returns. The app sends it with every request as `Authorization: Bearer <token>`. Only its hash is stored. |
| **Session hash** | The SHA-256 fingerprint of a token, used as its Redis key and as the `sid` claim. |
| **Claim** | A fact attached to a signed-in request: here the user id, the role and the session hash. |
| **Fallback policy** | The sign-in rule for every endpoint that names none: a signed-in user is required. |
| **Admin policy** | The rule for Admin-only actions: the user's role must be `Admin`. |
| **Row lock (`FOR UPDATE`)** | A read that holds one database row until the transaction ends, so a second writer to it waits. |
| **Advisory lock** | A named Postgres lock that holds no row. The app has one, the user-administration lock. |
| **Redis** | An in-memory key-value store. The app keeps sign-in sessions there. |
