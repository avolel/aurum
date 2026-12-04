# Phase 1 — the server side

This is my list of the Phase 1 work. All of it is done except one box in item 7, which stays open on
purpose: nothing tests the order of the two steps inside `Subscribe`. See
`ops/decisions/decisions.md` for what's already decided and what still hasn't been checked.

The items are in an order where each one can be checked when it's finished, following the Phase 1
plan. Items 2 to 9 are a strict chain: each one builds on the one above, so they can't be reordered or
done at the same time. Items 0 and 10 stand alone and can be done whenever there's a gap.

**The goal:** `docker compose up` produces an API that serves a live gold price from three services,
falls back to the next service when one fails, and flags big price moves. It sends prices both over a
live connection (SignalR, which pushes updates to the app) and through ordinary web requests.

**This is server-side only.** The dashboard app, and its goal of showing the first content in under
1.5 seconds, is a separate batch of work, planned once the API is settled.

Decisions get written into `ops/decisions/decisions.md` **as each item is finished**, not all at once
at the end. A decision written up afterwards is a decision pieced back together from memory, and the
options I turned down, which are the part worth keeping, are exactly what gets lost.

A few terms used below:

- **Poll**: one scheduled "go get the gold price" check.
- **Lease**: one request taken from a service's monthly allowance.
- **Primary**: the service tried first. **Backups** are tried after it.
- **Request counter**: `PostgresQuotaGovernor`, which the code calls the "quota governor".
- **Circuit breaker**: the part that stops calling a service after several failures in a row, and
  tries again after a rest.

> **Decision numbers.** D-9 to D-21 are taken and written up:
>
> | Number | Decision | Item |
> |---|---|---|
> | D-9 | looking up each service's settings, and checking nested settings | 1 |
> | D-10 | where the check interval lives | 2 |
> | D-11 | three free services | 2 |
> | D-12 | finding services as a sorted list, not by name | 2 |
> | D-13 | where the per-try time limit lives | 3 |
> | D-14 | my own circuit breaker | 3 |
> | D-15 | the startup check counts tries | 4 (moved out of 3) |
> | D-16 | the latest price kept in memory, its age worked out when read | 4 |
> | D-17 | a price move from two real prices, or "no answer" | 5 |
> | D-18 | big moves saved as events; the waiting period lives in the database | 6 |
> | D-19 | live prices through one SignalR sender, set up directly in `Program.cs` | 7 |
> | D-20 | the read endpoints are controllers; Application reads the pricing code | 8 |
> | D-21 | the replay test written as stretches; the test API without the timer | 10 |
>
> Numbers are handed out when a decision is actually made, not held back for planned work. So the
> Phase 1 plan's draft list is now off by **five**. The numbers used below are the real ones.
>
> How it drifted: item 2 briefly had two decisions both labelled D-10. The interval decision kept it,
> and the other two became D-11 and D-12, pushing items 3 to 8 down by two. The time limit decision
> then took D-13, which item 3's breaker had been holding, pushing items 5 to 8 down one more. Then
> the "count tries" setting moved out of item 3 took D-15 when it was actually done. Then item 4's
> saved latest price took D-16 on 2026-09-30, because it was decided first. So the "no answer, not
> zero" rule for the price-move feature is now **D-17**, and items 5, 6 and 8 use **D-17 to D-19**.
> D-11's two references to that rule were updated in place both times. Then item 7 took D-19 on
> 2026-10-08, because the plan had no decision for it and replanning it after D-5 produced one. So
> item 8's decision is now **D-20**.

> **Since D-5 (2026-09-26):** every service is now set up in `src/Aurum.Api/Program.cs`. The
> `PricingModule`, `AddPricingModule`, `AddRealtimeModule` and `Add<Module>Module` methods mentioned in
> items 2, 3, 7 and 8 no longer exist. Items 7 and 8 were planned around them. Item 7 was replanned
> and built (D-19); the bullets it dropped are struck through below with the reason. Item 8 was
> replanned and built (D-20).

---

## 0. Carried over from the groundwork: real prices on a schedule · 1 hour · must pass

The one thing standing between "the code is right" and "the code works against the real service". It
doesn't depend on anything below, so do it as soon as there's a real API key.

- [x] Put a real API key in `.env` and run `docker compose up`.
- [x] `SELECT * FROM price_ticks ORDER BY "ObservedAt" DESC LIMIT 10;` shows real prices, a sensible
      gap between when the price was taken (`ObservedAt`) and when the app got it (`ReceivedAt`),
      `Symbol = 'XAUUSD'` and `SourceCode = 'goldapi.io'`.
- [x] `SELECT * FROM price_sources;` shows `LastSuccessAt` moving forward.
- [x] Compare the middle price against a public gold price. `PriceQuote.Normalize` prefers GoldAPI's
      own `price` field over working out the halfway point between the buy and sell prices. Confirm
      that's the number I actually want on the chart.

      Checked 2026-09-07: `Mid` differs from the halfway point by at most $0.16 on a price of about
      $4,400 (0.004%). So GoldAPI's `price` *is* the halfway point, and preferring it changes nothing
      for this service.

      The comparison did turn up the problem it was written to find, just in a different place. The
      public site shows its **sell** price as the headline number, with a gap of about $14.50 between
      buy and sell, where GoldAPI's gap is about $0.83. The middle price can be compared across the
      two. The buy and sell prices can't. Item 2 puts three services into the same columns, so decide
      there whether buy and sell prices can be compared across services at all, or only ever read per
      service.

Note that `appsettings.json` now ships every `ApiKey` blank on purpose. A missing key stops the app at
startup, instead of the app spending the month being told "not authorised" (HTTP 401) one request at a
time. That's D-9 working, not a setup mistake.

---

## 1. Reshape the service settings, fix the settings check, fix the counter's lookup · DONE

`PriceSourcesOptions` is now a list of services looked up by their code (`SourceCode`).
`PriceSourcesOptionsValidator` checks the rules inside each entry, which the standard .NET check
(`ValidateDataAnnotations()`) never looked at.

- [x] **`GetCurrentPeriod` always finds real settings or stops.** The `switch` that fell back to a
      built-in "100 requests, resetting monthly" is gone. A service with no settings now throws an
      error. Test: `An_unconfigured_source_throws_rather_than_defaulting`.
- [x] **The rules inside each entry actually run.** `ApiKey`'s `[Required]` and
      `MonthlyRequestLimit`'s `[Range]` had never run. Test: `A_missing_api_key_fails_the_host_at_boot`.
- [x] **Checks that compare settings with each other moved to startup**: the "can the allowance pay
      for the schedule" check moved out of `PricePollingService.GuardPollBudget`, plus the rule that a
      30-day service (`RollingThirtyDays`) needs a start date (`PeriodAnchor`).
- [x] **D-9 written up**, with the options I turned down: keep the `switch` and add a case; use the
      service code as the list key; the .NET settings code generator.

~~Still open from this item~~, **closed in item 2.** `RequireByCode` threw from inside
`GoldApiIoSource`'s and `PricePollingService`'s field setup, meaning deep inside the app's setup, not
during the startup checks. `AddPriceSource<T>` now leaves a `RegisteredPriceSource` marker for each
service, and `PriceSourcesOptionsValidator` compares those markers with the services in the settings.
So a service set up in code with no settings stops the app at startup with an error naming it. The
`RequireByCode` error is now only a backup.

---

## 2. Three services + one shared setup helper · DONE · needed by 3

Three free services, so the combined schedule is usable at no cost and the fallback list has something
real to fall back to. Each service has its own row in the request counter.

- [x] `ApiNinjasSource`: `/v1/goldprice` returns `{name, price, updated}`. One price only, which
      `PriceQuote.Normalize` already handles. **Gold only: refuse any symbol other than `XAUUSD`**,
      instead of returning gold for whatever was asked.
- [x] `MetalPriceApiSource`: two traps, both silent:
      - It takes the API key **in the web address**. So the web address must never appear in a
        `PriceSourceException` message or a retry log, or the key leaks.
      - `/v1/latest?base=USD&currencies=XAU` returns *ounces per dollar* (about 0.00042). `Mid` is
        stored with 4 decimal places, so that becomes 0.0004 with no error, and the price-move feature
        would see a $2,300 crash. Ask for `base=XAU&currencies=USD` instead, **and** reject any
        middle price outside a sensible range before returning it.
- [x] `AddPriceSource<T>` shared setup helper, so the order of the request steps from item 3 can't
      be got wrong for one service. *(Originally a private method in `PricingModule`. Since D-5 it's
      `Program.AddPriceSource<T>` in `Program.cs`.)*
- [x] Services are found as a list (`IEnumerable<IPriceSource>`), sorted by `Priority`.
- [x] Schedule check: **the primary has to afford the worst case, backups don't.**
      - One interval for the whole feed: `PricePolling:PollInterval`. The switched-on service with the
        lowest `Priority` must afford it for a full month.
      - Making every service afford "this service handles every check" sounds like the safe rule. But
        it ties the schedule to the smallest allowance: GoldAPI's 100 a month would limit the whole
        feed to one check every 22 hours 19 minutes, however much room the others have.
      - A backup that runs out during an outage is counted and cut off by the request counter.
        `PricePollingService` logs, at startup, how many days each backup could cover alone, so the
        risk is visible.
      - Two services tied for the lowest `Priority`, or no services switched on, stop the app at
        startup.
      - **D-10 written up.** The check counts *requests*, not checks. Item 4's `MaxAttempts`
        multiplier (D-15) is what makes that true.
- [x] The settings checker confirms every service set up in code has settings (carried over from item
      1). `AddPriceSource<T>` leaves a `RegisteredPriceSource` marker, and the checker compares those
      with the services in the settings. So the error happens during the startup checks, not deep in
      setup.
- [x] `appsettings.json`, `.env.example` and `docker-compose.yml` include the two new services. Note
      that `docker-compose.yml` only lets you override `MonthlyRequestLimit` for GoldAPI, because it's
      the one limit expected to change, when I move to the paid plan (D-8). The other two take their
      limits from `appsettings.json`.
- [x] **Database change adding the two new rows to `price_sources`.** `price_ticks.SourceCode` must
      match a row in `price_sources`. Without the new rows, the first switch to an unlisted service
      would have failed with database error `23503` when saving, *after* the request was sent and
      counted. Done in `20260919102443_SeedAdditionalPriceSources`, using the same "insert, or do
      nothing if it's already there" statement as `InitialSchema`. This used to be listed only under
      item 6.
- [x] **D-11 written up**: three free services instead of the paid plan, and what that still doesn't
      buy. API Ninjas is the only one with real room to spare, and it only does gold, so it can't
      serve Phase 6's other-metals work.
- [x] **D-12 written up**: services found as a sorted list, not looked up one by one by name. Looking
      up by name would force the fallback list to keep its own list of names, repeating what
      `Priority` already says.

---

## 3. The fallback list + circuit breaker · 1 to 2 days · FR-1.3 · needed by 4

`IPriceFeed` is **its own interface**, not another `IPriceSource` that wraps the others. A wrapper
would end up in the same list of services it's reading from. And its result has to report which
services were tried (`AttemptedSources`) and whether a backup was used (`UsedFallback`), which the
single-service interface shouldn't have to carry.

- [x] Add `Microsoft.Extensions.Http.Resilience` (the Polly-based retry setup). Register the retry
      steps **before** `QuotaHandler`, giving the order: retries, then counter, then the actual
      request. That's what makes "the counter sees exactly what leaves the app" guaranteed by the
      setup, not by everyone remembering.
- [x] The retry rule (`ShouldHandle`) **leaves out** `QuotaExhaustedException`. The service is
      healthy, just out of requests, so retrying would try to spend requests that were already
      refused.
- [x] What each error means, each one different:
      - `QuotaExhaustedException`: never retried, and **not** a breaker failure. Move on right away.
      - Network error, timeout, or an error status code: retried by the retry steps, which are the
        only place that can see them. If the last try fails, it counts as a breaker failure.
      - `PriceSourceException`: **not** in the retry rule, because the retry steps can't see it. Every
        service reads the price out of the answer after the request steps have finished. So this error
        is raised after the request has already returned and been judged a success, by which point
        the retries are already used up. It only causes a fall back to the next service and a breaker
        failure, both counted by `FailoverPriceFeed`, which sits above the services and does see it.
        Adding it to the retry rule does nothing and suggests protection the retry steps don't have.
      - Every service down: `AllSourcesFailedException`, carrying what happened with each service.
- [x] The timer waits **only when every service is out of requests**, and then only until the
      earliest reset (`ResetsAt`). The old single-service wait would have stopped the whole timer for
      a month.
- [x] My own circuit breaker in `FailoverPriceFeed`, not Polly's.
- [x] The breaker's state lives in memory and is the real answer. `PriceSource.LastFailureAt` and
      `LastFailureReason` are a copy for people to look at, written once per check. **Don't reload the
      state at startup.** A freshly started app should try every service again. Say so in the notes
      on the class, or it looks like an oversight next to the request counter's "always save" rule.
- [x] `Each_retry_attempt_spends_its_own_lease`: a fake service answers "server error" (HTTP 500)
      three times with three tries allowed; check that the count is 3. That's the test form of "the
      counter sits beneath the retries", which was otherwise only guaranteed by the order of two lines
      of setup (then in `PricingModule.cs`, now in `Program.cs`).
- [x] `Quota_exhaustion_is_not_retried`, split into two:
      - `A_provider_rejection_is_not_retried`: the service answers "too many requests" (HTTP 429).
        Exactly one call is made, and `ProviderRejectedAt` is set.
      - `A_denied_lease_never_reaches_the_network`: the month's row starts already at its limit. No
        calls are made and the count doesn't change. A refusal must not spend a request just to find
        out it's a refusal.
- [x] `Open_circuit_source_is_not_called`: checks that the call count is 0, not only the result.
- [x] **D-14 written up**: why the breaker is my own.
      - `GoldApiIoSource` throws `PriceSourceException` *after* an "OK" answer when the content is
        rubbish. So Polly's breaker would never trip on a service that's falling apart, while the
        fallback list spent a request every check.
      - Polly's breaker measures its rest period on the real clock. That breaks the rule that the
        `TimeProvider` handed in is the only clock, and means the breaker can't be tested with a fake
        clock.

**Finished 2026-09-26.** `FailoverPriceFeed`, `SourceCircuit`, `SourceCircuitStore`, the rewritten
`PricePollingService`, and 25 new tests. Two things turned up along the way that weren't in the plan:

- **The retry rule never retried an error status code.** It only listed two kinds of *thrown* errors
  (a timeout and a network error). But the web client *returns* a "server error" answer, it doesn't
  throw one. So a service answering "unavailable" (HTTP 503) all day was never retried at all. The
  retry setting looked right and did nothing on the most common failure it exists for. Fixed by also
  retrying on the answers "request timeout" (HTTP 408) and any server error (HTTP 500 and up).
  `Each_retry_attempt_spends_its_own_lease` caught it on its first run, which is the whole argument for
  that test.
- **The retry setup (`AddResilienceHandler`) takes its clock from the app's setup** and hands it to
  Polly. Setting up a fake clock there makes the wait between tries wait on a clock nothing moves
  forward, so the test hangs instead of failing. Noted in the notes on `ResilienceWiringTests`.

Moved out of this item and **since finished** (see item 4 below): the
`PriceFeed:Resilience:MaxAttempts` setting and the schedule check's multiplier. The number of retries
was a built-in 2 from D-13, so the allowance check undercounted the worst case by three times. Keeping
it out of this batch of changes was the right call. It put a change that multiplies spending into its
own reviewable batch, and the 3x turned out to need an interval change and a time limit change to fit.

---

## 4. Saved latest price · DONE · needed by 8

### Carried over from item 3: the number-of-tries setting · **finished 2026-09-26**

- [x] `PriceFeed:Resilience:MaxAttempts` (default 3) and `RetryBackoffBase` (default 2 seconds, the
      starting wait between tries). `Program.AddPriceSource` gives Polly `MaxAttempts - 1`, because
      Polly counts retries, not tries. That conversion happens there and nowhere else, so the settings
      checker never has to deal with the off-by-one.
- [x] `ValidatePollBudget` multiplies checks per month by `MaxAttempts`. **The circuit breaker doesn't
      limit this.** `SourceCircuit` sees whether each check worked in the end, and retries happen
      beneath it. So a service that fails twice and works on the third try costs three times as much
      forever, while looking healthy. During a *long outage* the breaker very nearly cancels the
      extra cost out, which is why this looked limited when it wasn't.
- [x] New rule: `TotalTimeout` must leave room for `MaxAttempts` × `RequestTimeout`, plus the waits
      between tries (`MinimumTotalTimeout`). All three services shipped with 35 seconds, where three
      10-second tries with a 2-second starting wait need 36. So the last try ran on 9 seconds of its
      10 and was still counted.
- [x] Interval 5 minutes → 15 minutes, and `TotalTimeout` 35 seconds → 40, both forced by the two
      checks above. Turned down `MaxAttempts: 1` to keep 5 minutes: every network hiccup would then
      become a switch to `goldapi.io` and its 100 requests a month, which a 1% failure rate would use
      up entirely. **D-15 written up.**
- [x] Tests: the check rejects 186 requests from 62 checks, and accepts the same interval at one try.
      The time limit rule rejects 30 and 35 seconds, and accepts 35 seconds at one try.
      `Shipped_total_timeouts_fit_the_shipped_attempt_count` checks the real settings file against the
      checker's own formula. At the time, 82 tests passed.
- [x] `Backoff_schedule_matches_what_MinimumTotalTimeout_models` in `ResilienceWiringTests` measures the
      real waits between tries against the formula. **It failed on its first run and found a real
      bug.** The web retry options (`HttpRetryStrategyOptions`) make the waits random by default
      (`UseJitter` is `true`), unlike Polly's basic options. So the formula assumed fixed waits while
      the real retries used random ones, and randomness makes the waits *longer* (503 milliseconds
      measured against an expected 400). The formula was underestimating. Random waits are now
      switched off on purpose (`UseJitter = false`). They exist to spread out a crowd of programs
      retrying at once, and there's only one timer. The note this replaced said the risk might happen.
      It was already happening.
- [x] **Closed the two gaps left above** (2026-09-30):
      - The formula now has its own test, `MinimumTotalTimeout_sums_an_exponential_schedule`, which
        needs no clock and no Docker. It runs five cases worked out by hand, including one with four
        tries, where three waits leave no room for a wrong multiplier. The Polly test now runs at three
        starting waits and try counts. So when one fails, the name says which side changed: the
        arithmetic or the real retries.
      - `Resilience_defaults_are_the_shipped_attempt_count_and_backoff` checks that the defaults are 3
        tries and a 2-second starting wait. Every other retry test overrides the wait to 1
        millisecond, so before this nothing would have noticed the default dropping to zero.

### The saved price itself

- [x] Keep the latest price per symbol in one shared, thread-safe dictionary
      (`ConcurrentDictionary<symbol, LatestQuote>`), holding a record that never changes after it's
      created. Swapping in a new price is then one step that can't be half-done. Built as
      `LatestQuoteCache` in `src/Aurum.App.Infrastructure.Pricing/Cache/`, registered once for the
      whole app in `Program.cs`.
- [x] **Not .NET's built-in memory cache (`IMemoryCache`).** It throws entries away after a set time,
      which is exactly wrong when checks can be hours apart. Whether a price is fresh has to be
      *worked out when it's read*, using the app's clock, not enforced by throwing it away.
- [x] Holds the price, whether a backup supplied it (`IsFallback`), and which services were tried
      (`AttemptedSources`). Offers `Age` and `IsStale`, measured against a setting that defaults to
      twice `PollInterval`. That's what makes the goal in §8 ("price visible within twice the check
      interval") something you can actually check, not just a hope.
      - `Age` is measured from when the service took the price (`ObservedAt`), not when the app got
        it, so a service stuck on an old price shows up as an ageing price.
      - Only a strictly newer price replaces the held one, so a slower backup can't move the
        displayed price backwards in time.
      - The setting is `PricePolling:StaleAfter`. The app refuses to start if it's at or below
        `PollInterval`.
      - 10 tests without Docker, plus 5 for the setting. The test for writers running at the same time
        was checked against a deliberately broken version, and it fails on every run.
- [x] **D-16 written up.**
- [x] **Reload at startup** from the newest price per symbol in the database. Otherwise a restart
      leaves `/api/v1/price/live` empty for up to a full check interval. The saved price has its own
      startup read (`EnsureWarmAsync`) for now, and the poller waits for it before its first check.
      Item 5 was meant to merge the two startup reads. It didn't: the price history doesn't keep the
      bid, ask or received time, so the saved price can't be rebuilt from it (D-17).
      - A reloaded price has an empty list of services tried, because this run of the app didn't see
        them. Whether it came from a backup is worked out from the current settings.
      - If the reload fails, the poller logs it and starts checking anyway, instead of stopping the
        app.
      - It goes through the same "newer only" rule, so it can never replace a newer live price.
      - 5 tests against a real database: newest price per symbol, safe to run twice, empty database,
        and the backup flag under two different service orders.
- [x] After each check, the timer does things in this order: **save in memory → save to the database →
      send to connected apps.** A database hiccup must not hide a price the app successfully fetched.
      The in-memory copy isn't the official record. Sending to connected apps came with item 7
      (D-19), and the events from item 6 are saved after that send.
      - Tested with a price the database refuses to save. The saved price still updates. I moved the
        memory write below the save to confirm the test catches the wrong order, and it did.
      - A failed check leaves the held price alone, and its age keeps growing. Also tested.
      - 113 tests pass in total on 2026-10-03.

---

## 5. How much did the price move · DONE · the most important piece · FR-1.4 · needed by 6

**The rule, word for word in the notes on the class:**

> A price move over a time window is either worked out from two real prices, spaced close enough to
> that window's length, or it is **no answer** (null). The feature never makes up a starting price:
> no filling with zero, no guessing between two prices, no reusing an older price. "No answer" means
> "I don't know", and everything that shows it must show it as unknown, not as zero.

With hours between prices, the 1-minute, 5-minute and 15-minute windows hold one price each, and
"latest minus the oldest in the window" gives 0.00%. That isn't "the price didn't move". It's "there's
no data". Mixing the two up is the purest form of the risk in §14, "delayed data misleading users".

- [x] **One ring buffer per symbol**, meaning a fixed-size list that overwrites its oldest entry when
      full. Size it for the longest window (1 day) and serve all six windows from it, finding prices by
      binary search (repeatedly halving the range, which works because the list is in time order). Not
      one buffer per window: that stores each price six times, keeps six cut-off points in step, and
      hands back the *oldest price still inside the window*, which is the wrong starting price.
- [x] Each entry is a small fixed value holding the time, the middle price and a number for which
      service it came from:
      `readonly struct Sample { DateTimeOffset ObservedAt; decimal Mid; byte SourceOrdinal; }`, kept in
      an array with a start position and a count. The size limit comes from a setting
      (`MaxSamplesPerSymbol`, default 8,640: 24 hours at one price every 10 seconds). The size is
      limited by design, not by hoping.
      - Each entry takes 40 bytes once padded, so 8,640 is about 340 KB per symbol, not the 200 KB first
        written here.
      - 8,640 at 10 seconds is exactly one day, which overwrites the very price the 1-day window
        starts from. The app now refuses to start unless the list holds one day plus the 1-day
        window's slack at the current check interval: 145 entries at 15 minutes.
- [x] **The starting price is the last one at or before the window start**, not the first one after
      it. Find the last price at or before "now minus the window". Using the first one after would
      quietly *shrink* the window: with prices 8 hours apart, a "1 hour move" would really be measured
      over 8 hours and still be labelled 1 hour. That's mislabelling instead of declining to answer.
- [x] No answer when:
      - the gap between the window start and the starting price is bigger than the allowed slack
        (`Tolerance(W)`, default half the window);
      - there are fewer than two prices;
      - every price is newer than the window start.
- [x] **Prices that arrive out of order: drop them, never re-sort.** Being in time order *is* what
      makes binary search work. Drop any price whose time is at or before the last one, log it at debug
      level, and **add one to a counter people can see**. From the outside, "the price stopped moving"
      and "the app is dropping every price" look the same. Re-sorting would give a list that's in order
      but isn't what really happened.
- [x] **Different services quoting slightly different prices: the most likely cause of false alarms.**
      Services disagree on the price of gold by a few dollars. So switching to a backup between checks
      looks like the price moved by exactly that amount. At a threshold of 0.25% in 5 minutes, that
      invents a big move that Phase 2 will then confidently explain. Each price records which service
      it came from, and a window whose starting and latest prices came from different services is
      flagged `CrossSource`. **Write in D-17 that this reduces the problem but doesn't fix it.** The fix
      is a correction per service, which needs data I don't have yet.
- [x] **Measuring how jumpy the price is (volatility) from three prices means nothing.** Require at
      least `MinSamplesForVolatility` prices (default 5), or report `Volatility = null`. Then the
      classifier's volatility rule simply *doesn't apply*, instead of giving a nonsense answer.
- [x] Reloading at startup reads
      `WHERE Symbol = @s AND ObservedAt >= now - Lookback ORDER BY ObservedAt DESC LIMIT @capacity`,
      newest first, then flips the order in memory. Newest first matches the existing index on
      `(Symbol ASC, ObservedAt DESC)`, so the database can use it.
      - `Lookback` is one day plus the 1-day window's slack (36 hours), not one day. The 1-day starting
        price is older than "now minus one day", so a one-day read skipped it and left the 1-day
        window empty for a day after every restart.
- [x] Startup loading is a method, **`EnsureWarmAsync(ct)`, safe to call more than once**. The timer
      waits for it before its first check. The endpoints do not wait for it: until the load finishes,
      they answer from whatever is held.
      - Unlike the saved price's reload, a second run isn't harmless here, so every caller waits on
        one shared load. A failed load lets the next caller try again. Not a separate
      background service: "background services start in the order they're set up" is a rule nobody
      re-reads before adding a new one, and breaking it shows up as an empty first result that looks
      like a normal fresh start.
- [x] `DeltaEngine` is created once for the whole app, and gets a way to create a fresh database
      connection for the startup read (`IServiceScopeFactory`). Same reasoning as `QuotaHandler`:
      something that lives for the whole app must not hold on to a database connection meant for one
      unit of work.
- [x] Tests: `Window_with_no_bracketing_sample_is_null_not_zero`, `Out_of_order_sample_is_dropped`.
      - 34 tests without Docker (the list, the calculator and its setting), 3 against a real database
        for the startup reload, and 1 new poller test. 151 tests pass in total on 2026-10-06.
      - I broke six rules on purpose to check the tests notice: "first price after" instead of "last
        before", no freshness check on the newest price, a one-day reload, no shared reload, a failed
        reload kept, and the poller not recording. Each one turned at least one named test red.
- [x] **D-17 written up**: the "no answer, not zero" rule, and the limits of the different-services
      flag.

---

## 6. Deciding which moves matter, and saving them as `PriceEvent` · DONE · BR-02 · needed by 8

*Done on 2026-10-07, in five steps ending at commit `17d3de1`. One change from the plan below: the
in-memory waiting period (`LastEmittedAt`) was dropped. The waiting period is checked in the database
instead, inside the insert, because the in-memory one is lost on restart and the unique rule alone
doesn't catch the repeat that follows. D-18 has the worked example.*

- [x] `PriceEvent`, built on the shared base with created and updated times (`AuditableEntity`), with
      these columns: `Symbol`, `DetectedAt`, `WindowCode`, `WindowStartedAt` and `WindowEndedAt`,
      `Direction`, `StartMid`, `EndMid`, `DeltaAbsolute`, `DeltaPercent`, `VelocityPercentPerMinute`,
      `Volatility` (can be empty), `SampleCount`, `SourceCode`, `BaselineSourceCode`, `IsCrossSource`,
      `ThresholdProfile`, `TriggeredRule`. Prices stored to 4 decimal places, ratios to 6. **No
      `ExplanationId`**: Phase 2 owns that side.
      - `Direction` is `Up` or `Down`, from the new constants class `PriceEventDirection`.
      - `SourceCode` and `BaselineSourceCode` must match a `price_sources` row, like `price_ticks`.
        To fill them, `DeltaEngine` now turns each price's per-process service number back into its
        code, and `WindowDelta` carries `StartSourceCode` and `EndSourceCode`.
- [x] `ThresholdProfile` is there because business rule BR-02 makes the thresholds a setting. So what
      an event means depends on settings that may have changed since. Adding the column now is free.
      Adding it later means going back over existing data.
      - `TriggeredRule` also saves the rule as text, e.g. `magnitude >= 0.50% (0.25% x2 cross-source)`,
        so a row still explains itself if someone changes the numbers without renaming the profile.
- [x] `SignificanceOptions.Windows` is a set of thresholds, one per window. A 0.25% move in 5 minutes
      and a 0.25% move in a day aren't the same kind of event. BR-02's 0.25% in 5 minutes is the
      starting default.
      - **The other five thresholds are guesses** (1m 0.15%, 15m 0.40%, 1h 0.75%, 4h 1.25%, 1d 2.00%)
        and need real numbers.
      - Defaults are in `appsettings.json` only. The settings reader can add windows but not remove
        them, so a default in code could never be switched off. A window left out is never checked.
      - The app refuses to start on a window key that isn't a window code, a threshold or waiting
        period of zero or less, a multiplier below 1, or an empty `ThresholdProfile`.
- [x] Windows flagged as crossing services need `CrossSourceMagnitudeMultiplier` times more movement
      (default 2.0) to count.
- [x] **`price_events` is an ordinary table, not a TimescaleDB one**, and the database change says why
      in a comment.
      - `price_ticks` had to become a TimescaleDB table in the very first change, because converting a
        table that's already full means moving all its data.
      - `price_events` gets a few dozen rows a day.
      - Most importantly, the prices table **deletes everything after 30 days**, and events must be kept
        longer than that. Making this a TimescaleDB table too invites someone to add the same deletion
        rule "for consistency", quietly wiping the product's history.
- [x] Stop the same event being saved twice. **Changed from the plan: both checks are in the database,
      in one insert statement (`PriceEventSql.InsertAsync`).**
      - ~~In memory: remember when each (symbol, window) last produced an event (`LastEmittedAt`), with
        a waiting period you can set.~~ Dropped. After a restart the next poll measures the same move
        with a newer end price, so the unique rule below doesn't match and the event is saved again.
        Instead the insert skips the row when the same symbol and window already has an event that
        ended inside the waiting period (`WHERE NOT EXISTS`). The waiting period is set per window
        (`Cooldown`) and measured in price time (`WindowEndedAt`), not on the wall clock.
      - In the database: **a "must be unique" rule on `(Symbol, WindowCode, WindowEndedAt)`**, kept
        as the safety net for an exact repeat. Save with "insert, or do nothing if it's already
        there" (`ON CONFLICT DO NOTHING`), instead of letting the save throw an error.
      - Events are saved after the poll's price is saved, so an event never points at a price the
        database failed to keep.
      - Not safe with two copies of the app polling at once: both could pass the `NOT EXISTS` check.
        The unique rule still stops exact repeats.
- [x] Windows inside each other (a 1-day move contains the 1-hour move, which contains the 5-minute
      one) each produce their own event in this batch. Merging them into one event belongs in Phase 2,
      with the explanation feature, which is what actually suffers from three explanations for one move.
      Noted in D-18.
- [x] ~~Database change adds the two new `price_sources` rows~~: done early, under item 2. It couldn't
      wait for this item, because the "must match a row" rule fails on the first switch to a backup,
      and item 3 delivers that.
- [x] Tests: `Restart_does_not_re_emit_the_same_event`, `Cross_source_delta_requires_higher_magnitude`.
      - Also `Restart_does_not_re_emit_within_the_cooldown`, the case the in-memory design misses, and
        `Event_after_the_cooldown_is_saved`, both against a real database in `PriceEventSqlTests`.
      - Without a container: `SignificanceClassifierTests`, `SignificanceOptionsTests`, and
        `Shipped_significance_thresholds_are_valid_and_match_BR02`.
      - `PricePollingServiceTests.A_poll_whose_window_crosses_its_threshold_writes_one_event`.
- [x] Check the tests notice when a rule is broken on purpose: drop the cross-service multiplier, drop
      the `NOT EXISTS`, and move the event insert above the price save. Each turned a named test red:
      - multiplier dropped → `Cross_source_delta_requires_higher_magnitude` and three others
        (rerun 2026-10-22)
      - `NOT EXISTS` dropped → `Restart_does_not_re_emit_within_the_cooldown` (rerun 2026-10-22)
      - insert moved above the save → `A_poll_whose_tick_fails_to_save_writes_no_event`
- [x] **D-18 written up**: why `price_events` isn't a TimescaleDB table, why the waiting period lives
      in the database, and that windows inside each other each produce an event.

---

## 7. Live updates to connected apps (SignalR `PriceHub`) · DONE · FR-5.3 · needed by 8

*Done on 2026-10-08, after replanning for D-5 (plan copied to
`plans/aurum-phase-1-item-7-live-updates.md`). One change from the original plan: the do-nothing
sender and its replacement were dropped. With every registration in `Program.cs` there is one
registration and no order to get wrong. D-19 has the reasoning.*

- [x] `IPriceBroadcaster` (the thing that sends prices to connected apps) is declared **in** the
      pricing code, in `Realtime/`. Its one method is `PublishAsync(symbol)`: the sender reads the
      held price and the moves itself. The pricing code never refers to SignalR directly, and pricing
      tests don't need SignalR at all.
      - ~~`AddPricingModule` sets up a do-nothing version (`NullPriceBroadcaster`) and
        `AddRealtimeModule()` replaces it.~~ Dropped: those methods no longer exist (D-5).
        `SignalRPriceBroadcaster` is registered directly in `Program.cs`.
- [x] ~~Pin the "do-nothing version first, then replace it" order with a test.~~ Dropped with the
      do-nothing version: there is no order left to pin.
- [x] A typed SignalR hub (`Hub<IPriceClient>`) with `Subscribe` and `Unsubscribe(symbol)`, over one
      group of listeners per symbol, named `price:{symbol}`. It's at `/hubs/price`.
      - The symbol is matched ignoring case and changed to its stored spelling, because group names
        are case-sensitive and `xauusd` would otherwise be its own group that never gets a price.
      - An unknown symbol is refused with a message listing the supported ones.
      - The hub reads the cache and the move engine directly, not through MediatR, until item 8
        decides otherwise.
- [x] **As soon as an app subscribes, send it the saved price and the latest moves.** Otherwise an app
      connecting three minutes into an eight-hour gap sees nothing for 7 hours 57 minutes, and "connected"
      looks exactly like "the feed is dead".
      - The hub joins the group first, then sends. The other order can miss a price sent in between.
      - With no price yet, the app still gets a message, with `quote: null`.
- [x] The data sent is its own set of records in `Hubs/` (`PriceUpdate`, `QuoteMessage`,
      `WindowMessage`), never the database classes. `Windows` always has all six window codes, and a
      window with no answer is `null`, so item 5's "no answer, not zero" rule survives the trip to the
      app.
- [x] If sending fails, log it and carry on. A price that reached the database is a success even if no
      app heard about it.
      - The send happens after the price is saved and before events are saved, in its own error
        handling, so a failed send never skips the events and a failed event never blocks the send.
- [x] Tests:
      - `PricePollingServiceTests`: `A_poll_publishes_after_the_tick_is_saved`,
        `A_failed_publish_still_saves_events`, `A_failed_save_does_not_publish`.
      - `PriceHubTests`, 7 tests over a real SignalR connection to an in-memory server, with no
        database: the held price on subscribe, `null` windows in the raw JSON, a `null` quote,
        symbol case, an unknown symbol, sends reaching only their own symbol's group, and
        unsubscribe.
      - 191 tests pass in total on 2026-10-08.
- [x] Check the tests notice when a rule is broken on purpose. Each of these turned a named test red:
      - send moved above the price save → `A_poll_publishes_after_the_tick_is_saved`,
        `A_failed_save_does_not_publish`
      - the send's error handling rethrowing → `A_failed_publish_still_saves_events`
      - symbol case not changed → `Symbol_case_does_not_split_groups`
      - a missing window sent as a zero record → `A_window_with_no_answer_arrives_as_null_not_zero`
- [ ] **The order inside `Subscribe` has no test.** When an app subscribes, the hub does two things:
      it adds the app to the symbol's group, then it sends the app the held price.
      - **What goes wrong if someone swaps them:** a poll can send a new price to the group in the
        moment between the two steps. The app isn't in the group yet, so it misses that price and shows
        the older one until the next poll, up to 15 minutes later.
      - **Why no test catches it:** I swapped the two lines on purpose and every test still passed. The
        gap lasts a few microseconds, and a test can't make a poll land inside it on demand.
      - **What protects it today:** only the comment above the two lines in `PriceHub.Subscribe`. Check
        that order in any review that touches the method.
      - **Why this box stays unticked:** every other rule in this item has a test that fails when the
        rule is broken. This one doesn't. Tick it only if a test is added that fails when the lines are
        swapped.
- [x] **D-19 written up**: direct registration over the do-nothing default, the hub reading pricing
      types directly until item 8, joining before sending, and the turned-down options.

---

## 8. Endpoints · 1 day · DONE

- [x] ~~`MapPricingModule(this IEndpointRouteBuilder)`.~~ Dropped: D-5 removed setup methods. The
      endpoints are ordinary controllers, and `Program.cs` already calls `app.MapControllers()`, so
      nothing new needed setting up. D-20 says why.
- [x] Routes start with `/api/v1`, not `/v1`. CLAUDE.md's controller rule fixes that prefix.
- [x] **`GET /api/v1/price/live`**: serves the saved price **only**, and never fetches a new one. With
      no saved price yet it answers 503 ("unavailable") and says why.
- [x] **`GET /api/v1/price/history`**: oldest first, from `from` up to but not including `to`. It pages
      with a cursor, which is a bookmark holding the last `(ObservedAt, Id)` seen, and caps the rows per
      page at 500. **A `from` older than the 30 days the database keeps gets 400 ("bad request") naming
      the limit.**
- [x] **`GET /api/v1/events`**: newest first, paged the same way. It can be filtered by window, and by
      size of move, so a fall counts as well as a rise.
- [x] **`GET /api/v1/price/sources`**: for each configured service, in priority order: whether it's
      switched on, its last success and failure, its breaker state, and its requests used, limit,
      remaining and reset time. Remaining is 0 once the provider has turned the app away, whatever
      the counter says.
- [x] The unused `price_sources.IsEnabled` column is deleted (migration `DropPriceSourceIsEnabled`).
- [x] Tests: a controller, handler and validator test file for each endpoint. The paging and
      sources handlers run against a real database. 277 tests pass in total on 2026-10-15.
- [x] Check the tests notice when a rule is broken on purpose. Each of these turned a named test red:
      - history cursor `>` changed to `>=`, or the `Id` half dropped →
        `Handle_TwoRowsWithTheSameTimeSplitAcrossAPage_NeitherRepeatsNorSkips`
      - the same two changes in events →
        `Handle_EventsFromOnePollSplitAcrossAPage_NeitherRepeatNorSkip`
      - events size filter without `abs` → `Handle_MinPercentMatchesFallsBySize`
      - the "rejected means 0 remaining" rule removed →
        `Handle_ProviderRejected_ReportsZeroRemainingAndKeepsTheRealCount`
      - `PriceTick.Retention` set to 31 days → `PriceTicks_retention_policy_matches_PriceTick_Retention`
      - the 503 branch removed → `GetLive_WithNoHeldPrice_Returns503WithReason`
- [x] **D-20 written up**: controllers instead of a second setup method, Application reading the
      pricing project directly, the hub keeping its direct reads, open endpoints, cursor paging, and
      the dropped column.
- [x] Try the four endpoints by hand against `docker compose up`. Done.

---

## 9. Hook up deployment · DONE

- [x] `docker-compose.yml` and `.env.example` include the new per-service settings. The one that was
      missing is `Enabled` for each service. Compose passes on only the variables it lists, so before
      this, `PriceSources__ApiNinjas__Enabled=false` in `.env` never reached the app, and the
      fallback check under "Done when" could not be run as written. The other new settings since
      item 2 (the price-move and event thresholds, `StaleAfter`, the circuit breaker) stay in
      `appsettings.json` only, like the other two services' limits.
- [x] Update CLAUDE.md with: the setup change from item 8, the fallback list in the request counter
      section, and the "no answer, not zero" rule from item 5. The last two were already there (the
      request chain diagram, and the price-move and live-update sections). Added: controllers need no
      registration beyond `MapControllers()`, which variables compose passes on, and which connection
      string key the app reads.
- [x] Run `dotnet format`. It changed nothing.
- [x] README and every guide in `docs/` brought up to item 8: the four endpoints, the deleted
      `IsEnabled` column, the test count, and the compose rule above.

---

## 10. Test tools · DONE

*Done on 2026-10-15. Most of the tools were already built by earlier items that needed them. This
item added the last three: `TickReplay`, `AurumApiFactory` and `DeltaEngineReplayTests`. D-21 has the
reasoning.*

Existing pieces reused: `Infrastructure/PostgresFixture.cs`, `Infrastructure/ListLogger.cs`,
`Infrastructure/TestPriceSources.cs`, and the fake web handler approach in `QuotaHandlerTests.cs`
(now `Infrastructure/CountingHandler.cs`).

- [x] `StubPriceSource`: returns a scripted price or error, and counts how often it's called.
      - Built under item 3 as **`ScriptedPriceSource`**, for the fallback list tests. It has ready-made
        versions that succeed, fail, or are out of requests. `ScriptedPriceFeed` was added beside it
        at the same time, a stand-in for the whole fallback list, for the poller tests.
- [x] `RecordingBroadcaster` (remembers what would have been sent to apps) and `TickReplay` (feeds in a
      list of prices).
      - `RecordingBroadcaster` was built early under item 7, which needed it. It can also run a step
        inside each send, to look at the database at that moment or to throw.
      - `TickReplay` reads the replay file below and turns it into one price per minute. It then feeds
        each price to the price-move feature and the classifier, moving a fake clock to each price's
        time first, the way a poll would.
- [x] `AurumApiFactory`, a test version of the whole API (`WebApplicationFactory<Program>`).
      - `public partial class Program` was already at the end of `Program.cs`, added under item 3 for
        `ResilienceWiringTests`.
      - It runs the real `Program.cs` against the test database. It removes the price timer
        (`PricePollingService`) and swaps the three price services for stand-ins that fail without
        making a web request. So no test can spend a real request, and nothing runs on a timer that
        the test doesn't control.
      - With the timer gone, nothing fills the saved price. A test that needs one records it into
        `ILatestQuoteCache` itself.
      - Needed one new package, `Microsoft.AspNetCore.Mvc.Testing`, which provides
        `WebApplicationFactory`.
      - `AurumApiFactoryTests`, 3 tests: no timer and no real price service in the test API; `/live`
        answers 503 until a price is held, then serves it; `/sources` lists all three services in
        priority order.
- [x] `DeltaEngineReplayTests`: feeds seven hours of hand-written prices through the price-move
      feature and the classifier with a fake clock, and checks the exact set of events that comes out.
      **The test data is written by hand, not recorded.** Free minute-by-minute gold prices aren't
      available, and a real day's prices come with no labels saying what should happen. The test
      would just lock in whatever the code did on day one, which looks thorough and checks nothing.
      - **Changed from the plan:** the file, `Modules/Pricing/DeltaEngineReplay.csv`, lists stretches,
        not single prices. Each row says "from this minute to that one, go in a straight line from this
        price to that one, on this service". A file of 400 single prices is too long to write or check
        by hand. D-21 says why.
      - Each stretch has a note saying what it's for:
        - a 0.4% jump in 5 minutes that must produce an event. It produces exactly four 5-minute
          events, one per poll that still sees the jump. The classifier has no waiting period; that's
          applied when saving, in the database (D-18).
        - a slow 1% fall over 3 hours that must **not** trigger the 5-minute window
        - a 30-minute gap where every short window must give no answer, followed by a 0.3% step that
          *would* fire if a window were measured across the gap
        - a switch between services partway through, with a $3 difference. The 5-minute move at the
          switch is 0.30%, over the 0.25% threshold. It must **not** produce an event, because a move
          across two services needs twice the threshold.
      - The noise on each price comes from a fixed seed, using a C# copy of mulberry32 from
        `app/src/fixture/rng.ts`, so the prices come out the same every time.
      - The test uses its own thresholds, not the shipped ones, because five of those are placeholders
        that will be tuned.
- [x] Check the tests notice when a rule is broken on purpose. Each of these turned a named test red:
      - the cross-service multiplier removed → `Replay_produces_exactly_the_expected_events`,
        `A_switch_between_services_moves_enough_to_fire_but_does_not`
      - the check on how far a starting price may sit from the window start removed →
        `Replay_produces_exactly_the_expected_events`, `After_a_gap_every_short_window_gives_no_answer`
- [x] 285 tests pass in total on 2026-10-15.
- [x] **D-21 written up**: stretches instead of single prices, the test's own thresholds, and what the
      test API removes.

---

## Done when

- [x] Real prices arriving from the live API on a schedule (0)
- [x] Three services set up, each with its own row in the request counter (2)
- [x] Switch off the primary, and `/api/v1/price/live` keeps serving with `isFallback: true`, with no gap
      an app would notice (3, 4, 8). How to check it:
      - Use `PriceSources__ApiNinjas__Enabled=false`, not unplugging the network.
      - `api-ninjas` has `Priority: 1`. Switching off a backup changes nothing about which service is
        used, and passes this check without testing the fallback list at all.
      - Switching off the primary makes `goldapi.io`, with its 100 requests a month, the primary. So in
        the same command, raise `PricePolling__PollInterval` above the startup check's minimum, or the
        app refuses to start before the fallback is ever reached.
- [x] The hand-written test data produces exactly the expected set of `PriceEvent`s (5, 6, 10).
      Checked by `DeltaEngineReplayTests.Replay_produces_exactly_the_expected_events`.
- [x] An app that subscribes partway through a gap immediately receives the saved price and moves (7).
      Checked by `Subscribe_sends_the_held_price_and_moves_immediately`; not yet tried by hand against
      `docker compose up`.
- [x] `curl 'localhost:8080/api/v1/price/history?from=2020-01-01T00:00:00Z'` answers 400 and names the 30-day limit (8)
- [x] Starting from an empty database works (9). Checked at the time with `down -v`. Since Phase 2
      item 0 made both volumes `external`, an empty start means removing and recreating
      `aurum_aurum-postgres-data` by hand (`docs/code-overview.md`, section 16).
- [x] D-17 to D-20 written up with the options turned down (each item). D-9 to D-19 are done.

**Deliberately not in this batch:** the dashboard app and its under-1.5-seconds goal, logins, limiting
how often people can call the API, paid tiers, economic and news data, and the paid GoldAPI plan. The
paid plan is still a condition of going live, not of building.
