# Phase 2 — AI explanations, the server side

This is my list of the Phase 2 work. Phase 1's server side is finished (`ops/phase-1-todo.md`). See
`ops/decisions/decisions.md` for what's already decided. Item 0 is done. Item 1 is done; both
checks by hand passed (the BLS dry run on 2026-11-30, and the 2026-12-04 jobs release morning).
`MacroPollingService` fetches FRED's figures every six hours and `FredImporter` saves them. It also
saves BLS's figure a minute after a CPI or jobs release, and reads FRED again an hour after each
release. The Fed's rate decisions are in the same calendar, from a list kept by hand.
`/api/v1/macro/snapshot` returns the newest figure of each series, with its age. Item 2 is built:
`NewsPollingService` reads three news feeds every 15 minutes and saves the gold-related articles.
A real run on 2026-11-24 saved articles from all three. The feeds' terms were read the same day:
two forbid automated reading on their wording, accepted because only I use the app (D-29). Item 3 is
built: `IOllamaClient` sends one request at a time to the local model, with every setting fixed, and
accepts only answers of a fixed shape. It was checked by hand against the real Ollama on 2026-11-25
(D-30). Item 4 is built: each poll's saved events are grouped into price moves, and each new move is
queued for explanation with a waiting `explanations` row (D-32). It hasn't been checked by hand
against a real poll yet. Item 5 is built: the store of past moves, seeded with 397 one-day moves
(D-33). Item 6 is built: `ExplanationWorker` explains each waiting move, checks the explanation,
saves it, adds the move to the store of past moves and tells connected apps (D-36). Its prompts were
checked by hand against the real Ollama; the whole pipeline hasn't run end to end against it yet.
Items 7 and 8 haven't been started.
I last checked it against the code on 2026-11-25.

**The goal:** every significant price move gets an explanation within 5 minutes of being detected. An
explanation is written by an AI model running on my own machine through Ollama (the program that runs
AI models locally). It names one main cause and any other causes, gives a confidence for each, a 2 to
4 sentence explanation, and 3 to 5 supporting news links (BR-04). One that fails its check is
published as "Awaiting Confirmation", not hidden.

Aurum is a personal project, used by me alone. The local model is for that. If Aurum goes live, the
explanations come from a paid cloud AI service instead, most likely Anthropic's Claude (D-6).

**This is server-side only**, the same split as Phase 1. The explanation feed screen goes into one
later batch of app work, together with the Phase 1 dashboard.

**Order.** Item 0 is finished: the main model is `gemma4:12b-it-qat` (D-6). After that:

- Items 1, 2, 3 and 4 don't depend on each other.
- Item 5 needs item 1 (economic figures for past dates) and item 3 (embeddings).
- Item 6 needs 1 to 5. Items 7 and 8 need 6.

Decisions get written into `ops/decisions/decisions.md` **as each item is finished**, not at the end.
Item 0 closed D-6. The FRED client added D-22 and the BLS client added D-23. D-24 and D-25 cover
app logging. Item 1's release calendar added D-26, its snapshot D-27 and the Fed's decision dates
D-28. Item 2, the news feed, added D-29. Item 3, the Ollama client, added D-30. Sign-in, built
between items 3 and 4 and not one of this list's items, added D-31. Item 4, grouping events into
moves, added D-32. Item 5, the store of past moves, added D-33. Moving all database access into
the Data project, before item 6, added D-34 and D-35. Item 6, the explanation pipeline, added D-36,
so new numbers start at D-37.

**Every endpoint now requires sign-in (D-31).** A new endpoint from the items below gets `[Authorize]`
like the rest, and its tests sign in (`AurumApiFactory.CreateSignedInClientAsync()`). Mark one open only
on purpose, and add it to `EndpointAuthorizationTests`' list.

A few terms used below:

- **Move**: one price move, made of every `PriceEvent` it fired. One sharp move can fire a 5-minute,
  a 15-minute and a 1-hour event. They are grouped and explained once.
- **Explanation**: the AI's answer for one move: a main cause and other causes, confidences, a 2 to 4
  sentence explanation, and links.
- **Check**: a second pass by the AI that scores whether the explanation is backed by the facts it
  was given.
- **Background**: everything the model is given to write from: economic releases, news, the latest
  daily figures and similar past moves.
- **Embedding**: a list of numbers an AI model makes from text, so two pieces of text can be compared
  by meaning. pgvector stores them in PostgreSQL.
- **Context window**: how much text the model reads at once. Anything past it is cut off.

---

## Found while planning: changes to the original Phase 2 outline

These come from reading the code and the requirements against the original plan in
`plans/aurum-phased-plan.md`.

1. **One model writes and checks.** The requirements (FR-2.4) ask for a second, lighter model for
   checking. D-6 found the graphics card's 12 GB holds about one 14-billion-setting model. Swapping
   between two models costs about 15 seconds each time. So one model does both jobs, with different
   instructions. This departs from the requirements, and D-6 records it. It applies to the personal
   build only: a cloud AI service in production could use a separate checking model again.
2. **`docker compose down -v` deletes the downloaded models** (fixed in item 0). The comment in `docker-compose.yml`
   says the models' volume survives it. It doesn't: `-v` removes every named volume the file
   declares. The "every phase" check runs exactly that command, and would throw away about 10 GB of
   model files each time.
3. **The Ollama version isn't fixed** (fixed in item 0: pinned to `0.40.9`). `docker-compose.yml`
   uses `ollama/ollama:latest`. The same model can answer differently under a different Ollama
   version, which breaks "any explanation can be recreated" (§8).
4. **The main price service is 15 minutes behind** (API Ninjas, D-11). The move happened before the
   app noticed it. So news and economic background are gathered back from the move's start
   (`WindowStartedAt`), not from when it was detected. The 5-minute target still counts from
   detection.
5. **"The current dollar index" isn't available free in real time.** FRED's dollar index, 10-year
   yield and VIX figures are daily, and the dollar index runs about a week behind. FRED's dollar
   index is the Federal Reserve's broad index (`DTWEXBGS`), not the ICE index (DXY) that markets
   quote. The explanation gets the latest daily figure with its date. The instructions to the model
   must say how old each figure is, or it will treat a week-old number as today's.
6. **No priority queue yet.** The original plan has explanations jumping ahead of summaries.
   Summaries arrive in Phase 4, so in Phase 2 there's nothing to jump ahead of. One queue, oldest
   first. Phase 4 adds priority when it adds summaries.
7. **The store of past moves can only be seeded with daily moves.** There are only 30 days of
   minute-by-minute prices. Older history (Stooq) is one price a day. So a short intraday move will
   be compared against daily moves. Still worth doing, but the expected benefit gets written down
   honestly.
8. **Tests never call Ollama**, for the same reason they never call the price services.
   `AurumApiFactory` gets a stand-in Ollama client. A separate set of tests, run by hand, calls the
   real model.
9. **A bigger model is not the way out if quality is poor.** The phased plan says to move to bigger
   local models (§10) if the 70% target isn't met. D-6 found nothing bigger fits the card. If the
   explanations are poor, the fix is better instructions and better background.
10. **Past news can't be fetched later.** RSS feeds only show recent articles. So the real pipeline
    can't gather background for a move from months ago. This was the reason a scored test set would
    have needed its news saved by hand, and part of why I dropped it (D-6).
11. **Ollama cuts off long prompts without saying so.** Its default context window is small (a few
    thousand word-pieces). Eight hours of headlines from three feeds, plus figures and past moves,
    can be longer than that. The model then answers from part of the background, and nothing
    reports it. The window size has to be set explicitly, and the background has to fit it.
12. **Explanations must not give advice.** The requirements (§13) rule out financial advice, price
    targets, and buy or sell signals. The model's instructions must say so, and the check must look
    for it.

### The main design choice: where moves wait to be explained

Moves waiting for an explanation are stored as `explanations` rows with a status, in the database.
One background worker checks every few seconds for the oldest waiting row. *As built (D-36):* it
reads every waiting row once a minute and gives each one attempt, oldest first, so one failing move
can't hold up the rest. A minute is still well inside the 5-minute target.

I turned down an in-memory queue (`Channel<T>`) filled by the poller. It avoids checking the
database, but a restart silently loses every move waiting in it, and the 5-minute target is missed
with no record that the move was ever waiting. This is the same reasoning as D-18, where the waiting
period between events moved into the database because memory doesn't survive a restart. A check every
few seconds is well inside a 5-minute target. There is one worker only, the same single-copy
assumption the price timer already makes.

Because item 4 is what queues a move, the `explanations` table is created in item 4 with only what
the queue needs (the move, a status, when it was queued). Item 6 adds the rest.

---

## 0. Measure the models and choose one · done

- [x] Fix the Ollama version in `docker-compose.yml` to an exact release instead of `latest`. It
      must be new enough to accept a JSON schema in the `format` option (item 3).
- [x] Make the models' volume survive `docker compose down -v`: mark it `external` and create it once
      by hand. Correct the comment that says it already survives.
      **Keep the existing name.** Compose put the project name in front, so today the volume is
      called `aurum_aurum-ollama-models`. An `external` volume is looked up by its exact name, so
      `name: aurum_aurum-ollama-models` keeps the models already downloaded. Without it, compose
      looks for a volume that doesn't exist and refuses to start.
- [x] Download 2 or 3 candidate models of about 14 billion settings, plus `nomic-embed-text` for
      embeddings.
- [x] Measure each model's speed and memory use on the real card, against D-6's estimates (about 9
      GB, 40 to 60 word-pieces a second). Measure at the context window size the pipeline will
      actually use: a bigger window takes more of the card's memory (finding 11).
- [x] Measure a cold start: how long the first answer takes when the model isn't loaded yet.
- [x] **D-6 closed** with the measured numbers and the chosen main and embedding models:
      `gemma4:12b-it-qat` and `nomic-embed-text`.
- **Dropped:** the scored test set of about 20 past moves, and the early read on quality against
  it. This is a personal project that won't run in production, and saving the news for each past
  move by hand isn't worth the time. Nothing measures explanation quality now. D-6 lists what that
  costs.
- [x] Decision written up: one model writes and checks (finding 1). It's part of D-6, not an entry
      of its own.

---

## 1. Economic data · BR-07

- [x] FRED client: consumer prices (CPI), PCE inflation, the Fed's rate, 10-year and 2-year Treasury
      yields, the dollar index (finding 5), VIX. CPI and PCE come back as first published values,
      with their publish dates (D-22).
  - [x] By hand: check January 2025 CPI against ALFRED, FRED's archive of past values. The
        2025-02-12 version should read 319.086, the 2025-01-15 version should have no January row,
        and a version from 2026-02-12 or later should read something else.
  - [x] By hand: `docker compose up --build` starts with the real key in `.env`.
- [x] Detailed consumer prices and the jobs report, read from FRED (BLS is the Bureau of Labor
      Statistics): core CPI (`CPILFESL`), jobs (`PAYEMS`) and the unemployment rate (`UNRATE`), all
      as first published values (D-22). BLS's own API only gives today's revised value, and the jobs
      report is revised twice in the following months, so stored history stays on FRED. The
      release-morning value comes from BLS instead, because FRED posts too late (BLS client item
      below).
  - [x] By hand: January 2025 jobs read 159069 on its release day (2025-02-07), had no row the day
        before, and read 159067 a month later.
- **Dropped:** a Treasury FiscalData client. FRED already has the daily 10-year and 2-year yields
  (`DGS10`, `DGS2`). FiscalData's interest rates are the monthly average rate on debt the
  government already owes, not market yields (D-22).
- [x] Measured how long after 8:30 FRED posts a CPI or jobs figure. BLS has it at 8:30. FRED is too
      late, so the app adds a BLS client (next item, D-22).
  - Rough answer from FRED's `last_updated`, the time a series last changed. FRED gives it in St.
    Louis time; these are converted to New York time:

    | Series | Released (New York) | Last changed (New York) | Delay |
    |---|---|---|---|
    | CPI, core CPI (September figure) | 2026-10-14 08:30 | 09:08 | about 38 minutes |
    | Payrolls, unemployment (October figure) | 2026-11-06 08:30 | 10:43 | about 2 hours 13 minutes |

    These are upper bounds. `last_updated` is the latest change, so FRED may have posted the figure
    earlier and changed the series again afterwards. On 2026-11-10, `last_updated` matched CPI's
    first appearance to within a minute, so the CPI reading is probably exact. The jobs reading
    was not: polled on 2026-12-04, FRED posted the November jobs figures 21 minutes after 08:30.
  - The figure has to arrive by about 08:50 to be used. The price arrives 15 minutes late and the poll
    runs every 15 minutes, so an 8:30 move is noticed around 8:45 to 9:00, and its background is
    gathered within 5 minutes after that.
  - [x] CPI, measured 2026-11-10: CPI posted at 09:12:46, 43 minutes after 08:30, and core CPI at
        09:13:38, 44 minutes after. `last_updated` matched the first appearance to within a minute.
        Details and the log file are in D-22.
  - [x] Decided 2026-11-10: CPI misses 08:50, so the app adds a BLS client for the release-morning
        value (next item). The jobs figures were not polled. Their `last_updated` reading of about 2
        hours is checked on 2026-12-04 under the next item.
- [x] BLS client for release-morning figures (D-23, plan in
      `plans/aurum-phase-2-item-1-bls-client.md`). On release day, the newest month's value from BLS
      is the first published value, so it doesn't break D-22. Older months still come from FRED.
  - [x] By hand: register a free BLS key at data.bls.gov/registrationEngine and put
        `Macro__Bls__ApiKey` in `.env`. BLS allows 500 requests a day and 50 every 10 seconds.
  - [x] Add a BLS check to `ops/bench/fred_delay.py`, so the 2026-12-04 jobs run measures BLS's own
        delay beside FRED's. Nothing yet proves BLS has the figure at 08:30 sharp. Each minute the
        script sends one BLS request for both series, so a full morning spends about 155 of the key's
        500 a day. Every log line now has a `source` field (`fred` or `bls`); the 2026-11-10 file has
        none. The summary prints when each provider first had the figure and how long FRED trailed.
  - [x] Dry run before 2026-12-04, on another day: `python3 ops/bench/fred_delay.py cpi 2026-09 --now`,
        then Ctrl-C after a few rounds. Both providers should show `present=True` at once. The live
        BLS call has never been run. Test on another day because both runs append to the same dated
        file. Done 2026-11-30: 4 rounds, no errors, both providers present from the first round with
        the same values (CPI 336.298, core 338.896). Log in `ops/bench/fred_delay-cpi-20261130.jsonl`.
  - [x] Jobs report: run `python3 ops/bench/fred_delay.py jobs 2026-11` on Friday 2026-12-04, from
        before 08:25 New York time. Write the first minute each provider has the figure into D-22
        (FRED) and D-23 (BLS). Done 2026-12-04: BLS at 08:30, FRED at 08:51 (21 minutes). Log in
        `ops/bench/fred_delay-jobs-20261204.jsonl`.
  - [x] `BlsClient`, `BlsSeries`, `BlsObservation` and `BlsOptions` in `Pricing/Macro/`. It fetches
        only, with one request for all four series: CPI, core CPI, payrolls and unemployment.
  - [x] Wiring in `Program.cs`, the settings in `appsettings.json`, `docker-compose.yml` and
        `.env.example`, and the key in `AurumApiFactory`. A blank key stops the app at startup.
  - [x] `BlsClientTests`, with a real saved BLS answer. October 2026 CPI must read 337.476, the same
        as FRED's first published value.
  - [x] D-23. The storage rule: BLS writes the month's row under the FRED series on release morning,
        FRED's first published value replaces it later, and a mismatch is logged as a warning. The
        save step must follow it.
- [x] The FRED client fills the existing `MacroSeries` and `MacroObservation` tables
      (`src/Aurum.App.Infrastructure.Data/Entities/Macro/`). Plan in
      `plans/aurum-phase-2-item-1-fred-save.md`.
  - [x] `FredImporter` saves one series' rows. It creates the series row the first time, adds new
        dates, skips unchanged rows and overwrites changed ones. A changed value on a release series
        is logged as a warning (D-23). `ReleasedAt` is 08:30 New York time on the publish date.
        `FredImporterTests` covers it against a real database.
  - [x] `MacroPollingService` (2026-11-14): every `Macro:Polling:RefreshInterval` (6 hours), it
        fetches each series from 60 days before its newest stored date and saves it. Named for
        macro, not FRED, because BLS's save step must run in the same service (D-23). Registered in
        `Program.cs`; `AurumApiFactory` removes it, so tests never call the real FRED.
- [x] Load past figures too, not only the latest (2026-11-14). An empty series loads from
      `Macro:Polling:HistoryStart`, 2006-01-01, in one request.
- [x] A release calendar, so a new figure is fetched right after its known publish time (8:30 New
      York time for most; the Fed's rate decisions come out at 14:00) instead of at the next
      scheduled check. `MacroObservation.ReleasedAt` is what the 4-hour background window searches
      on, so it must be the real publish time. FRED gives a release date but no time of day, so the
      time comes from the calendar.
  - [x] The calendar table (2026-11-16). `macro_releases` holds each coming CPI, jobs and PCE date
        at its New York publish time, in UTC. Every six-hour pass adds new dates from FRED's
        `release/dates`. `FredRelease` keeps each release's FRED id, time of day and series, and
        `ReleasedAt` now takes its time from there.
  - [x] Fed rate decisions (2026-11-20, D-28). FRED's release 101 can't supply them: it is updated
        every day, so its dates are not meeting days (checked 2026-11-16). They are a list kept by
        hand in `FomcCalendar`, copied from the Fed's calendar page, 2025 to January 2028. Each pass
        saves them to `macro_releases` as `fomc` rows at 14:00 New York. Nothing is fetched for a
        decision, since no series depends on one; the row is item 6's "the Fed decided today"
        signal. When the last date passes, each pass logs an `FomcCalendarStale` warning, and the
        list needs the next year's dates.
  - [x] The release-morning fetch (2026-11-17, D-26). `MacroPollingService` wakes a minute after
        each CPI or jobs release and saves BLS's newest month, trying each minute for up to 15
        minutes. An hour after every release it reads that release's series from FRED again. Run
        against the 2026-12-04 jobs release: BLS saved both figures at 08:31:02 on the first try,
        with `ReleasedAt` 08:30 New York; FRED's 09:30:01 read matched them (0 updated).
- Daily market figures (yields, VIX, the dollar index) are not releases.
  - [x] They leave `ReleasedAt` empty. `FredSeries.IsRelease` is false for them, so `FredClient`
        sends no release date and `FredImporter` stores null. `Market_series_has_null_ReleasedAt`
        covers it.
  - [x] They are used only as "the latest daily figure" (2026-11-17, D-27). `/api/v1/macro/snapshot`
        returns the newest one from before the `asOf` day in New York, with its date and age. Item 6 is
        meant to send the same query when it builds an explanation's background.
- [x] FRED's limits checked. It has no monthly allowance, only 120 requests a minute per key (on
      FRED's errors page, under 429). Going over can get the key blocked for a while. It stays out
      of `IQuotaGovernor` and uses the standard retry setup (D-22).
- [x] FRED API key: `Macro__Fred__ApiKey` in `.env`, required at startup. No FiscalData key is
      needed, since it isn't called. The BLS key and its limits are under the BLS client item.
- [x] Each figure keeps its date, so an explanation can say how old it is (finding 5). The
      snapshot returns `ObservedOn`, `ReleasedAt` and `AgeDays` for each figure (D-27).
- [x] `/api/v1/macro/snapshot` (2026-11-17), with controller, handler and validator tests. It takes
      an optional `asOf` and returns only figures that were public at that time.
- [x] Decision written up: the release calendar (D-26), how old figures are presented (D-27), and
      the Fed's decision dates (D-28).

---

## 2. A minimal news feed · built

Only enough news for explanations to cite. Scoring, tagging and the other sources are Phase 3.
The code is in `src/Aurum.App.Infrastructure.Pricing/News/`, and D-29 has the details.

- [x] RSS readers for 3 feeds (2026-11-21, D-29): **Investing.com commodities, FXStreet and CNBC
      Finance**, in `NewsFeed.All`. The plan's Kitco and MarketWatch were dropped. Kitco has no feed,
      and its terms ban automated retrieval. MarketWatch's market feeds stopped updating in mid-2025.
  - [x] Read the terms of the three feeds (§12), 2026-11-24. CNBC's point to Versant's terms.
        Investing.com and Versant forbid automated retrieval and copying, even for personal use,
        on their wording. FXStreet allows personal and private use. I keep all three for my own
        use only. Aurum won't be launched for public use; anyone else seeing the news would
        need each publisher's written permission first (D-29).
  - Investing.com's dates aren't in the standard RSS format (`Nov 20, 2026 19:26 GMT`), so
    `RssClient` reads three exact date formats. A date it can't read skips that article.
  - One real answer from each feed is saved in `src/Aurum.Api.Tests/Modules/News/` for the tests.
- [x] A `news_articles` table storing only the headline, link, a short extract (at most 300
      characters, HTML removed), publish time in UTC and source (FR-3.7). Migration
      `AddNewsArticles`; `PublishedAt` is indexed for item 6's time-range search.
- [x] Duplicates removed by link only, across all three feeds, and within one read of a feed.
      Text fingerprints (SimHash) are Phase 3.
- [x] Each feed is read in its own try, with its own database scope, so one broken feed or failed
      save can't stop the others. A failure is an `Error` row in `app_logs`.
- [x] Decided how often (D-29): every 15 minutes, `News:Polling:Interval`. Investing.com keeps only
      10 articles, so this leaves a 4× margin before one falls off the feed unread. A zero or
      negative interval stops the app at startup.
- [x] Decided what counts as gold-related (FR-2.1, D-29): a whole-word keyword list in
      `GoldNews.IsRelated`, checked before saving. On the saved files it keeps 5 of 10 Investing.com
      articles, 19 of 30 FXStreet and 7 of 30 CNBC. "dollar" and "inflation" let in some currency
      news; a narrower list was tried and dropped real news, so the plan's list stays.
- [x] A warning when a feed has articles but none can be read, most likely a changed date format.
      It's written once (`NewsFeedUnreadable`), then nothing until the feed recovers
      (`NewsFeedRecovered`).
- [x] By hand: `docker compose up --build`. After the first pass, `app_logs` has three
      `RefreshedNewsFeed` rows and `news_articles` has rows from all three feeds. After a second
      pass, no link appears twice. **This also starts the price timer, which spends GoldAPI
      requests.**
      Done 2026-11-24. The first pass (05:01 UTC) saved 3 Investing.com, 21 FXStreet and 7 CNBC
      articles, every item in each feed usable. The second, 15 minutes after the first ended,
      inserted 0. No link twice, every time in UTC, no error or warning rows.

---

## 3. Connecting to Ollama · built

The code is in `src/Aurum.App.Infrastructure.AI/`, a project of its own. D-30 has the
details. Built 2026-11-24 to 2026-11-25.

- [x] `IOllamaClient`: chat and embeddings, a time limit per request, retries. It reads
      `Ollama:BaseUrl`. Each attempt may take 3 minutes, with 2 attempts and a 2-second wait between,
      so a request gives up after 6 minutes 2 seconds at most. An answer that doesn't fit isn't
      retried by the client; item 6 decides.
- [x] One request at a time. The client is one shared object with a lock. Chat, embeddings and
      model loading all wait for it, and a retry keeps it. Reading the model's fingerprint doesn't
      wait.
- [x] A settings map from *job* (write, check, embed) to model name, `Ollama:Jobs`. Write and Check
      use `gemma4:12b-it-qat`, Embed uses `nomic-embed-text`. All three names are in
      `appsettings.json`, `docker-compose.yml` and `.env.example`. A missing job stops the app at
      startup.
- [x] The context window size set on every request, not left to Ollama's default (finding 11):
      16,384 for Write and Check, 2,048 for Embed. An answer is refused when the prompt used the
      whole window, because Ollama has probably cut it.
- [x] The model kept loaded between moves: `keep_alive` -1 on every request, and the startup check
      loads each model.
- [x] A fixed temperature and seed on every request (0 and 42), returned with each answer so item 6
      can save them. **The limit, as D-30 writes it down:** a graphics card doesn't promise the same
      arithmetic every run, so "recreated" means the same inputs and settings were sent, not that the
      same text comes back.
- [x] The model's exact version read from Ollama: `GetModelInfoAsync` returns the digest from
      `/api/tags` and Ollama's version, read fresh on every call.
- [x] Answers forced into a fixed JSON shape with Ollama's `format` option, then checked against that
      shape before use. The schema is built from a C# record, and the answer is read back strictly.
      Draft shapes for item 6: `ExplanationAnswer` and `CheckAnswer`, with FR-2.5's causes as an
      enum read by name.
- [x] Instructions to the model (prompt templates) kept as versioned files in `ops/prompts/`, named
      `{name}.v{n}.md`. `explain.v1.md` and `check.v1.md` are placeholders; item 6 writes them.
- [x] A missing model is reported clearly when the app starts: an `OllamaModelMissing` row in
      `app_logs`, naming the `ollama pull` command. The app keeps running.
- [x] A stand-in Ollama client for tests, used by `AurumApiFactory` (finding 8): `FakeOllamaClient`.
- [x] Decision written up: the job-to-model map and the fixed answer shape (D-30).
- [x] By hand, against the real Ollama (2026-11-25, Ollama 0.40.9). D-30 has the details.
  - [x] `docker compose up --build`: one `OllamaModelsLoaded` row in `app_logs`, and `ollama ps`
        showed both models with `UNTIL Forever`, both on the graphics card together.
  - [x] A model name that doesn't exist, set for one restart through the shell, not `.env`: one
        `OllamaModelMissing` row, and the price check, news feeds and FRED still ran.
  - [x] One real chat and one real embedding, sent with `curl` in the client's exact shape. Both
        worked. Text too long to embed gets a 400. The plan's `RealOllamaTests`, run only when
        `AURUM_REAL_OLLAMA=1` is set, weren't written, so the C# client itself hasn't sent a chat
        or an embedding to a real Ollama.
  - Found for item 6: the same request twice gave answers one word apart, the first real answer
    took 46 seconds against 3.3 for the repeat, and the placeholder prompt got every confidence
    as 0.

---

## 4. Grouping events into moves · built

- [x] A `price_moves` table, and a `MoveId` on `price_events` (migration `AddPriceMoves`). Events
      saved before it have no move.
- [x] `PriceEventSql.InsertAsync` returns the new event's `Id`, or nothing when the waiting period
      or the unique rule held the event back.
- [x] An event joins the newest move with the same symbol **and the same direction** when it ended
      no more than `MoveJoinGap` (30 minutes) after the move's last event, and no more than
      `MoveMaxLength` (2 hours) after its first. Otherwise it starts a new move (D-32). Times are
      the prices' own times, never the clock. The plan's first wording, "when their time spans
      overlap", was turned down: a 1-day event's span covers the last 24 hours, so a fresh move
      would join an old, already-queued one and never be explained. The rule settles the three
      open cases:
      - **When a move closes:** when no event can join it any more. A long trend gets a new move
        every 2 hours.
      - **Long windows:** only the end time counts, so a 1-day event joins only a move that had an
        event in the last 30 minutes.
      - **Direction:** a rise followed by a fall is two moves.
      Each case has a test in `PriceMoveGroupingTests`.
- [x] A move is queued for explanation when it's first created, by writing a waiting `explanations`
      row (the design choice above). A unique index on `explanations.MoveId` stops a second one.
      Events that join it later are attached, but don't trigger a second explanation. That limit is
      in D-32.
- [x] Grouping runs in `PricePollingService.SaveEventsAsync`, after each event is saved. The poll
      order stays: memory, then the price saved, then apps told, then events.
- [x] The event, its move and the waiting row are saved together, or not at all: one transaction
      for the whole poll's events (`A_failed_grouping_saves_no_event`).
- [x] `MoveJoinGap` and `MoveMaxLength` in `appsettings.json`. The app refuses to start if either
      is zero or less, if the max length is shorter than the gap, or if the gap is shorter than the
      poll interval.
- [x] Decision written up: one explanation per move, and the rule for when events belong together
      (D-32).
- [x] By hand: `docker compose up --build`, then check `price_moves` and `explanations` after a poll
      that fires an event.

---

## 5. The store of past moves · FR-2.2 · built

- [x] A `move_embeddings` table with a `vector` column and an HNSW index (a fast index for finding
      nearest matches), compared by cosine distance (how closely two lists of numbers point the same
      way). The column's length is fixed by the embedding model (768 numbers for
      `nomic-embed-text`). Each row records which model made it.
- [x] One way of turning a move into text, used for both the seed and live moves. If the two are
      written differently, the distances compare the wording, not the moves.
- [x] Get the daily price history. Nothing in the repository reads Stooq yet. Since March 2026
      Stooq asks for an API key before it hands over the CSV, and a script gets a browser check
      instead of the file. Find out whether the key is free, or pick another source, and decide
      whether this is a one-off import or a client. **Decided (D-33):** a one-off import from the
      file downloaded by hand into `ops/data/xauusd_d.csv`, downloaded on 2026-12-11.
- [x] Seed it from daily price history plus the economic figures for those dates (item 1).
- [x] Write down how many moves the seed holds, and that they're daily only (finding 7): 397
      one-day moves since 2006 (D-33).
- [x] Decision written up: what the seed holds and what it can't do (D-33).

---

## Before item 6: move all database access into the Data project · D-34, D-35 · done

Only `Aurum.App.Infrastructure.Data` may use `AurumDbContext` (D-34), and no entity leaves it
(D-35). 38 files broke the first rule when it was written. None do now, and both boundary tests have
no list of exceptions left.

- [x] Past moves: `MoveEmbeddingSql`'s three statements are `IMoveEmbeddingRepository`, still raw
      SQL (D-33). `PastMoveSeeder` uses it. Its tests moved with it.
- [x] Application query handlers: price history, price events, price sources, macro snapshot, and
      current user read through repositories, which return DTOs.
- [x] Pricing: `PriceEventSql` is `IPriceEventRepository.InsertUnlessRecentAsync` and
      `SetMoveIdAsync`. `PriceMoveGrouping` uses `IPriceMoveRepository` and
      `IExplanationRepository`. `PostgresQuotaGovernor`'s SQL is `IQuotaWindowRepository`, still raw
      SQL (D-7). The timers, importers, cache and engine warm-ups ask their scope for repositories
      and `IUnitOfWork`. A poll's writes stay in one transaction (D-16, D-18, D-19).
- [x] **One scope per piece of work.** `PollOnceAsync` gets `IUnitOfWork` and every repository from
      its one scope and passes them down. The macro and news timers open one scope per series,
      release or feed, and the importers get their repository and `IUnitOfWork` from it.
      `QuotaHandler` keeps its own short scopes on purpose: a counted request must stay counted.
- [x] **A rollback test that goes through the real setup.**
      `Failed_poll_leaves_no_event_move_or_waiting_row` (`PollRollbackTests`) runs the poller from
      `Program.cs`'s registrations, with only the feed swapped. A Postgres trigger fails the
      event's `MoveId` update. Giving `PriceMoveGrouping` its own scope made it fail, as required.
- [x] The scope rule is in D-34 and in `docs/best-practices-api.md` ("Several writes in one
      method").
- [x] Logging: the queue carries `NewAppLog`, and `AppLogDrainService` saves each batch through
      `IAppLogRepository` and `IUnitOfWork` from its own scope.
- [x] `Program.cs`: the startup migration is `DatabaseMigrator.MigrateAsync`, in Data. Only the
      `AddDbContext<AurumDbContext>` line names the context.
- [x] Tests: every test outside Data sets up rows through repositories, and checks columns no
      repository returns with `PostgresFixture.QueryAsync`.
- [x] Both lists of known violations are empty and removed, and the full test run passes.
- [x] `app_logs.CreatedAt` is the time of the log call, not the save. `ApplyAuditFields` keeps a
      `CreatedAt` the repository already set. Before this, rows queued during a database outage
      showed the time the database came back.

---

## 6. The explanation pipeline · FR-2.1 to FR-2.6, BR-03, BR-04, BR-13 · built

- [x] One background worker takes the waiting moves, oldest first, and (D-36):
      1. gathers the background: economic releases from the previous 4 hours, news from the previous
         8 hours, the latest dated daily figures, and similar past moves from item 5. "Previous" is
         counted from the move's start (finding 4). The background is cut to fit the context window,
         and what was cut is logged.
      2. writes the explanation.
      3. checks it.
      4. saves it.
- [x] The model cites news by the number it was given for each article, and the app fills in the
      link. A number it wasn't given fails the shape check. This stops it making up links.
- [x] Decide what happens when fewer than 3 articles are found. BR-04 asks for 3 to 5 links. The
      simplest answer is to write the explanation anyway and mark it "Awaiting Confirmation", with
      the reason. **Decided (D-36):** that, with the reason "only N supporting articles".
- [x] The cause categories from FR-2.5 kept as named constants, not loose text: Fed and interest
      rates, inflation data, dollar strength, Treasury yields, geopolitical risk, central bank
      buying, appetite for risk, economic surprises, chart breakouts, gold fund flows. Exactly one
      factor is marked as the main cause (BR-04).
- [x] The instructions forbid advice, price targets and buy or sell signals, and the check looks for
      them (finding 12).
- [x] Tables:
      - `explanations`: status, model name and version, Ollama version, prompt version, temperature
        and seed, confidence, check score, the full prompt that was sent, and when the row was
        queued and finished (§8).
      - `explanation_factors`: the cause categories from FR-2.5, each with a confidence, one marked
        as the main cause.
      - `explanation_sources`: 3 to 5 links (BR-04).
- [x] A failed check sets the status to "Awaiting Confirmation". The explanation is still published,
      clearly marked (BR-13). The score below which a check fails is a setting.
- [x] A move that can't be explained after its retries (Ollama down, an answer that never fits the
      shape) is marked "Failed" with the reason, and the worker moves on. It isn't retried forever,
      and it isn't silently dropped.
- [x] Moves still waiting after a restart are picked up again (the design choice above). A row only
      leaves "waiting" when its result is saved, so a move half-done at a crash is picked up again
      too.
- [x] After saving, the move's embedding is added to the store of past moves (item 5). Otherwise the
      store stays the daily seed forever.
- [x] After saving, apps connected to `PriceHub` are told "explanation ready", in the move's symbol
      group. D-19 lists "events over SignalR" as not handled, so this is the first message on the
      hub that isn't a price.
- [x] Decision written up: the queue in the database, and the explanation's statuses (D-36).
- [x] By hand: `docker compose up --build`, then wait for a real move or insert one with a waiting
      row. It should reach `Published` or `AwaitingConfirmation` within 5 minutes of being queued,
      with its causes and 3 to 5 sources saved, a `live` row in `move_embeddings`, and
      `ExplanationReady` on the hub.
- [x] By hand, with Ollama stopped: the row's `Attempts` goes up each minute, it ends `Failed` with
      a reason, and the next row is still taken.

---

## 7. Endpoints

- [x] `/api/v1/explanations`: newest first, with the same cursor paging as `/api/v1/events`. Every
      status, with an optional `status` filter (D-37).
- [x] `/api/v1/explanations/{id}`. News sources go to Admins only; a User gets the number of sources
      (D-37).
- [x] Controller, handler and validator tests, as for Phase 1 item 8.
- [ ] By hand: sign in as the Admin and as a User, and read a saved explanation as each. The Admin
      sees the sources, the User sees none and the same `sourceCount`. An unknown id gives 404.
- [x] Sign out all users, for Admins only: `DELETE /api/v1/sessions`. It signs out everyone but the
      session that asked, other Admins and that Admin's other devices included (D-38).

---

## 8. Measuring speed

Run by hand against the real model, and kept out of `dotnet test`. There is no quality measurement:
the scored test set was dropped (item 0).

- [ ] Replay a busy week of moves and confirm every one is explained within 5 minutes, measured from
      detection to the row's finish time. The week must come from after the news feeds started
      collecting, or there's no news to gather.

---

## 9. Deployment and docs

- [x] New settings and API keys in `appsettings.json`, `.env.example` and `docker-compose.yml`.
      Compose passes on only the variables it lists, so a new key in `.env` needs its line there too.
      The FRED key and the `Macro:Fred` section are in all three (2026-11-07). So are the BLS key
      and the `Macro:Bls` section (2026-11-11). The news feeds need no key, and `News:Polling` is
      only in `appsettings.json` (2026-11-23). The three job model names are in all three
      (2026-11-25); the rest of the `Ollama` section is only in `appsettings.json`. `PastMoves:SeedFile`
      is in all three; `Explanations` needs no key and is only in `appsettings.json`. Checked
      2026-12-12: every settings section the code reads is in `appsettings.json`.
- [x] The README's setup steps say to create the models' volume once, and to download the models.
      A fresh clone can't start without the volume (item 0). The download steps were added
      2026-11-25, with what the startup check writes when a model is missing.
- [x] `CLAUDE.md`, README and `docs/` brought up to date.
- [x] Run `dotnet format`.

---

## Done when

- [x] `dotnet test` passes, and no test reaches the real Ollama or any real outside service.
- [x] Starting from a new, empty database works: `docker compose down`, remove and recreate the
      `aurum_aurum-postgres-data` volume, then `docker compose up --build`. The models' volume is
      left alone, **and the models are still there afterwards** (0, 9). `down -v` can't do this
      check: both volumes are `external`, so it deletes neither.
- [x] With the real model: a move made by hand is explained, checked and saved within 5 minutes, and
      appears at `/api/v1/explanations` and through `PriceHub` (6, 7).
- [x] Any explanation can be recreated from its saved prompt, prompt version, model version, Ollama
      version, temperature and seed (3, 6), within the limit item 3 writes down.
- [x] Every decision from this phase written up with the options turned down.

**Deliberately not in this batch:**

- the app screens, and answers sent in pieces as the model writes them (only the screen needs that);
- a priority queue;
- re-explaining a move that keeps growing;
- skipping moves that are already past the 5-minute target when the queue is behind;
- more than 3 news feeds, and scoring or tagging news;
- deleting old news and explanations. §11 keeps news 60 days and explanations 90 days in the
  database. At three feeds, the tables stay small for months. This needs doing before launch;
- running more than one price timer or explanation worker.
