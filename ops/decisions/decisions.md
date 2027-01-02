# Aurum decision log

This file records the big decisions in this project: what I chose, why, and what I turned down.
It's the record that lasts. The plan documents in `plans/` are not tracked by git, so a fresh copy of
the repository has this file and nothing else explaining why the code looks the way it does.

D-1 to D-8 started life as the decisions I made before building, in `plans/aurum-phased-plan.md`.
From D-9 on, each one is written down when it's made.

**The numbers are permanent.** Code and other docs point to them. For example, the notes on
`PostgresQuotaGovernor` point to D-7, and `docker-compose.yml` points to D-3. So when a decision
changes, I edit its entry instead of renumbering. A number is only handed out when a decision is
actually made, never held back for planned work.

A few terms used throughout:

- **Poll**: one scheduled "go get the gold price" check.
- **Attempt**: one request sent to a price service. A poll can take up to three attempts if the
  first ones fail.
- **Lease**: one request taken from a service's monthly allowance. The app takes a lease just before
  each attempt goes out.
- **Primary**: the price service tried first. **Backups** are the ones tried after it.
- **Plan references** such as §8, FR-4.2 or BO-4 point to sections, requirements and business goals
  in the untracked `plans/` documents.

## Contents

When you add a decision, add a line for it here too.

- [The machine these decisions were made on](#the-machine-these-decisions-were-made-on)
- [D-1 — Expo or plain React Native](#d-1--expo-or-plain-react-native)
- [D-2 — Which charting library](#d-2--which-charting-library)
- [D-3 — Which database image](#d-3--which-database-image)
- [D-4 — A symbol on every price](#d-4--a-symbol-on-every-price)
- [D-5 — How the code is divided up](#d-5--how-the-code-is-divided-up)
- [D-6 — How big a machine the AI models need](#d-6--how-big-a-machine-the-ai-models-need)
- [Findings that changed the plan](#findings-that-changed-the-plan)
- [What the groundwork actually proved](#what-the-groundwork-actually-proved)
- [D-7 — The request counter](#d-7--the-request-counter)
- [D-8 — Free or paid GoldAPI plan](#d-8--free-or-paid-goldapi-plan)
- [D-9 — Looking up each service's settings, and checking settings that are nested](#d-9--looking-up-each-services-settings-and-checking-settings-that-are-nested)
- [D-10 — Where the check interval lives, and whose allowance has to pay for it](#d-10--where-the-check-interval-lives-and-whose-allowance-has-to-pay-for-it)
- [D-11 — Three free services instead of the paid plan](#d-11--three-free-services-instead-of-the-paid-plan)
- [D-12 — Finding the price services: all of them, sorted, not each by name](#d-12--finding-the-price-services-all-of-them-sorted-not-each-by-name)
- [D-13 — The time limit per try lives in the retry setup, not on the web client](#d-13--the-time-limit-per-try-lives-in-the-retry-setup-not-on-the-web-client)
- [D-14 — The fallback list's circuit breaker is my own, not Polly's](#d-14--the-fallback-lists-circuit-breaker-is-my-own-not-pollys)
- [D-15 — The startup check counts tries, not checks](#d-15--the-startup-check-counts-tries-not-checks)
- [D-16 — The latest price is kept in the app's memory, and its age is worked out when it's read](#d-16--the-latest-price-is-kept-in-the-apps-memory-and-its-age-is-worked-out-when-its-read)
- [D-17 — A price move is worked out from two real prices, or it is "no answer"](#d-17--a-price-move-is-worked-out-from-two-real-prices-or-it-is-no-answer)
- [D-18 — Big price moves are saved as events, and the waiting period between them lives in the database](#d-18--big-price-moves-are-saved-as-events-and-the-waiting-period-between-them-lives-in-the-database)
- [D-19 — Live prices go to connected apps through one SignalR sender, set up directly in `Program.cs`](#d-19--live-prices-go-to-connected-apps-through-one-signalr-sender-set-up-directly-in-programcs)
- [D-20 — The read endpoints are ordinary controllers, and the Application layer reads the pricing code directly](#d-20--the-read-endpoints-are-ordinary-controllers-and-the-application-layer-reads-the-pricing-code-directly)
- [D-21 — The replay test is written as stretches, and the test API removes the poller and the price services](#d-21--the-replay-test-is-written-as-stretches-and-the-test-api-removes-the-poller-and-the-price-services)
- [D-22 — FRED figures are stored as first published, and FRED stays out of the quota chain](#d-22--fred-figures-are-stored-as-first-published-and-fred-stays-out-of-the-quota-chain)
- [D-23 — BLS supplies the release-morning figure, and FRED's first published value replaces it](#d-23--bls-supplies-the-release-morning-figure-and-freds-first-published-value-replaces-it)
- [D-24 — App logging is its own project](#d-24--app-logging-is-its-own-project)
- [D-25 — The app's own log lines go to the database only](#d-25--the-apps-own-log-lines-go-to-the-database-only)
- [D-26 — The release calendar wakes the macro timer, and BLS is read inside it](#d-26--the-release-calendar-wakes-the-macro-timer-and-bls-is-read-inside-it)
- [D-27 — A figure's age is counted from when it came out, and the snapshot shows only what was public then](#d-27--a-figures-age-is-counted-from-when-it-came-out-and-the-snapshot-shows-only-what-was-public-then)
- [D-28 — The Fed's rate decisions are a hand-kept list in the release calendar](#d-28--the-feds-rate-decisions-are-a-hand-kept-list-in-the-release-calendar)
- [D-29 — News comes from three RSS feeds, is filtered before it's saved, and is read every 15 minutes](#d-29--news-comes-from-three-rss-feeds-is-filtered-before-its-saved-and-is-read-every-15-minutes)
- [D-30 — The Ollama client is its own project, sends one request at a time, and accepts only answers of a fixed shape](#d-30--the-ollama-client-is-its-own-project-sends-one-request-at-a-time-and-accepts-only-answers-of-a-fixed-shape)
- [D-31 — Sign-in uses a random token checked in Redis, and every endpoint needs it unless marked open](#d-31--sign-in-uses-a-random-token-checked-in-redis-and-every-endpoint-needs-it-unless-marked-open)
- [D-32 — Events are grouped into moves by their end times, and each move is explained once](#d-32--events-are-grouped-into-moves-by-their-end-times-and-each-move-is-explained-once)
- [D-33 — The store of past moves is seeded once from a hand-downloaded daily price file, through raw SQL](#d-33--the-store-of-past-moves-is-seeded-once-from-a-hand-downloaded-daily-price-file-through-raw-sql)
- [D-34 — Only the Data project uses `AurumDbContext`](#d-34--only-the-data-project-uses-aurumdbcontext)
- [D-35 — No entity leaves the Data project: repositories return DTOs and take input records](#d-35--no-entity-leaves-the-data-project-repositories-return-dtos-and-take-input-records)
- [D-36 — Moves wait for their explanation in the database, and each gets a fixed number of attempts](#d-36--moves-wait-for-their-explanation-in-the-database-and-each-gets-a-fixed-number-of-attempts)
- [D-37 — The explanation endpoints show news sources to Admins only, list every status, and leave out the prompts](#d-37--the-explanation-endpoints-show-news-sources-to-admins-only-list-every-status-and-leave-out-the-prompts)
- [D-38 — An Admin can sign out everyone but the session that asked](#d-38--an-admin-can-sign-out-everyone-but-the-session-that-asked)
- [D-39 — Registrations live in `Aurum.App.ServiceRegistration`, one method per area](#d-39--registrations-live-in-aurumappserviceregistration-one-method-per-area)
- [D-40 — The first app is a web app in its own container; phones and alerts come later](#d-40--the-first-app-is-a-web-app-in-its-own-container-phones-and-alerts-come-later)
- [D-41 — How the `web` container serves the app and reaches the API](#d-41--how-the-web-container-serves-the-app-and-reaches-the-api)
- [D-42 — The web app's live connection belongs to the store, not to a screen](#d-42--the-web-apps-live-connection-belongs-to-the-store-not-to-a-screen)
- [D-43 — The chart breaks its line where there are no prices, not by a market calendar](#d-43--the-chart-breaks-its-line-where-there-are-no-prices-not-by-a-market-calendar)
- [D-44 — New users replace their temporary password and add a profile first; deactivated accounts can come back](#d-44--new-users-replace-their-temporary-password-and-add-a-profile-first-deactivated-accounts-can-come-back)
- [D-45 — HTTPS waits until the app leaves this machine](#d-45--https-waits-until-the-app-leaves-this-machine)
- [D-46 — The web app installs its packages with pnpm](#d-46--the-web-app-installs-its-packages-with-pnpm)
- [D-47 — GoldAPI Pro is the only price service, checked every minute](#d-47--goldapi-pro-is-the-only-price-service-checked-every-minute)
- [D-48 — Each price service says whether "too many requests" ends its month](#d-48--each-price-service-says-whether-too-many-requests-ends-its-month)

## The machine these decisions were made on

| | |
| --- | --- |
| Graphics card | NVIDIA GeForce RTX 5070 Ti Laptop, **12 GB of video memory** |
| .NET SDK | 10.0.110 |
| Docker / Compose | 29.6.2 / v5.3.1 |
| Node | 24.11.0 |
| Ollama | 0.40.9 (pinned in `docker-compose.yml`) |

## D-1 — Expo or plain React Native

**DECIDED: Expo (its toolkit plus its cloud build service, EAS Build).**

*Since decided (D-40):* phones moved out of Phase 4 into a later phone phase. "Phase 4" below
means that phase.

**I made this call without running the planned experiment.** No app was ever created to test it, so
this is a judgement based on what each option is documented to do, not on a measurement. Here's what
that costs, so nobody later mistakes it for a tested choice: I have not checked that every phone
feature the app needs is available in Expo. If one turns out not to be, I'd find out halfway through
Phase 4. At that point I'd have to take the app out of Expo's managed setup (`expo prebuild`) and
build three separate build setups by hand, right when getting into the app stores is the most urgent
thing.

I accepted that because the other option is worse for one developer working alone. Plain React
Native means looking after the web, iPhone and Android build setups from day one. Expo gives these for
free: running on the web, push notifications (FR-4.2), and automated builds for both app stores
(Phase 4). The risk can also be dealt with early. Checking that the needed phone features exist is
cheap, and the right time to do it is when the app is first created, not in Phase 4.

## D-2 — Which charting library

**PARTLY DECIDED: TradingView's `lightweight-charts` for the website only. The phone chart is put off
until Phase 4.**

*Since decided (D-40):* phones moved out of Phase 4 into a later phone phase. "Phase 4" below
means that phase.

**This is a postponement, not a measurement.** The comparison experiment was never run. The `app/`
folder was created, but the test harness, the scripted swipes and pinches, and the three trial chart
versions were never written. So there are no speed numbers behind this choice, and no target that
`lightweight-charts` was shown to meet.

What I actually decided is the smaller question. The website comes first and is web-only, and
`lightweight-charts` is the best option for the web. Choosing it needs no experiment, because on the
web none of the other candidates come close. The chart sits behind its own component with a narrow
interface, so the phone decision stays cheap to make later.

### What is put off, and why Phase 4 is the right time

The real question the experiment was meant to answer: can one chart work on both web and phones, or
does the product need two? That can only be answered on a real phone with real finger gestures, and
there's no phone app until Phase 4. Running it now would mean measuring on a phone app I don't have
yet, with code I haven't written yet.

The two options Phase 4 will choose between:

- **One chart everywhere**: build the chart by hand with `@shopify/react-native-skia` (a drawing
  library that runs on phones, and on the web through WebAssembly). Choosing this in Phase 4 means
  replacing the web chart too.
- **Separate web and phone charts**: keep `lightweight-charts` on the web and add `victory-native`
  (or similar) on phones. Two charts to keep matching for as long as the product exists.

**Decide the pass mark before taking the first measurement.** Write down how slow a frame has to be
(for the slowest 5% of frames) before two separate charts are worth it, before any numbers exist. A
pass mark picked after seeing the numbers just justifies whichever option happened to win.

Record these alongside each set of measurements, because the numbers can't be compared without them:

- **What "frame finished" means for each option.** They finish drawing in different places. Skia
  draws on its own thread, `lightweight-charts` goes through the browser, and `victory-native` goes
  through a React re-render. One shared frame counter across all three would compare different things
  and crown a winner that only exists because of how it was measured.
- **Whether the option was thinning out the data, and how.** `lightweight-charts` skips points
  it can't show, and that can't be turned off. A hand-built Skia chart only does that if you write
  it. Full-detail Skia against thinned-out `lightweight-charts` is not a fair comparison.
- **Which phone, and in what order the tests ran.** A phone that has been running for several
  minutes has heated up and slowed itself down. It's not the same phone that produced the first row.

The test data is worth keeping for it: 30,000 made-up one-minute gold prices, with weekend gaps,
generated from the fixed starting value `0x601d` so the same data comes out every time
(`app/src/fixture/`). It can also be reused later to replay prices into the "how much did the price
move" feature. It's the only part of the experiment that still exists. The test harness, the trial
screens and the per-library code were deleted, along with the two chart libraries that weren't
chosen. Phase 4 starts its comparison from that test data and an empty folder.

**Changed 2026-12-28:** the test data generator (`app/src/fixture/`) has been deleted too, because
nothing used it. Whoever runs the comparison can get it back from git history.

### What this costs BO-4, not yet paid

BO-4 is the business goal of "one codebase reaching web, iPhone and Android". Using
`lightweight-charts` on the web doesn't break that yet, because there's no phone code for it to
differ from. But it does rule out the cheapest outcome. If Phase 4 picks one chart everywhere, the web
chart gets rewritten in Skia instead of kept.

If Phase 4 picks separate charts instead, this is what giving up on BO-4 costs:

- Two charts to keep with the same features forever. Every axis label, tooltip, annotation and
  gesture gets built twice, and the two drift apart.
- A chart bug has to be reproduced and tested on each platform separately.
- `lightweight-charts` only works in a web page, so the line between the two charts is a hard one.
  Any code above the chart that needs to reach into it has to be written against two different
  interfaces. The chart's own component exists to contain that, so keep its interface small and keep
  chart-library types out of it.

When Phase 4 settles this, write down the trade-off plainly. If one chart everywhere wins, this entry
should say that separate charts were measured and turned down, not that they were never considered.

## D-3 — Which database image

**DECIDED: `timescale/timescaledb-ha:pg17`.** I confirmed the tag exists on Docker Hub. It's
Postgres with two add-ons: TimescaleDB, for storing prices over time efficiently, and pgvector, for
the AI search planned in Phase 2. Both add-ons are switched on in `ops/db/init/01-extensions.sql`.
That script runs once, as the database's all-powerful admin user, the first time the database starts
on an empty disk. So if the image ever stops including either add-on, the very first start fails
loudly.

`SchemaTests.Pgvector_is_available_for_phase_two` checks that pgvector really is there. **It has been
run and passes** against the real image (2026-08-10).

Note for Phase 5: `AurumDbContext.OnModelCreating` also switches both add-ons on, so the first
database change script says "create this add-on if it isn't there already". The startup script has
already created them by then, so the database skips that line. The app logs into the database as that
same admin user today. When it gets its own user with only the permissions it needs, that line will
still work, as long as the startup script has run first. Without it, the limited user is refused
permission to create pgvector.

**Corrected 2027-01-01:** this note used to say that line would start to fail for a limited user. I
ran the "create if it isn't there" statements as a non-admin user on the `pg17` image: they are
skipped when the add-on exists, and pgvector is refused when it doesn't. The full set of change
scripts has not been run as a limited user.

**Changed 2027-01-01: every image is now pinned to one exact build.** The `pg17` tag moves when a new
version is published. By this date it pointed to Postgres 17.12 with TimescaleDB 2.32.3, while my
machine still ran 17.10 with 2.29.1. A new machine would have got a different database from mine.

Postgres, Redis, both .NET images, Node and nginx now name a version and a digest, which is a
fingerprint of the image's contents. The version alone isn't enough, because publishers rebuild
images under the same version. Docker uses the digest; the version is there for people to read.
Ollama is pinned by version only.

- Postgres and Redis stay on the builds I was already running, so my data didn't move to a new version.
- The tests name the Postgres and Redis images themselves. Change `PostgresFixture.cs` and
  `RedisFixture.cs` together with `docker-compose.yml`.
- The cost: security fixes arrive only when I update a pin by hand.

## D-4 — A symbol on every price

**DONE.** Every price row has a `Symbol` (default `XAUUSD`, meaning gold priced in US dollars, from
`SupportedSymbol.Gold`; it was called `PriceSymbols.Gold` when this was written). It's in the very first database change.

Two things that follow from it:

- The `price_ticks` table is identified by two columns together, `(ObservedAt, Id)`, not by `Id`
  alone. TimescaleDB stores the table in one chunk per day, sorted by time. It refuses any "must be
  unique" rule that leaves out the time column, so a key on `Id` alone makes setting up the table
  fail.
- Turning `price_ticks` into a TimescaleDB table, and the rule that deletes prices after 30 days, were
  **moved into the very first database change**. The phase plan had them in Phase 1. On an empty
  table that's a quick structural change. On three months of stored prices it becomes a slow job of
  moving all that data.

## D-5 — How the code is divided up

**REPLACED (2026-09-26). Originally: one project, `Aurum.Api`, with a folder per feature area, and
each area setting up its own services through one `Add<Module>Module` method. Now: eight projects
(five until D-24, six until D-30, seven until D-31) following the layer table in `docs/best-practices-api.md`, with
every service set up in `src/Aurum.Api/Program.cs`.**

*Since D-39:* the registrations moved to `Aurum.App.ServiceRegistration`, one method per area,
which `Program.cs` calls in order. Only the ones that name a type in `Aurum.Api` stay in
`Program.cs`. The rest of this entry describes the rule as it was.

The original reasoning still stands on its own terms, and I've kept it here rather than deleting it.
The change was a change of direction, not a discovery that the first choice was wrong. One project
meant one build, one thing to deploy, and one set of library versions. And the `Add<Module>Module`
methods meant `Program.cs` didn't need to know what was inside each area.

What changed is the shape I'm aiming for. The guides in `docs/` now describe a layered solution:
shared basics, database code, business rules, and the web layer. Requests are handled by the MediatR
library, with reading and writing kept apart (see `docs/cqrs-guide.md`). That shape only means
something if the layers are separate projects. "The business rules layer never makes web calls" is
only a comment when the layers are folders. When they're projects, breaking it won't compile. The
rule for setting up services changed at the same time: everything goes in `Program.cs`.

The layout, and the three places it differs from the table:

```
src/Aurum.App.SharedKernel/            depends on nothing, by design
src/Aurum.App.Infrastructure.Data/     the database: context, tables, changes, saving
src/Aurum.App.Logging/                 the app's own log (moved out of Application by D-24)
src/Aurum.App.Infrastructure.Pricing/  price services, request counting, circuit breakers, the timer
src/Aurum.App.Infrastructure.AI/       the Ollama client, the prompt files' loader, the startup check (D-30)
src/Aurum.App.Application/             request handling rules, pipeline steps
src/Aurum.Api/                         Program.cs, controllers
```

`Aurum.App.Infrastructure.Pricing` is a project the table doesn't list. The price services are
outside web services the app calls, and the price timer is a background job. Neither is "database
queries and saving", and neither is a business rule. Putting them in `Infrastructure.Data` would have
broken that project's own "never makes web calls" rule on day one.

`Aurum.App.Infrastructure.AI` isn't in the table either, for the same reason: it calls Ollama, an
outside program, and holds a background job. D-30 explains why it is a project of its own and not a
folder in the pricing project.

`Aurum.Api` can see all seven other projects, not just the ones the table allows. That's because it's
where everything gets connected together, and it has to be able to name everything it connects. The
table's rule still applies to the code in `Controllers/`. The thing it actually forbids is a
controller going around MediatR to reach database or pricing code directly.

*Since D-34:* seeing a project is not permission to use its database context. Only the Data project
uses `AurumDbContext`. `Program.cs` names it once, to register it, and nowhere else.

**What moving all setup into `Program.cs` costs, written down so nobody mistakes it for a bug later:**

*Since D-39:* the internal types listed below are named by `Aurum.App.ServiceRegistration`, not
`Aurum.Api`, so the `InternalsVisibleTo` grants name that project. `AddPriceSource<T>` and
`AddOllama` moved there too (`PricingRegistration.AddPriceSource<T>`, `AddAurumOllama`). The clash
cost in the last point is what D-39 pays down.

- `Aurum.App.Infrastructure.Pricing` lets `Aurum.Api` see its internal types (with
  `InternalsVisibleTo("Aurum.Api")`). Five types stay internal: `SourceCircuitStore`,
  `QueryKeyAuthHandler`, `RegisteredPriceSource`, and the two settings checkers. `Program.cs` needs to
  name all of them. The other option was making them public just so they can be set up, which shows
  far more to the rest of the code than this one exception does.

  *Since D-20:* `SourceCircuitStore` is public, so the sources endpoint can read every circuit. Its
  constructor and `For()` stay internal. Eleven internal types are named in `Program.cs`:
  `QueryKeyAuthHandler`, `RegisteredPriceSource`, the two settings checkers, `LatestQuoteCache`,
  `DeltaEngine`, `FailoverPriceFeed`, `FredImporter`, `MacroPollingService`, and since D-29
  `NewsImporter` and `NewsPollingService`.

  *Since D-30:* `Aurum.App.Infrastructure.AI` lets `Aurum.Api` see its internal types in the same
  way. `Program.cs` names three of them: `OllamaOptionsValidator`, `OllamaClient` and
  `OllamaStartupCheck`.
- `Program.AddPriceSource<T>` had to become a method on the `Program` class, not a function written
  inside `Program.cs`'s top-level code. Functions written that way can't be reached from the test
  project. `ResilienceWiringTests` pins down the order of two lines in that method: the retry setup
  must come before `QuotaHandler`, the request counter. Without the test, that would be the one piece
  of setup in the pricing code with no test, and getting it wrong means requests go uncounted (D-7).

  *Since D-30:* `Program.AddOllama` is a method on `Program` for the same reason. The tests for the
  Ollama client's lock and retries call it, so they test the setup the app really uses.
- `Program.cs` grows with every feature, and two people changing it at once will clash every time.
  That's the real ongoing cost. This decision does nothing to reduce it. I accept it.

Turned down: **keeping the `Add<Module>Module` methods alongside the new projects.** It suits the
feature boundaries, and the layered guides don't actually forbid it. I turned it down because the
instruction was clear, and applying a setup rule halfway is worse than either rule applied fully. If
some setup is in `Program.cs` and some is hidden behind methods, anyone adding a third thing has to
read both first.

Turned down: **one setup file per layer**, which `cqrs-guide.md` itself suggests for repositories.
Same reason. If clashes in `Program.cs` become the biggest cost, this is the first thing to
reconsider. Reconsidering it means updating this entry, not quietly adding a file.

## D-6 — How big a machine the AI models need

**DECIDED (2026-10-24), without a quality test.** The main model is `gemma4:12b-it-qat`, and it both
writes and checks explanations, with different instructions for each. That departs from FR-2.4, which
asks for a second, lighter checking model: the card holds one model at a time (see "What I expected
before measuring"). I measured
three candidate models on the real graphics card, using Ollama (the program that runs AI models
locally). `qwen3:14b` is ruled out because it doesn't fit on the card. `gemma4:12b-it-qat` and
`qwen3.5:9b` both fit, and both are fast enough. I picked Gemma without running the planned quality
test (see "Why there is no quality test" below). The embedding model, which turns text into lists of
numbers so the app can find similar past price moves, is `nomic-embed-text`. I chose it without
measuring it (see below).

### What I expected before measuring

The graphics card has 12 GB of memory. A large AI model (around 30 billion settings, compressed to
the usual 4-bit level, called q4_K_M) needs about 18 GB and won't fit. So the plan's fallback of
"use bigger local models" (§10) isn't available. I estimated that the largest model that fits
comfortably is about 14 billion settings at q4_K_M, needing about 9 GB. The measurements below show
that estimate was too low.

12 GB holds roughly *one* useful model at a time. A 14-billion-setting main model (about 9 GB) plus a
small 4-billion one for checking relevance (about 3 GB) is right at the memory limit. Ollama would
then swap models in and out, which turns a relevance check that should take 0.2 seconds into a
15-second model load. **So the rule for choosing models is to keep as few different models loaded as
possible.** That points to one main model doing the explaining, checking and summarising (with
different instructions for each job), plus one embedding model.

I estimated a 14-billion-setting model would write about 40 to 60 word-pieces a second, so a
400-piece explanation would take about 10 seconds, well inside the 5-minute target (§12, §16). I
expected the real risk to be quality, not speed: Phase 2's target is that at least 70% of
explanations pass checking on the first try, at 60% confidence or more. If that misses, the fix has
to be better instructions and better supporting information, not a bigger model.

### How I measured

`ops/bench/round1.py` ran each model at two context window sizes. The context window is how much
text the model reads at once. I measured at 16,384 word-pieces (the realistic target) and 32,768
(room to spare). My rough estimate of a real prompt is about 10,000 word-pieces: about 60 gold-related
articles at about 80 word-pieces each, plus economic figures, similar past moves and the instructions.

Each run sent about 10,000 word-pieces of filler text taken from `docs/`, capped the answer at 400
word-pieces, and fixed the randomness (temperature 0, seed 42). Thinking mode, where the model writes
out its reasoning before answering, was off. Each setting ran three times, and every run started
with no model loaded. The raw results are in `ops/bench/round1-20261024-0121.jsonl` (all three
models) and `ops/bench/round1-20261024-0147.jsonl` (a second run of the two finalists, after the
card's speed changed during the first).

### What I measured

"Card memory" is what `nvidia-smi` reported with the model loaded. The finalists' rows are from the
second run, where every run was at full speed and the three runs of each setting agreed within
about 1%.

| Model | Context | Share on the card | Card memory | Reads (word-pieces/s) | Writes (word-pieces/s) |
|---|---|---|---|---|---|
| `qwen3.5:9b` | 16,384 | 100% | 6.8 GB | ~3,575 | ~77 |
| `qwen3.5:9b` | 32,768 | 100% | 7.2 GB | ~3,490 | ~77 |
| `gemma4:12b-it-qat` | 16,384 | 100% | 8.2 GB | ~2,490 | ~62 |
| `gemma4:12b-it-qat` | 32,768 | 100% | 8.5 GB | ~2,485 | ~61 |
| `qwen3:14b` | 16,384 | **89%** | 10.4 GB | ~1,500 | ~29 |
| `qwen3:14b` | 32,768 | **74%** | 10.5 GB | ~1,140 | ~15 |

### What the numbers mean

1. **`qwen3:14b` doesn't fit, and my 9 GB estimate was why I expected it to.** The model file is
   9.3 GB. But when Ollama loads a model, it also reserves memory for the whole context window. So it
   asked for 12.2 GB at 16,384 and 14.9 GB at 32,768. The part that didn't fit ran on the processor
   instead: 11% at 16,384 and 26% at 32,768. Writing speed halved at the larger size. My estimate
   counted only the file. Any model considered later has to be measured at the context size the
   pipeline uses, not judged by its file size.
2. **Speed doesn't decide between the two that fit.** At full speed, one move takes about 20 seconds
   with `qwen3.5:9b` and about 30 seconds with `gemma4:12b-it-qat`. That's for reading a 10,000-piece
   prompt and writing a 600-piece answer, then doing it again for the check. Even 3 to 4 times
   slower, both finish well inside 5 minutes.
3. **The card doesn't always run at full speed.** In the first run, Gemma's writing speed jumped from
   about 19 to about 61 word-pieces a second between two identical runs. An earlier single test of
   `qwen3.5:9b` wrote at 22, against 77 at full speed. The second run was at full speed throughout,
   and its numbers match the fastest ones from the first. The likely cause of the slow runs is the
   laptop lowering the card's power, but I haven't confirmed it.
4. **Loading a model is slow only the first time it's read from disk.** That took 26 seconds for
   Gemma, 13 for `qwen3:14b`, and 47 in the earlier single test of `qwen3.5:9b`. After that it took
   about 3 seconds, because the operating system keeps the file in memory. So the first move after a
   reboot pays the long load.
5. **`qwen3.5:9b` leaves the most room on the card**: about 4.7 GB free at 32,768, against about
   3.5 GB for Gemma. Doubling the context added only 0.3 to 0.4 GB for either of them, against
   2.7 GB for `qwen3:14b`. So a prompt bigger than expected is not a memory problem with either one.

### The embedding model

`nomic-embed-text`, a 274 MB download. It's the model the Phase 2 plan names and the most downloaded
embedding model in Ollama's library, and the descriptions of price moves it will turn into numbers
are short. I didn't measure it. By adding up the numbers above, it should fit next to either
finalist, but I haven't checked that by loading both at once. Changing it later means rebuilding the
whole store of past moves, so it's chosen once.

### What I turned down

- **`qwen3:14b`**: only 89% of it fits on the card at 16,384 (point 1).
- **`phi4:14b`**, not downloaded: it accepts at most 16,384 word-pieces of text, too little room
  above the 10,000 estimate.
- **Models of 26 to 31 billion settings** (`qwen3.5:27b`, `gemma4:31b`, `gemma4:26b-a4b`): their
  files are 16 to 20 GB, more than the card holds.

### Why there is no quality test

The plan was to grade both finalists against about 20 past price moves, each with a cause I wrote
and the news of the day saved next to it. The target was 70% of explanations passing the check on
the first try, at 60% confidence or more. I dropped it. Aurum is a personal project, used by me
alone, and building that test set means finding and saving the news for 25 past days by hand. Stooq,
the free source of daily gold prices for choosing those days, has also started asking for an API key
since March 2026. And if Aurum ever goes live, it won't use this model at all (see below), so a
quality score for Gemma would not carry over.

What this costs:

- Nothing measures how good the explanations are. Their quality is judged by reading them.
- Gemma is the slower of the two: about 30 seconds a move against about 20 for `qwen3.5:9b`
  (point 2), and it leaves about 1.2 GB less free on the card (point 5). Both are well inside the
  5-minute target.
- If the explanations turn out poor, the first fix is still better instructions and background,
  because nothing bigger fits the card. Trying `qwen3.5:9b` instead is a settings change, since the
  model name is a setting, not code (Phase 2 item 3).

### If Aurum goes live

Local models through Ollama are for this personal build only. If I decide to run Aurum in production,
the explanations will come from a paid cloud AI service instead, most likely Anthropic's Claude, or
otherwise OpenAI. This reverses the requirements' "no outside paid AI services for production"
(§13 of `plans/aurum_brd.md`), and that document now says so. Going live would then need:

- a client for that service in place of the Ollama one, with the job-to-model map pointing at its
  models. A cloud service has no memory limit, so checking can go back to a separate, lighter model,
  as FR-2.4 asks;
- the quality test above, run against the cloud model before launch, since the 70% target (§16) is a
  launch measure;
- a new embedding model, which means rebuilding the store of past moves, because embeddings from two
  different models can't be compared;
- a budget for paying per explanation, which the requirements currently put at $0.

### Not checked

- `nomic-embed-text` loaded at the same time as Gemma. By the numbers above they should fit: Gemma
  takes about 8.5 GB of the 12 GB card, and the embedding model's file is 274 MB.

  *Since checked (D-30, 2026-11-25):* they fit. `ollama ps` showed Gemma at 8.0 GB with a 16,384
  window and `nomic-embed-text` at 335 MB, both entirely on the graphics card.

---

## Findings that changed the plan

These are kept as history. The numbers in them were true when written. Later entries changed them.

### GoldAPI's free plan can't support a live dashboard

GoldAPI's free plan allows about **100 requests a month**. Staying inside that meant checking the
price about every 8 hours. At the time, that was the default in `appsettings.json`, and it's why
`PriceSourcesOptionsValidator` refuses to start with a schedule that would overspend.

*Since changed:* API Ninjas is now tried first (D-11), and the app checks every 15 minutes (D-15).

Three checks a day is not a "live price". It can't meet Phase 1's goal of "price visible within twice
the check interval" (§8), or the live-price requirements (FR-1.x), in any meaningful way. The request
counter keeps this honest instead of letting it fail quietly, but it doesn't make the free plan
usable. **Phase 1 needed either a paid plan or a different first service, and the cost model (§12)
needed another look.**

I confirmed the free limit on the account page: 100 requests a month.
**Settled by D-8: stay free during development, and buy the paid plan before Phase 1 goes live.**

### When GoldAPI's allowance resets hadn't been checked

`PriceSourceOptions.QuotaPeriod` defaults to `CalendarMonthUtc` (resets on the 1st of the month). Whether
the service really resets then, or every 30 days from signup, decides which month each request is
counted against. Getting it wrong fails quietly, once a year or so. **Check the account page, not the
documentation.**

*Since checked:* the account page says 100 requests per calendar month, reset at midnight UTC on the
1st.

---

## What the groundwork actually proved

Kept because the decisions above depend on these claims, and the difference between "proved" and
"assumed" is the part that gets forgotten first.

The earlier Docker problem ("permission denied" on `/var/run/docker.sock`) is **fixed**. My account is
in the `docker` group and the tests can start containers. `dotnet test` passes against a real
`timescale/timescaledb-ha:pg17` database.

What that test run proved:

- The first database change applies to the real image. The tests apply it before every group runs.
- `price_ticks` is a TimescaleDB table, stored in one chunk per day, with the 30-day deletion rule.
- pgvector is there, which is the whole reason for D-3.
- The request counter survives a restart. `Budget_survives_a_restart` spends three of five requests,
  throws away its database connection, and a second counter with a fresh connection reads 3, not 0.

At the time, **not yet proved**: that `docker compose up` produces a running API. The tests covered
the database image and the tables, not the full set of containers or the API container.

*Since proved:* `docker compose up --build` from an empty database reached a healthy API, with both
health checks answering OK.

---

## D-7 — The request counter

*Updated by D-48:* HTTP 429 marks the month as refused only for services whose plan has a monthly limit.

**DONE.** `PostgresQuotaGovernor` (in `src/Aurum.App.Infrastructure.Pricing/Quota/`) is the request
counter. The code calls it the "quota governor". `QuotaGovernorTests` and `QuotaHandlerTests` pass.

The design is option A from the Phase 0 review: the database itself holds the count. Taking one
request from the allowance is a single database statement (`INSERT … ON CONFLICT DO UPDATE … WHERE …
RETURNING`). It checks the allowance and adds one in the same step, while that row is locked, so a
second caller can never act on an out-of-date count. The first sketch had three separate cases to
tell apart, and they all fold into that one statement:

- No row for this month yet: the statement creates one.
- Allowance used up: the statement's condition fails.
- The service has turned the app away: the statement's condition fails too.

The notes on the class explain why this is hand-written SQL in a project that otherwise uses Entity
Framework (the library the app uses to talk to the database).

### The start date for services that reset every 30 days

**It comes from the settings. If it's missing, `ResolvePeriod` stops with an error.** The start date
is the day I signed up with that service, which only the service knows. There's no safe default.

Turned down: using `PriceSource.CreatedAt`. That's when the service was added to *this app's*
database, which is a different event. Using it would shift every reset date by the gap between
signing up and first deploying, quietly and forever, with nothing ever pointing it out.

Turned down: working it out from the oldest row in `api_quota_windows`. That's circular, and it would
make reset dates depend on when the app first happened to start.

Put in place by D-9: `PriceSourceOptions.PeriodAnchor` holds the date, and
`PriceSourcesOptionsValidator` won't start the app if a 30-day service has none. Before that, the date
was never passed through at all. `GetCurrentPeriod` always passed nothing, so choosing the 30-day
option made every single request fail. Calendar month remained the default until the account page
was checked (see the finding above).

### No refunds when a request fails on the way

**There's no way to give a request back.** If a request is counted and then fails on the network, it
stays counted.

The two ways of getting this wrong aren't equally bad:

- **Never refunding** wastes one request per network hiccup. That's limited, stops by itself, and
  shows up as the count creeping a little above real use.
- **Refunding** risks spending far more than the monthly limit, and you can't see that happening
  until the service starts answering "too many requests" (HTTP 429). On GoldAPI's free plan, that
  means no prices for the rest of the month.

Counting one too many costs one check. Counting too few can cost the month. At the time, the 8-hour
schedule left about 7 spare requests out of 100, which covered the expected waste.

So `IQuotaGovernor` deliberately has no "give it back" method. Adding one later means changing the
interface, which is the right amount of effort for a decision this lopsided.

`QuotaHandlerTests.Transport_failure_still_spends_the_lease` enforces this. Before that test existed,
the only thing enforcing it was a missing `catch` block in `QuotaHandler`, which no reviewer would
notice. Phase 1 later added retries (using the Polly library) around this code. The test is what
makes a refund added there fail loudly, instead of quietly weakening the promise that the limit is
never exceeded.

### Logging when a request is refused

**The counter writes a row to `app_logs`, at the Information level, that says why it refused.
Nothing stops that row from repeating.** (Until D-25 this was a Debug-level console message.)

I thought about having the counter remember "I already logged this month" and discarded it. A new
counter is created for each unit of work, so that memory would start empty every time and never stop
anything. The message people actually need already exists one level up. `PricePollingService` (the
price timer) catches `QuotaExhaustedException`, logs once as an error, and then waits until the
allowance resets. So a used-up allowance produces one line per episode, not one per check.

This entry used to note a flaw: the message said "no budget left" whatever the real reason. That's
fixed. When it refuses, `AcquireAsync` reads the row back and logs "allowance used up" and "the
service turned the app away" differently. They need different responses. The first means wait for the
reset. The second means the app's count and the service's count have drifted apart, which is a
counting bug worth chasing.

Turned down: making the one counting statement also report the reason. That would save a second
database trip and could never be out of date. But it complicates the one statement whose "all in one
step" nature *is* the protection against two requests slipping through at once, just to improve a log
line. The extra read happens once per episode, not once per check, because the timer stops after the
first refusal.

*Since D-11:* the "once per episode" claims above hold only when every service is out of allowance.
The timer then catches `AllSourcesFailedException`, logs one error, and waits for the earliest reset.
If a later service can still answer, the timer keeps going. Each poll that reaches the used-up
service does the extra read and writes one more row: `BudgetExhausted`, or `DeniedAfterRejection` if the
service turned the app away. That's about 96 rows a day at the 15-minute interval. I accept that,
because the read is small and the rows are at the Information level.

The catch: that read happens outside the counting statement. If the service turns the app away, or
the month rolls over, between the two, the message can be out of date. That's fine for a log line.
It would be wrong for anything that makes a decision, and the code says so where the read happens.
`Denial_after_provider_rejection_names_the_provider` and its opposite,
`Denial_on_a_spent_budget_does_not_blame_the_provider`, stop the two messages from being merged back
into one.

### Marking a month as refused when it has no row yet

**`ReportProviderRejectionAsync` creates the row if it's missing, then updates it.** This is often
called an "upsert".

It used to only update, filtered by service and month. When that month had no row, it changed
nothing and still reported success, so the "turned away" mark silently disappeared. That can happen
when a request crosses the month boundary. The request is counted against the old month, the answer
comes back in the new month, and the "turned away" mark is written against a month nobody has
touched yet.

Whether to mark the new month at all is a fair question. The "too many requests" answer was about
last month's allowance, and the new month's may really be fresh. I mark it anyway, for the same
reason as the refund decision. Over-marking costs one check and fixes itself at the next reset.
Under-marking means repeatedly calling a service that's already turning the app away, and on GoldAPI's
free plan that costs the month.

The new row has a count of 0, which is honest: nothing was counted against this month. A row reading
"0 used out of 100, turned away" is the loudest possible sign that the counts have drifted, and it
matches the rule below that the "turned away" mark never lives in the count.
`Rejection_before_any_acquire_creates_a_clamped_window` enforces this.

### Which clock is in charge

**The app's clock (a `TimeProvider` object handed in to the code), and only that.** The database's own
`now()` never appears in the counter's SQL. Every time written to `api_quota_windows` is passed in
from the app's clock: `PeriodStartsAt`, `PeriodEndsAt`, `CreatedAt` and `UpdatedAt`.

The app works out which month a request belongs to in C#. The database clock could only be in charge
if that were worked out in SQL as well. But then tests couldn't use a fake clock to jump to the next
month, and `ResolvePeriod` couldn't be tested on its own. The problem this avoids is mixing the two:
a month worked out by the app's clock, checked against a boundary written by the database's clock.
They'd disagree by however far apart the two clocks are, and only right around a month change.

Below the counter, this wasn't actually true until recently. `AurumDbContext.ApplyAuditFields` filled
in `CreatedAt` and `UpdatedAt` from the computer's own clock (`DateTimeOffset.UtcNow`). So rows saved
through Entity Framework had real-world times, while rows written by the counter's SQL had the app
clock's times: two clocks in one table. You'd never notice in production, where the two agree to
within microseconds. Under a fake clock in tests, they were a month apart. `AurumDbContext` now
requires a `TimeProvider` when it's created, and `ApplyAuditFields` reads it.

Turned down: making that clock optional, falling back to the real clock. It compiles everywhere, and
the moment someone drops a setup line or creates a database context by hand, it quietly goes back to
the computer's clock. That's this exact bug, returning in exactly the way it hid the first time.
Making it required means the compiler points out every place a context is created. There are two:
`Program.cs`, where it comes from the app's setup, and `PostgresFixture.CreateDbContext` in the tests.
It's optional *there* only because a wrong default in tests fails a test instead of shipping.
*Note:* a third place creates one too. `AurumDbContextFactory`, which the database tooling
(`dotnet ef`) uses, passes the real clock (`TimeProvider.System`).

`Audit_timestamps_come_from_the_injected_clock` enforces this.

What's left: if two copies of the app ran with clocks that disagree, they could each create a row on
either side of a month boundary. That hands out a little extra allowance, for as long as the clocks
disagree. That's acceptable while the price timer only ever runs as one copy. If the API ever runs as
more than one copy, look at this again together with the timer's own note on running as one copy.

### Reading how much allowance is left

`ReportProviderRejectionAsync` records when the service turned the app away (`ProviderRejectedAt`) and
deliberately leaves the count (`RequestsUsed`) alone. So **"limit minus used" is not what's left**
once the service has turned the app away. The condition "has not been turned away" in the counting
statement is what makes what's left zero.

Setting the count equal to the limit would have made "limit minus used" correct for anyone reading
it. But it wipes out the gap between what the app counted and what the service counted. That gap is
the only evidence that the app's counting is drifting, and it's exactly what `QuotaHandler` logs when
it gets a "too many requests" answer.

---

## D-8 — Free or paid GoldAPI plan

*Updated by D-47:* I bought GoldAPI's Pro plan, and its limit is now 150,000.

**DECIDED: stay on the free plan during development. Buy the paid plan as a condition of Phase 1 going
live, before anything customers see ships.**

At the time, 100 requests a month with a check every 8 hours was enough for what the groundwork had
to prove: that prices arrive, that the counter survives a restart, and that all the containers come
up. None of that needs frequent checks. It needs a real service on the other end, which the free plan
is.

Waiting is safe because the plan's limit is a number in the settings, not an assumption buried in the
code. `MonthlyRequestLimit` and `QuotaPeriod` come from each service's settings and can be changed per
environment. The settings checker recalculates the shortest safe check interval from whatever limit it
is given. If the free limit had been built into the timer code, this decision would have had to be
made then.

Moving to a paid plan means changing two settings and restarting, but the new limit only applies
from the next period. Each period's row in `api_quota_windows` keeps the limit it started with, so a
later change does not rewrite what that period was allowed (D-7). Raising the limit mid-month therefore
still cuts the service off at the old number until the 1st. Lowering it lets the app keep spending
against the old, higher number. I kept that behaviour rather than making the counter follow the
setting, because that would change the one statement D-7 says to leave alone, and the row would stop
recording what the period started with. To change the current period too, update its row by hand:

```sql
UPDATE api_quota_windows SET "RequestLimit" = 10000, "ProviderRejectedAt" = NULL
WHERE "SourceCode" = 'goldapi.io' AND "PeriodKey" = '2026-10';
```

Clearing `ProviderRejectedAt` matters if GoldAPI already refused a request this period. Until it is
cleared, the app won't call GoldAPI, whatever the limit says.

Update the row first, then run `docker compose up -d --force-recreate api` and
`docker compose restart web`. If every source had run out, the price timer is asleep until the
earliest reset, and only a restart wakes it. Restarting before the update sends it back to sleep.

*Updated by D-9:* "no code depends on the number 100" wasn't true when this was first written. The
counter had a built-in default of 100 that any service without its own case fell back to. It's true
now that the fallback is gone.

*Updated by D-10:* the check interval is no longer set per service. It's one setting for the whole
feed.

The risk I'm accepting, stated plainly so nobody later mistakes it for a bug: **Phase 1's goal of
"price visible within twice the check interval" (§8) can't be met until the plan changes.** At the
time, a dashboard running on the free plan would show a price up to 8 hours old, and that was correct
behaviour. The goal stays unmet by choice. Buying the paid plan is what meets it, not a code change.

Second consequence: development produced about 3 prices a day, which isn't enough to test a chart
layout. The D-2 experiment already planned on 30,000 made-up prices. Anything else that needs lots of
data should generate it rather than wait for the timer.

Turned down: **switching to a different first service right away.** It would buy more frequent checks,
but I'd be choosing a service before knowing how often Phase 1 actually needs to check. Phase 1's
fallback list needs a second service anyway. Choosing it then, with real requirements, is a
better-informed choice than choosing it now to avoid a bill.

*This is what happened in the end:* D-11 added two more free services, and D-10 lets the busiest one
go first.

Turned down: **cutting Phase 1 back to a delayed price.** That reshapes the product around a limit that
exists only during development, and money removes it. If a delayed price turns out to be the right
product, decide it on its own merits, not because of a free plan.

When to look at this again, so it doesn't quietly expire: the first Phase 1 work that puts a price in
front of a customer. At that point, set the real limit and interval from the paid plan's numbers.
Read them off the account page, not the pricing page, and update the cost model (§12).

---

## D-9 — Looking up each service's settings, and checking settings that are nested

> The Phase 1 plan's draft list gave D-9 to the fallback-order decision and D-10 to this one.
> Numbers go to decisions in the order they're actually made, so from here that list is off by one.
> This entry is already referred to from D-7 above.

**DECIDED: the `PriceSources` settings are a list of services, each looked up by its code (such as
`goldapi.io`). A hand-written settings checker checks each entry. Both replace things that failed by
appearing to work.**

Two bugs of the same kind: a promise written in the docs that nothing in the code actually kept.

### The catch-all case

`PostgresQuotaGovernor.GetCurrentPeriod` found a service's allowance with a `switch` on the service's
code. It had one case for `goldapi.io` and a catch-all case that returned nothing, which the caller
then turned into a built-in "100 requests, resetting monthly". A second service would have been
counted against 100 whatever its own settings said, and reset on the 1st however its provider actually
resets.

Neither is a safe guess:

- **Guessing the limit too high** lets a service spend requests it doesn't have. The service's "too
  many requests" answer eventually shuts it off, so the safety net catches it, but only after the
  requests are gone.
- **Guessing the reset schedule wrong** resets the app's count on a different day from the service's.
  The app's records and the account disagree, and neither says so.

The real problem with the catch-all is that its made-up answer looks exactly like real settings to
everything that uses it.

The `switch` existed because the settings had one property per provider, so turning a service code
known only while running into a property name fixed in the code was the only way to read them. Making
the services a list removes that step. Lookup is `RequireByCode`, and if the code
isn't found, it stops with an error.

Turned down: **keeping the `switch` and adding a case per service.** The smallest edit, and it leaves
the catch-all in place. The bug comes back the first time someone adds a service and forgets. What I
want is "a service's allowance always comes from that service's own settings", and a `switch` can only
keep that promise by hand, every time.

Turned down: **using the service code as the list key** (`PriceSources:goldapi.io:ApiKey`). It reads
better and makes the duplicate check unnecessary. But it puts a dot in every environment variable
name, and the `.env` file readers used by Docker Compose treat dots differently from each other. The
friendly key (`PriceSources:GoldApiIo`) keeps every setting already in `.env` and
`docker-compose.yml` working as-is. The cost is that nothing stops two entries from having the same
`SourceCode`, so the checker rejects duplicates itself. Two entries with the same code would share one
row in `api_quota_windows`, and the second would spend the first's allowance. That's the exact
counting failure this whole area exists to prevent, sneaking back in through the settings.

`PostgresQuotaGovernor`'s settings parameter was also optional, which was the same bug a second
time: anything that created the counter without it got the made-up settings. It's required now, and
the tests state the limits they check against instead of relying on a built-in one.

### The check that never ran

The standard .NET settings check (`ValidateDataAnnotations()`) only looks at the rules on the top
settings object's own properties. It doesn't look inside the objects those properties hold. At the
time, `PriceSourcesOptions` had one property, `GoldApiIo`, with no rules on it. So the check looked,
found nothing, and stopped. Every `[Required]` and `[Range]` rule one level down had never run. The
error message on `ApiKey`'s `[Required]` rule had never been shown by anything.

What this allowed was worse than a failure at startup:

1. A missing API key became an empty string.
2. The web client accepted an empty key in its headers.
3. The app started fine.
4. Every check after that took a request from the allowance, sent a request with no valid key, and
   got "not authorised" (HTTP 401).
5. "Not authorised" isn't "too many requests", so nothing shut the service off, and a counted request
   is never refunded (D-7).

The month drained one request per check, on requests that were never going to work.

Chosen: **a hand-written settings checker** (an `IValidateOptions<PriceSourcesOptions>`). It's the
only option that works with a list: it goes through whatever services are set up, instead of needing
one setup line per service. It's also the right home for the rules that compare one setting with
another. One is the check that the allowance can afford the schedule, moved out of
`PricePollingService.GuardPollBudget`. The other is the rule that a 30-day service needs a start date
(`PeriodAnchor`).

Turned down: **setting up each service's settings as their own separate type**, checked on their own.
Two lines, nothing new to install, and it does fix the missing-key hole. But it needs a setup line per
service, looked up by name, and there's nowhere to put a rule that compares settings.

Turned down: **the .NET code generator that checks nested settings automatically**
(`[ValidateObjectMembers]` with `[OptionsValidator]`). Neat, and it really does look inside nested
objects. But it's a new build-time tool and a new pattern in a project that uses neither, to replace
about forty lines.

### What changed as a result

- `GuardPollBudget` is gone from `PricePollingService`. It ran after the app had already reported
  itself healthy, and it only ever looked at the one built-in service. Startup is the honest place to
  refuse a schedule the allowance can't afford.
- `appsettings.json` ships every `ApiKey` blank. The old placeholder text satisfied `[Required]` and
  would bring the hole straight back. The key has to come from the environment. The database tooling
  (`dotnet ef`) isn't affected: it builds the app but doesn't run it, so the startup checks never run.
- A service with `Enabled: false` skips the key and schedule checks, so a half-set-up service can sit
  in the settings file switched off. `SourceCode` is still required, because it's what identifies the
  entry.
- `GoldApiIoOptions` is gone. The service code constant now lives on `GoldApiIoSource`, where it names
  the code that talks to that service, instead of picking a `switch` case.

---

## D-10 — Where the check interval lives, and whose allowance has to pay for it

*Updated by D-47:* GoldAPI is the primary again, checked every minute, and no backup is switched on.

**DECIDED: there's one check interval for the whole feed, `PricePolling:PollInterval`. Only the
primary service, meaning the switched-on service with the lowest `Priority` number, has to afford it
for a whole month. Backups don't, and may run out partway through.**

Two things were wrong at the same time:

- **Each service had its own `PollInterval`, but only one was ever used.** `PricePollingService` runs
  one timer and asks for one price each time it fires, so every service's interval except the
  primary's was read by nothing. MetalpriceAPI's ten-minute setting failed the startup check while
  having no effect on how often anything was checked.
- **The startup check assumed every switched-on service would handle every check.** That ties the
  schedule to the smallest allowance in the settings. With GoldAPI's 100 requests switched on anywhere
  in the list, the fastest allowed schedule was one check every 7 hours 26 minutes, and the other two
  services' 11,000 requests bought nothing. The plan asked for three free services so the combined
  schedule would be usable at no cost. That check made it impossible.

*Updated by D-15:* every figure here counts one request per check, which was true when written and
isn't now. A check can use up to `MaxAttempts` requests, so at the default of 3, the GoldAPI-limited
schedule above is one check every 22 hours 19 minutes, not 7 hours 26 minutes. The decision itself
doesn't change. The extra tries make the case for letting backups run out stronger, not weaker.

Letting backups run out is safe because of what the counter already guarantees. The failure this
area exists to prevent is *uncounted* spending: a count kept in memory that resets with the container,
or a retry that slips past the count. A backup that uses up its allowance during a long outage of the
primary is counted, cut off, and visible. `AcquireAsync` refuses, the fallback list moves on, and the
timer waits until the earliest reset. That's the counter doing its job, not the failure it guards
against.

The app refuses to start if two switched-on services tie for the lowest `Priority`. The fallback list
sorts services by `Priority`, so a tie would be broken by the order they happen to be set up in. The
startup check would then guarantee the allowance of a service nobody chose, while the feed might
actually use the other one. Ties further down are allowed. They only decide which backup gets used
first.

The app also refuses to start with no services switched on, for a similar reason. Before, the timer
logged one warning and stopped, while the API reported itself healthy and served nothing.

The app also refuses to start when a switched-on settings entry has no code written to call it. The
fallback list leaves such an entry out without a word, but the startup check used to count it. So a
placeholder entry for a provider I hadn't built yet, with `Priority: 0` and a large allowance, would
be approved as the primary. Meanwhile the real primary took every check and nothing checked its
allowance. A switched-off entry with no code is still allowed, because switching an entry off is how
a provider waits in the settings until its code exists (D-9). I turned down making the startup check
skip entries with no code instead. That would copy the fallback list's ordering into a second place,
and the app would run with a switched-on setting that does nothing.

Turned down: **making every switched-on service afford the full month.** That's the literal reading
of the Phase 1 plan, and it was the rule in the code. It means the fallback list buys reliability but
never speed. Every added service can only lower the ceiling, never raise it, because the limit is
whichever allowance is smallest.

Turned down: **a minimum gap per service**: keep a `PollInterval` on each service meaning "call this at
most this often", and have the feed skip services that were called too recently. It keeps every
allowance honest and lets checks run often. But the feed would then take turns between services as
each became due. Services disagree on the price of gold by a few dollars, so the price would jump by
that amount every time the service changed. The "how much did the price move" feature would then
report moves of exactly that size that never happened. That swaps an allowance problem for a
bad-data problem, in the most important piece of Phase 1.

Turned down: **treating whichever service has `Priority` 1 as the primary**, instead of the first one
that's switched on. Simpler to read, and wrong as soon as the top service is switched off with
`Enabled: false`. The check would keep approving the switched-off service's large allowance while the
service actually handling every check overspends. `Disabling_the_top_source_promotes_the_next_one`
pins this down.

### What changed as a result

- `PollInterval` is gone from each service's settings. An old `PriceSources__GoldApiIo__PollInterval`
  left in someone's `.env` does nothing and gives no error, so the rename had to reach `.env.example`
  and `docker-compose.yml` at the same time.
- `PriceSourcesOptionsValidator` reads the timer's settings. That only goes one way, on purpose. If
  the timer settings' own check ever read the service list, the two checkers would call each other in
  a loop at startup.
- Nothing in the settings shows what a backup running out would cost. So `PricePollingService` logs,
  once at startup, how many days each backup could cover on its own.
- `PricePollingService` no longer checks "is anything switched on?" by looking at GoldAPI alone. That
  check stopped the timer whenever GoldAPI was switched off, even with two other services switched on.

---

## D-11 — Three free services instead of the paid plan

*Updated by D-47:* GoldAPI Pro is the only service switched on. The other two stay in the settings, off.

**DECIDED: the fallback list is GoldAPI.io, API Ninjas and MetalpriceAPI, all on free plans, about
11,100 requests a month in total. Buying GoldAPI's paid plan is still a condition of going live (D-8),
not of building.**

The fallback list exists for reliability, but the reason it's three *free* services is arithmetic.
GoldAPI's 100 requests a month pays for one check every 7 hours 26 minutes. Phase 1's "how much did the
price move" feature compares prices over 1-minute and 5-minute windows. At that schedule, every short
window would have one reading in it, and D-17's rule of "not enough readings means no answer" would
return nothing for all of them, forever. That feature could only be tested against replayed made-up
data, and the part that flags big moves would never go off during development. API Ninjas' 10,000
requests and MetalpriceAPI's 1,000 are what make checks every few minutes possible at no cost. That
in turn is what lets items 5 and 6 be tested against real prices, not only made-up ones.

*Updated by D-15:* the 7 hours 26 minutes above counts one request per check. At the default of 3
tries it's 22 hours 19 minutes, and "every few minutes" becomes every 15 minutes rather than every 5.
The argument points the same way and gets stronger. The extra tries hurt GoldAPI's small allowance
far more than API Ninjas' large one, because what matters is the ratio of allowance to checks.

What it doesn't buy, and why that's worth writing down instead of assuming:

- **Only one service has real room to spare, and it only does gold.** API Ninjas' `/v1/goldprice`
  returns gold and nothing else. `ApiNinjasSource` refuses any symbol other than `XAUUSD` instead of
  returning gold for whatever was asked. So Phase 6's other-metals work can't lean on the service
  carrying 90% of the allowance. Silver would get 1,100 requests a month across two services, which is
  one check about every 40 minutes. That's fine for a chart, not for 5-minute moves. Phase 6 needs its
  own decision about services. It doesn't inherit this one.
- **The total isn't something you can spend freely.** 11,100 is three separate allowances, each cut
  off on its own. The primary still pays for the schedule alone (D-10). *When this was written*, that
  meant the schedule was set by GoldAPI's 100, unless GoldAPI was moved down the list. *Since then*,
  API Ninjas has been moved to first place. The other 11,000 buy cover during
  outages, not faster updates.
- **Three services means three slightly different prices.** Each service quotes gold a few dollars
  differently, so every switch to a backup looks like the price moved by exactly that amount. D-17's
  "this came from a different service" flag reduces that problem. It doesn't fix it.
- **Only GoldAPI's limit has been checked on an account page.** The API Ninjas and MetalpriceAPI limits
  come from their published documentation. API Ninjas matters most, because the whole schedule depends
  on its 10,000. If the real limit is lower, or resets on another day, its `api_quota_windows` row will
  show requests left and also a refusal (`ProviderRejectedAt`).

Turned down: **buying GoldAPI's paid plan now.** One service, one answer format, one way of counting,
and a schedule that supports the price-move feature immediately. But it removes the only thing forcing
the fallback list to be built properly. With plenty of allowance on one service, the fallback list
would be written against a service that never fails, and its first real test would be in production.
D-8 already made the paid plan a condition of going live. Paying earlier swaps a limit during
development for code that has never really been tried.

Turned down: **two services.** GoldAPI plus API Ninjas covers the schedule and is less work. But with
no third service, the "every service failed" path (`AllSourcesFailedException`, and the timer waiting
until the earliest reset) can only be reached by switching off one of the two. And with only two, "try
the next one" and "try the last one" are the same thing, so the code never has to tell them apart. The
third service is what makes the fallback logic general, not just a single backup.

Turned down: **reading the price off a public web page as the third service.** Free and effectively
unlimited. But there's no allowance to count, no agreement with anyone, and no time for when the price
was taken (`ObservedAt`). The "how old is this price" figure the app owes the user (§14) would be made
up, which is exactly the misleading-data problem this phase is built to avoid.

---

## D-12 — Finding the price services: all of them, sorted, not each by name

**DECIDED: each service is registered as one more `IPriceSource`. The fallback list asks for all of
them and sorts them by `Priority`. Registration goes through one shared helper, `AddPriceSource<T>`.**

*Since D-5:* that helper was originally a private method in `PricingModule`. It's now
`Program.AddPriceSource<T>` in `src/Aurum.Api/Program.cs`, and `PricingModule` no longer exists.

`Priority` already says what order the fallback list goes in, and it comes from the settings, so
whoever runs the app can move a failing service down the list by changing one environment variable.
Asking for every service and sorting on that means there's exactly one place the order is decided,
and it's a setting.

The other option is looking each service up by name, such as
`GetRequiredKeyedService<IPriceSource>("goldapi.io")`. That forces the fallback list to keep its own
list of names in the code. That list is a second record of which services exist, ordered by wherever
each line happens to be written. A service added to the settings and to the setup code, but not to that
list, would be quietly missing from the fallback list. No error at startup, and no sign of it until the
primary goes down. The settings checker's "every registered service has settings" check wouldn't catch
it either: the service *is* registered, it's just never asked for.

The shared helper follows from the same reasoning. `AddPriceSource<T>` attaches `QuotaHandler`, the
request counter, as part of registering each service. A service registered without it compiles, works,
and spends its allowance uncounted. It's the one setup mistake in this area that shows no sign at all
until the service starts refusing requests.

The only part that really differs per service is how the API key is sent: in an `x-access-token`
header, an `X-Api-Key` header, or in the web address. So that's the only thing the helper takes as a
parameter. The helper also leaves a `RegisteredPriceSource` marker for each service. That lets
`PriceSourcesOptionsValidator` check at startup that every service registered in code has settings.
That closed a gap left by item 1, where a missing service threw an error deep inside setup instead of
during the startup checks.

Turned down: **looking each service up by name.** Explained above. The cost is the duplicate list of
names. What it buys is the ability to get one named service directly, which nothing in Phase 1 needs.

Turned down: **one fixed list of services, built once at startup** in the right order. It removes the
sorting and puts the order in one place you can read. But each service wraps a web client whose
connection the .NET web client factory swaps out every few minutes, so services are created fresh
each time on purpose. A fixed list would hold one copy of each for as long as the app runs. That's
the same mistake `QuotaHandler` avoids by creating its counter fresh for each request.

Turned down: **using the order services are set up in, and dropping `Priority` from the settings.**
Simplest to read, but moving a service down the list becomes a code change and a deploy. And the
settings checker could no longer see the order. It needs `Priority` to know which service is primary,
because that's the one whose allowance pays for the schedule (D-10).

## D-13 — The time limit per try lives in the retry setup, not on the web client

**Changed 2026-12-31: the web client's own time limit is back on, set longer than `TotalTimeout`. See
"Changed" at the end of this decision. The rest still holds.**

**DECIDED: the web client's own time limit (`http.Timeout`) is switched off
(`Timeout.InfiniteTimeSpan`). Each try gets its own time limit (`RequestTimeout`), set innermost in
the retry setup, and a second limit (`TotalTimeout`), set outermost, caps the whole run of tries.
`PriceSourcesOptionsValidator` refuses a total that's no longer than one try, and a total that's as
long as the check interval or longer.**

"Retry setup" here means the chain of steps from the Polly library (via
`Microsoft.Extensions.Http.Resilience`) that each request passes through: overall time limit, then
retry, then per-try time limit.

The web client's time limit is a limit on everything together. The clock starts before any of the
request steps run, so it sits outside both the retries and `QuotaHandler`. Once retries are in place,
it no longer means "how long one try may take". It means "how long all tries plus all the waits
between them may take". At 10 seconds, with three tries and waits of 1 and 2 seconds, the third try is
cancelled before it even connects. Which try gets killed depends on how slow the earlier ones were.
The retry setting is there, looks right, and does nothing.

What you see when it goes wrong is worse than the maths:

- When the web client's limit runs out, it throws a plain "task cancelled" error *above* the retry
  steps, so they never see it.
- That failure can't be retried or identified. It reaches the fallback list with no status code and
  nothing saying which service it came from.
- Meanwhile `QuotaHandler` has already counted each try that did go out, and there are no refunds
  (D-7).

So the allowance is spent and the log just says a task was cancelled.

Moving the limit into the retry setup fixes both. Its time limit step throws a specific "timed out"
error (`TimeoutRejectedException`) that the retry step handles and the fallback list can pin on a
service. And because it sits inside the retry loop, each try gets a fresh `RequestTimeout`.

The retry setup is registered *before* `QuotaHandler`, so the retry loop sits above the counter and
every try is counted. Swapping them would retry beneath the counter and spend the allowance
uncounted. That's the same failure that putting the counter at the very edge of the web client (D-7)
exists to prevent.

`TotalTimeout` is its own setting, not worked out from `RequestTimeout` and the number of tries. If it
were worked out, changing the number of tries would quietly change the cap. A separate setting is one
more thing to get wrong, but it's one the settings checker can check at startup. Both new rules catch
problems you'd otherwise never see in production:

- **A total no longer than one try** switches retries off without anyone noticing.
- **A total as long as the check interval** lets one check's tries still be running when the next
  check starts. That spends the allowance twice as fast as the D-10 check was told to expect.

These time limit rules are checked for every service, not only the primary, because a backup's tries
run inside the same check.

Turned down: **the one-line preset retry setup, `AddStandardResilienceHandler()`.** It bundles a
request rate limit, an overall time limit, retries, a circuit breaker and a per-try time limit. Fewer
lines, and its defaults are sensible for a service with a normal allowance. They aren't sensible for
about 100 requests a month. It retries 3 times with random delays, and its circuit breaker trips on a
percentage of failures, so the preset would decide how fast the allowance is spent. With an allowance
this small, every try is a decision, which is what makes spelling the setup out worth the extra lines.

Turned down: **keeping the web client's time limit as an outer safety net** alongside the new limits,
in case the overall limit is ever removed. It brings back exactly the cancellation this decision
exists to move. If that safety net ever went off, it would throw the same unidentifiable "task
cancelled" error above the retry steps. The safety net is `TotalTimeout`, and the settings checker is
what keeps it meaningful.

**Changed 2026-12-31: the outer safety net turned down above is now in place.** `TotalTimeout` doesn't
cover the whole request. The retry setup finishes when a reply's headers arrive, and the web client
reads the body after that. With its own limit off, a service that sent headers and then went silent
would hold up the price check until the connection dropped, with no move to the next service.

So `http.Timeout` is now `TotalTimeout` plus 5 seconds. The reasons for turning it down no longer apply:

- **It can't cut a try short**, because it always runs out after `TotalTimeout`.
- **The failure can be pinned on a service.** `FailoverPriceFeed` treats a "task cancelled" error as
  that service's fault, unless the app is shutting down.

The news, FRED and BLS clients had the same gap, because `AddStandardResilienceHandler` also switches
the web client's limit off. `AddReplyLimits` sets theirs to 35 seconds: the standard 30-second total
plus the same 5.

The same place now caps the size of a reply: 64 KB for prices, 1 MB for news and BLS, 5 MB for FRED.
.NET's own cap is 2 GB, which protects nothing.

The Ollama client (D-30) had the gap too, and there a stalled reply also held the lock that lets one
request through at a time, so every later explanation waited behind it. Its limit is now its own total
plus 5 seconds: 6 minutes 7 seconds with the shipped settings. `ExplanationPipeline.IsTransient` counts
that failure as one that may pass, so it uses up one attempt. Without that, it would look like a bug
and stop the explanation worker until a restart. Ollama has no new size cap, because it is my own
local service.

Turned down: **reading the body inside the retry setup.** A stalled body would then be retried, and
each retry spends allowance. Moving to the next service costs less.

---

## D-14 — The fallback list's circuit breaker is my own, not Polly's

*Updated by D-47:* `BreakDuration` is now 3 minutes, and the check interval 1 minute.

**DECIDED: `SourceCircuit` has two states, closed (use the service) and open (skip the service). There's
one per service, kept in `SourceCircuitStore`, and `FailoverPriceFeed` (the fallback list) drives it.**

How it works:

1. It counts failures in a row.
2. At `FailureThreshold` failures (3 by default), it opens and remembers when.
3. Once `BreakDuration` has passed (45 minutes in `appsettings.json`), it closes again, but it leaves the failure
   count at one below the threshold.
4. Running out of allowance doesn't touch it at all.
5. Its state lives only in memory. It's never saved, and never reloaded at startup.
6. `BreakDuration` must be longer than the check interval, or the app refuses to start. The breaker
   is only looked at when a check runs, so a break that ends by the next check never skips one. The
   code's default is 15 minutes, the same as the shipped check interval, so the shipped value used to
   fail this rule. I set it to 45 minutes, so a failing service sits out two checks.
   `ShippedConfigurationTests.Shipped_circuit_break_outlasts_the_shipped_cadence` catches the two
   drifting apart again.

The Polly library that the retry setup uses (`Microsoft.Extensions.Http.Resilience`) comes with a
circuit breaker. It's one line, and the retry setup is already in place. But it can't see the failure
that matters here:

- Every service reads the price out of the answer *after* the request steps have finished.
- So a service that answers "OK" (`200 OK`) with a broken answer, or a price of zero or less, raises
  `PriceSourceException` only after the request has already returned and been judged a success.
- That's exactly how a free service tends to fall apart.

Polly's breaker would show 0% failures while the fallback list spent a request every check on a
service that hadn't given a usable price in a day. The breaker has to sit above the services, where
that error can be seen, and that's `FailoverPriceFeed`.

The second reason is the clock. Polly measures its rest period against the computer's real clock,
and there's no way to hand it a different one. So an open breaker could only be tested by actually
waiting. That breaks the one rule this project doesn't bend: the `TimeProvider` handed in to the code
is the only source of time for everything the app writes, and the counter's month arithmetic already
uses it. `SourceCircuit` holds one "opened at" time and compares it with a clock reading. That means
every step (open, rest over, try again, open again) can be tested with a fake clock in microseconds.

**Failures in a row, not a failure percentage over a time window.** The feed checks once every few
minutes to once every few hours (D-10). A window short enough to react quickly holds one reading, so
the percentage is always 0% or 100%. A window long enough to hold several readings covers hours of a
service's life, and keeps reporting a service as failing after it has recovered. With so few readings,
the only number that means anything is "the last few checks in a row failed".

**When the rest period ends, the count is left one below the threshold.** That's what makes a
two-state breaker behave like the textbook three-state one.

- **If the count went back to 0**, a permanently broken service would get 3 real calls every time the
  rest period ended, and those calls take 3 checks of their own to happen. At a threshold of 3, a
  15-minute rest and a 5-minute schedule, half of all checks would hit a service already known to be
  dead.
- **Leaving the count at 2** makes the next ordinary check the test. One failure opens it again for a
  full rest period. In the long run that wastes one call per rest period plus one check, or a quarter
  of checks at the same numbers.

It's the same result as the textbook "half-open" state, without the extra field that state needs.

Not having that field is the point, not a side effect. A half-open state lets exactly one caller
through and waits for its result. So it needs a third kind of result for "called, but learned
nothing", and the first "out of allowance" after a rest period is exactly that. Without it, the test
slot is taken by a call that never reports success or failure, and the breaker never closes again.
The two-state version has no test slot to lose, so running out of allowance simply doesn't touch it.

**Running out of allowance is not a failure.** The service is healthy, just out of requests. Opening
the breaker on it would keep the service off the list even after the month rolls over and its
allowance is fresh. It's recorded as `SourceAttemptOutcome.QuotaExhausted`, and it clears on the
counter's schedule, not the breaker's.

**The breaker's state isn't saved, which is the opposite of the request counter in the next folder.**
The counter saves because a spent request is a fact about the service's records that outlasts the
app. A breaker is about what this app has recently seen. A freshly started app hasn't seen anything,
and a service that went down an hour before a deploy is very likely back. Loading an open breaker at
startup would make a new app ignore a healthy service for a rest period it never earned. The notes on
the class say this too, because next to the counter's "always save" rule, not saving looks like a
mistake.

The `price_sources` table's `LastFailureAt` and `LastFailureReason` columns are there for people
looking at the database. The timer writes them once per check, and nothing ever reads them back into
the breaker.

Turned down: **Polly's circuit breaker in the retry setup.** Covered above: it can't see
`PriceSourceException`, and its rest period can't be tested with a fake clock. It would also break per
web client, which is already per service. So the one thing it gets right, `SourceCircuitStore` gets
right for free.

Turned down: **saving the breaker's state to `price_sources` and reloading it.** The breaker would
survive a restart. That sounds useful until a deploy during a service outage leaves the new app
refusing a recovered service, for a rest period it never saw. It would also make the breaker a second
writer of a row the timer already writes, with no way to tell an out-of-date "open" from a current one.

Turned down: **the textbook half-open state with a single test slot.** Clearer to read, and it's the
standard design. But it needs a slot that must be released on every way out of the test, including
the ones that give no result: running out of allowance, cancellation, and the app shutting down during
the call. A slot that isn't released means a breaker that never closes again, and you can't see it
until a service quietly stops being tried.

---

## D-15 — The startup check counts tries, not checks

*Updated by D-47:* the shipped check interval is now 1 minute, up to 133,920 requests a month against a limit of 150,000.

**DECIDED:**

- `PriceFeed:Resilience` has two settings: `MaxAttempts` (default 3) and `RetryBackoffBase` (default
  2 seconds), the starting wait between tries.
- `Program.AddPriceSource` sets Polly's retry count to `MaxAttempts - 1`, and its wait from
  `RetryBackoffBase`.
- `PriceSourcesOptionsValidator.ValidatePollBudget` multiplies checks per month by `MaxAttempts`
  before comparing with `MonthlyRequestLimit`.
- `ValidateTimeouts` refuses a `TotalTimeout` shorter than
  `MinimumTotalTimeout(RequestTimeout, MaxAttempts, RetryBackoffBase)`.
- The shipped check interval moves to 15 minutes, and the shipped `TotalTimeout` to 40 seconds.

D-13 put the retry loop above `QuotaHandler`, so every try is counted, because that's what the service
charges for. The startup check from D-10 kept counting one request per check. Put together, settings
that looked like 8,928 requests a month against `api-ninjas`' 10,000 could actually spend 26,784. That
undercounts by a factor of three, in the direction that costs a month rather than a check. That's
exactly what the startup check exists to make impossible.

**The setting counts tries, because that's what the check multiplies by.** Polly counts retries, and
the two differ by one (three tries is two retries). The conversion happens once, where the retry setup
is registered. If the setting stored retries and the checker added one, the same arithmetic would live
in two files. Getting it wrong would undercount by exactly one try per check: small enough to get past
review, big enough to empty an allowance early.

**The circuit breaker doesn't limit this, even though it looks like it should.** When a service keeps
failing outright, the breaker comes close:

- At D-14's threshold of 3 and a 15-minute rest, a 5-minute schedule is cut to one test call every
  three checks.
- One test call in three, each using three requests, costs the same as every check using one. The two
  cancel out.

What the breaker can't see is a service that fails twice and then works on the third try. The check
*succeeded*, so `RecordSuccess` resets the count and the breaker never opens, while that service spends
three requests every check forever. `SourceCircuit` sees whether each check worked in the end. Retries
happen underneath it, where it can't see them. So the most expensive way for a service to behave is
exactly the one the breaker is designed to put up with: unreliable, but always working eventually. Nothing
catches that while the app runs. The startup check has to.

**`RetryBackoffBase` is a setting instead of Polly's default**, even though nothing needs to tune it.
`MinimumTotalTimeout` rebuilds the schedule of waits between tries from outside Polly, to decide
whether a `TotalTimeout` leaves room for every try. If that schedule were built from a default that
isn't written anywhere in this project, a library upgrade could change it quietly, turning a correct
check into a wrong one with no code change to review. Stating it makes `Program.cs` and the checker
agree on a value both can see.

**Random waits (`UseJitter`) are switched off on purpose, and the test that pins this found a real bug
rather than confirming there wasn't one.** The web retry options (`HttpRetryStrategyOptions`) switch
random waits **on** by default, unlike Polly's basic retry options. `Program.AddPriceSource` never
switched them off. So from the day it was written, `MinimumTotalTimeout` assumed waits of exactly 2 then
4 seconds (doubling each time) while the real retries used random ones.

The difference went the harmful way. With a starting wait of 200 milliseconds, the measured waits were
(282, 141), (79, 503) and (214, 251) milliseconds, against an expected (200, 400). Randomness both
reorders the waits and makes them *longer*, so the real run of tries can outlast any fixed estimate,
and the method underestimates how long a `TotalTimeout` needs to be. An underestimate is exactly what
lets the checker approve a `TotalTimeout` that cuts off the last try after `QuotaHandler` has already
counted it.

Why switch randomness off rather than plan for its worst case: random waits exist to stop many
programs from all retrying at the same instant. This feed is one timer, running as one copy, sending
one request at a time. `PricePollingService` already assumes that, as does `Program.cs` updating the
database at startup. There's no crowd to spread out. Planning for the worst case instead would mean
inflating the wait estimate by a number read out of Polly's internal code. That's the same kind of
hidden dependency `RetryBackoffBase` exists to remove.

This is the one decision here that wasn't reasoned out in advance.
`Backoff_schedule_matches_what_MinimumTotalTimeout_models` was written to tick off a "not tested" note,
and I expected it to pass. It failed on its first run, and the default was found by measuring. That's
worth saying plainly, because the note it replaced described the risk as possible, when it was
already happening.

**This doesn't undo D-13's choice not to work out `TotalTimeout` from the number of tries.** It's still
a separate setting, for the reason given there: a worked-out cap moves quietly whenever the number of
tries moves. What's new is that the checker now *checks* the setting against the number of tries.
Working it out hides the link between the two settings. Checking it shows the link at startup and makes
whoever runs the app deal with it.

**The new time limit rule exists because the earlier arithmetic was done by eye.** Three 10-second tries
need 30 seconds, plus 2 and 4 seconds of waiting: 36 seconds. Every service shipped with 35 seconds,
which is that sum with the waits forgotten, and the default had the same number. It didn't crash:

- The last try started at about 26 seconds and was cut off at 35.
- So it ran on 9 seconds of its 10, still counted against the allowance, and succeeded often enough
  that nothing looked wrong.

`MaxAttempts` said one number and behaved like another. That's the same kind of quiet mismatch the
other two rules in `ValidateTimeouts` guard against, which is why it sits with them rather than with
the allowance check.

`MinimumTotalTimeout` is internal for the same reason `LongestPeriod` is. `ShippedConfigurationTests`
checks the rule against the real `appsettings.json`. That test exists because unit tests made up their
own settings and missed a mistake in the real file. A test that rewrote the formula itself would only
prove it agrees with itself, while the two drifted apart.

### What changed as a result

- `PricePolling:PollInterval` moves from 5 minutes to 15. At three tries, 2,976 checks a month is 8,928
  requests, inside `api-ninjas`' 10,000. Five minutes meant 26,784 and would have emptied the month
  around day twelve.
- `TotalTimeout` moves from 35 seconds to 40, on all three services and as the default.
- The tests' own interval had to change too. The helper `WithPolling` used 12 hours, with a comment
  saying that was under every limit those tests set. At 3 tries, 62 checks a month became 186 requests
  against the default limit of 100, so the setting meant to keep tests clear of this rule was the first
  thing to break it. It's now 24 hours.

Turned down: **`MaxAttempts: 1`, keeping the 5-minute interval.** The numbers work: 8,928 requests
against 10,000, no interval change, no settings churn. But every small network hiccup then becomes a
switch to a backup instead of a retry, and the backup is `goldapi.io`, with 100 requests a month. At
8,928 checks a month, failing the first try just 1% of the time uses up that whole allowance. A retry
spends one request out of ten thousand. A switch to the backup spends one out of a hundred. The cost
doesn't go away, it moves onto the smallest allowance in the settings, which D-10 deliberately leaves
unchecked. So the startup check would say all is well while the fallback list quietly ran out of
backups.

Turned down: **having the checker read the actual Polly retry setup** instead of rebuilding the
schedule, so the two could never drift apart. That's the right design, and the app's startup order
doesn't allow it. The retry setup is built from inside `AddResilienceHandler`, using the app's
services, and the settings check runs while those same settings are still being loaded. Stating
`RetryBackoffBase` is the half of the guarantee that's affordable.

Turned down: **leaving the startup check at one request per check and treating retries as something to
handle while running**, since the counter already counts every request permanently and cuts off a month
that's used up. It does, and that's what stops the overspending from reaching the service. But the
cut-off arrives after the allowance is gone, twenty days before the month rolls over. The startup check
exists to refuse settings that *can't possibly fit*, and settings that spend three times what they
claim are exactly that, whether or not something further down saves the day.

---

## D-16 — The latest price is kept in the app's memory, and its age is worked out when it's read

*Updated by D-47:* prices now arrive every minute, and a price is out of date after 2 minutes.

**DECIDED:**

- `LatestQuoteCache` keeps the newest price for each symbol in memory, for the whole time the app is
  running. Item 8's `/api/v1/price/live` will answer from it without reading the database.
- It only accepts a price that is newer than the one it already holds, judged by `ObservedAt` (the
  time the service says the price was taken). An older or equal price is dropped.
- How old a price is (`Age`) is worked out at the moment someone asks: the app's clock minus
  `ObservedAt`. It's never stored.
- A price counts as out of date (`IsStale`) once its age passes `PricePolling:StaleAfter`. That setting
  defaults to twice `PollInterval`, and the app refuses to start if it's set at or below
  `PollInterval`.
- At startup, `EnsureWarmAsync` reloads the newest saved price per symbol from the database.
  `PricePollingService` waits for it before its first check.
- After each successful check, the order is: save in memory, then save to the database, then send to
  connected apps (item 7, D-19).

All of this was built and tested by 2026-10-03.

**Why the app needs this at all.** Nothing in the running app held "the current price":

- The fallback list (`FailoverPriceFeed`) is created fresh for each unit of work and forgets
  everything afterwards.
- The prices table deletes anything older than 30 days.
- Prices only arrive every 15 minutes (D-15). Reading the table on every request to show one number
  that changes four times an hour is wasted work.

**Age is measured from when the price was taken, not from when the app received it.** That is the
whole age of the price, including any delay at the service. One failure in particular needs this: a
service that keeps answering "OK" but stops updating its price. Each answer arrives on time, so an
age measured from `ReceivedAt` would look fresh forever. Measured from `ObservedAt`, the age keeps
climbing and the price turns stale, which is the truth. The app's own clock (`TimeProvider`) is used,
never the database's `now()`, for the same reason as the request counter (D-7).

**Only newer prices are accepted.** The backups don't all update at the same speed. Without this
rule, a switch to a slower backup would move the displayed price backwards in time between two
checks. Item 5's short-term price history (a ring buffer, which keeps the last few readings and
overwrites the oldest) uses the same rule. If the saved price accepted readings that the history
drops, the latest price and the chart beside it would disagree. The cost, stated plainly: when a
service gets stuck, the held price stays where it is and its age keeps climbing. That's the correct
reading, not a bug.

The check and the swap happen in one step (`ConcurrentDictionary.AddOrUpdate`, with the comparison
inside it). Checking first and writing afterwards leaves a gap where two writers both see the old
price and the slower one overwrites the newer one. I checked that the test for this
(`Concurrent_records_leave_a_consistent_entry`) actually catches that gap. I swapped in the
check-then-write version and the test failed on every run. Its first version only looked at the final
price and passed against the broken code every time, so it was rewritten to check after every round
of writes.

**The stored record leaves out the details of failed tries.** Each try (`SourceAttempt`) carries the
full error for logging. Keeping those would hold on to error details and everything attached to them
for as long as the price stays current, which can be hours. The saved price keeps only the list of
services that were called (`AttemptedSources`).

**A reloaded price is honest about what this run of the app didn't see.**

- Its `AttemptedSources` is empty. That means "this run of the app didn't see which services were
  called", not "no service was called". Item 8 must not show it as a failed fallback list.
- Its `IsFallback` is worked out by comparing the price's service with the first enabled service in
  the current settings. So if the service order changes across a restart, the flag can flip on a price
  that didn't change.

**The reload is a method the poller waits for, not a separate background service.** Background
services start in the order they're registered. Relying on that is a rule nobody re-reads before
adding another one, and getting it wrong shows up as an empty `/api/v1/price/live` that looks like a
normal fresh start. Item 5's history needs the same startup read, so matching it now means the two can
later be merged by deleting one of them.

**A failed reload doesn't stop the app.** If the database read at startup throws, the poller logs the
error and carries on to its first check. Left alone, the error would end the poller, and by default
that stops the whole app. That would take the price feed down because a convenience failed. The first
successful check fills the saved price anyway. Until then the app has no price to show, which is the
same as starting on an empty database.

**The reload rebuilds the price exactly as it was stored.** It doesn't re-run the check that rejects
implausible prices (`PriceQuote.Normalize`). That check already passed when the price was fetched. If
it has since been tightened, re-running it on old data could make the app fail at startup over a price
it already accepted.

**The order is tested by breaking it.** `A_poll_writes_the_cache_before_it_persists` gives the poller a
price whose service isn't in the `price_sources` table, so saving it to the database always fails. The
test then checks that the saved price was still updated. I moved the memory write below the database
save to confirm the test notices. It failed, as it should.

Turned down: **.NET's built-in memory cache (`IMemoryCache`).** It throws entries away after a set
time, which is exactly wrong when checks can be hours apart. A thrown-away entry looks the same as
"the app never had a price", when the honest answer is "here's the price, and it's eight hours old".
Showing the age is the requirement. A cache that enforces freshness by deleting can only delete, so
the age a person needs to see is the one thing it destroys.

Turned down: **item 8 reading the newest price from the database on every request.** It's correct and
simple. But every `/api/v1/price/live` call becomes a read of the prices table. And because that table
deletes anything over 30 days old, the endpoint's answer after a long outage would depend on a cleanup
job.

Turned down: **keeping the latest price on `FailoverPriceFeed`.** It's created fresh for each unit of
work, so each one would start with its own empty copy.

Turned down: **always keeping the latest write instead of only newer prices.** One swap with no
comparison, which is simpler. But a slower backup then moves the displayed price backwards in time.

Turned down: **measuring age from `ReceivedAt`.** It gives a neater threshold, because the age then
lines up with the check interval. But it can't see a service that keeps answering successfully with a
frozen price.

Turned down: **putting `StaleAfter` in its own settings section.** Its default comes from
`PollInterval`. In separate sections the two could drift apart, and nothing would read both.

Turned down: **letting a failed reload stop the app.** It would make a database problem at startup
impossible to miss. But the app already moves its database to the latest version at startup, so the
database was reachable a moment earlier. A failure here is far more likely to be brief than permanent,
and the first check fixes it. The error is logged either way.

## D-17 — A price move is worked out from two real prices, or it is "no answer"

**DECIDED:**

- `DeltaEngine` keeps a short price history in memory, one list per symbol, and works out how much
  the price moved over six windows: 1 minute, 5 minutes, 15 minutes, 1 hour, 4 hours and 1 day
  (FR-1.4). Item 6's classifier, which decides whether a move is big enough to report, reads it.
- A move over a window is worked out from two real prices spaced close enough to that window's
  length. If the app doesn't have two such prices, the answer is **no answer** (null). The app never
  makes up a starting price: no filling with zero, no guessing between two prices, no reusing an
  older price. Anything that shows the result must show "no answer" as unknown, never as 0.00%.
- The starting price is the **last price at or before** "now minus the window". The newest price
  is the end.
- "Now" is the app's clock (`TimeProvider`). The newest price must also be recent: within the
  window's slack of now.
- A price that arrives at or before the newest one held is dropped and counted. The list is never
  re-sorted.

All of this was built and tested on 2026-10-06.

**Why "no answer" instead of zero.** With the shipped 15-minute poll interval, the 1-minute and
5-minute windows usually hold only one price. "Newest minus oldest in the window" then gives
0.00%. That doesn't mean the price stood still. It means the app has no data for that window.
Showing the two the same way is the purest form of the "delayed data misleading users" risk in §14.
So with the shipped settings, the 1-minute and 5-minute windows will almost always say "no answer",
and that is correct.

**The slack.** Each window allows some slack, `Tolerance(W)`, set by `DeltaEngine:ToleranceFraction`
(default 0.5, so half the window). A window has no answer when:

- no held price is at or before the window start (every price is newer);
- the starting price is more than the slack before the window start;
- the newest price is more than the slack older than now;
- there is only one price to work with.

A gap of exactly the slack still counts. The setting is capped at 1. Above that, a "1-hour move"
could start more than two hours back and still be labelled one hour.

**Why the last price before the window start, not the first one after it.** The first one after
quietly shrinks the window. With prices 8 hours apart, a "1-hour move" would really start from a
price inside the hour and still be labelled one hour. That is mislabelling. Declining to answer is
the honest choice. `Starting_price_is_the_last_at_or_before_the_window_start` pins this. I switched
the engine to "first after" to check that the test notices, and 13 tests failed, that one included.

**Why "now" is the app's clock.** The alternative was to measure each window back from the newest
price's own time. That answers more often. But it labels an hour that ended 8 hours ago as "the 1-hour
move". It also lets a backup service whose prices are 15 minutes behind keep producing 5-minute moves.
That is the same "delayed data misleading users" risk the rule exists to prevent. So the newest price
also has to be within the slack of now. `Stale_newest_price_is_null` pins this. I removed the
check to confirm the test fails without it, and it did.

**One list per symbol, not one per window.** The list is a ring buffer, meaning a fixed-size list
that overwrites its oldest entry when full. It is sized for the longest window (1 day) and serves all
six by binary search, which repeatedly halves the range and works because the list is in time order.
One list per window would store each price six times and keep six cut-off points in step. It would
also hand back the oldest price still *inside* the window, which is the wrong starting price.

**Prices that arrive out of order are dropped, never re-sorted.** Time order is what makes the binary
search work. A price at or before the newest held one, including one with the exact same time, is
dropped and added to `DeltaSnapshot.DroppedOutOfOrder`. (It was also logged at debug level until
D-25 removed that line.) That counter matters
because from outside, "the price stopped moving" and "the app is dropping every price" look the same.
Re-sorting would give a list that's in order but isn't what the app actually saw. This matches the
latest-price rule in D-16, so the latest price and the moves beside it can't disagree.

**Different services quote slightly different prices.** This is the most likely cause of false
alarms. Services disagree on the price of gold by a few dollars. Switching to a backup between two
checks looks like the price moved by exactly that gap. At a threshold of 0.25% in 5 minutes, that
invents a big move that Phase 2 would then confidently explain. Each stored price carries a small
number for the service it came from (`SourceOrdinal`). A window whose starting and newest prices came
from different services is flagged `CrossSource`. **This reduces the problem but doesn't fix it.**
The flag only says the move *might* include the gap between two services. It doesn't say how big that
gap is, and prices in between are not checked. The real fix is a correction per service, which needs
data on how far each service sits from the others. I don't have that yet. Item 6 decides what a
flagged window is worth (`CrossSourceMagnitudeMultiplier`).

**Volatility needs at least five prices.** Volatility here is how much the price jumps around: the
sample standard deviation of the percent change between each pair of neighbouring prices in the
window. From three prices that number means nothing. Below `DeltaEngine:MinSamplesForVolatility`
(default 5, never below 3) it is null, so the classifier's volatility rule simply doesn't apply. It
is a `double`, because the `decimal` type has no square root. It is rough when prices are spaced
unevenly: it measures step-to-step changes and doesn't adjust for how long each step took.

**Two problems in the original spec, fixed before building.**

1. **The startup read cut off the 1-day starting price.** The spec read back only prices with
   `ObservedAt >= now - 1 day`. But the 1-day starting price is the last one at or before
   "now minus 1 day", which is older than that cut-off. After every restart, the 1-day window would
   have said "no answer" for a full day. The warm-up now reads back one day plus the 1-day window's
   slack: 36 hours at the default. `Warm_up_reaches_back_far_enough_for_the_one_day_start` pins this.
   I cut the lookback back to one day to check, and that test failed.
2. **The buffer size had the same problem, and the memory figure was wrong.** The spec's 8,640
   prices at one every 10 seconds is exactly 24 hours, so the price being overwritten is the one the
   1-day window needs. The app now refuses to start unless `DeltaEngine:MaxSamplesPerSymbol` holds
   one day plus the slack at the current `PricePolling:PollInterval`. At 15 minutes that is 145
   prices. At 10 seconds it would be 12,961, so the spec's own example would now be refused. Each
   stored price takes 40 bytes once the computer pads it out (16 for the time, 16 for the price, 1
   for the service number). So 8,640 of them is about 340 KB per symbol, not the 200 KB the spec
   said.

**Startup loading runs once, shared.** `EnsureWarmAsync` reloads the recent saved prices for each
symbol, the same way `LatestQuoteCache` does (D-16). The poller waits for it before its first check.
One difference: running it twice is not harmless here. Every reloaded price would be older than the
newest live one, so a second run would add nothing. So the load sits behind a lock and a "done" flag:
the first caller loads, and every later caller waits for the lock, sees the flag and skips. If the
load fails, the flag stays unset and the next caller can try again. A retry can't
fill in history behind live prices that arrived in the meantime, because the list never re-sorts.
Reloaded prices skip the drop counter: a stored price that overlaps a live one is not a fault. If the
load fails, the poller logs it and starts checking anyway, as in D-16. Each of the two startup loads
has its own error handling, so one failing doesn't skip the other.

**The two startup reads stay separate.** D-16 hoped the latest-price reload and this one could later
be merged by deleting one. They can't, cheaply. A stored entry here has no bid, ask or received time,
so the latest price can't be rebuilt from it without making every one of the up to 8,640 entries
bigger.

Turned down: **one buffer per window.** See above: six copies of every price, and the wrong starting
price.

Turned down: **the first price after the window start.** It answers more often, by quietly measuring
a shorter window than the label says.

Turned down: **measuring from the newest price's time instead of the app's clock.** It labels old
moves as current ones.

Turned down: **re-sorting late prices into place.** It keeps the list in order but makes it something
the app never actually observed, and it hides a service that keeps sending old prices.

Turned down: **making the six windows a setting.** They are a requirement that item 6's thresholds
are written against. A setting would let a deployment measure a different "1 hour" from the one those
thresholds were chosen for.

## D-18 — Big price moves are saved as events, and the waiting period between them lives in the database

**DECIDED:**

- After every poll, `SignificanceClassifier` looks at each of the six windows from `DeltaEngine`
  (D-17) and decides whether the move was big enough to report (BR-02). Each one that was is saved as
  a row in a new table, `price_events`.
- How big is "big enough" is a setting, one threshold per window, under `Significance:Windows`.
- After an event, the same symbol and window stay quiet for a waiting period, also set per window
  (`Cooldown`). **The waiting period is checked in the database, inside the insert itself**, not
  held in memory.
- `price_events` is an ordinary Postgres table, not a TimescaleDB one.
- Events are saved only after the poll's price has been saved.

Built on 2026-10-06 and 2026-10-07, in five steps, ending at commit `17d3de1`.

**Why an ordinary table, not a TimescaleDB one.** `price_ticks` is a TimescaleDB table, meaning
Postgres stores it in one chunk per stretch of time behind the scenes. It had to be one from the very
first migration, because converting a table that's already full means moving all its data.
`price_events` has none of that pressure: it gets a few dozen rows a day. The bigger reason is that
`price_ticks` **deletes everything older than 30 days**, and events are the product's history, so
they must last longer than that. A second TimescaleDB table invites someone to add the same 30-day
deletion "for consistency", and that would quietly wipe the history. The migration,
`AddPriceEvents`, says this in a comment at the top so the reason is next to the table.

**Why the waiting period lives in the database: the restart problem.** The original plan kept the
time of each window's last event in memory (`LastEmittedAt`), with a "must be unique" rule on
`(Symbol, WindowCode, WindowEndedAt)` as the safety net after a restart. That pair does not stop a
repeat after a restart:

1. A 1.2% daily move produces a `1d` event at 10:00. The in-memory waiting period holds back the
   same move at 10:15, 10:30, and so on.
2. The app restarts at 10:40, and the in-memory time is gone.
3. The 10:45 poll measures the 1-day window again. Its end is the 10:45 price, so `WindowEndedAt` is
   new and the unique rule doesn't match. A second "gold up 1.2% today" event is saved.

The unique rule only catches a repeat when the end price is exactly the same. In this poller that
happens in one case: a service keeps answering with the same price time, so `DeltaEngine` drops each
new price and the window's end stays put. The planned test, `Restart_does_not_re_emit_the_same_event`,
would have passed anyway, because it saves the *same* end price twice. It proved the safety net
catches a case the poller almost never produces.

So `PriceEventSql.InsertAsync` does both checks in one statement:

```sql
INSERT INTO price_events (...)
SELECT ...
WHERE NOT EXISTS (                                        -- the waiting period, which survives a restart
    SELECT 1 FROM price_events
     WHERE "Symbol" = @symbol AND "WindowCode" = @window
       AND "WindowEndedAt" > @windowEndedAt - @cooldown)
ON CONFLICT ("Symbol", "WindowCode", "WindowEndedAt") DO NOTHING   -- the safety net, kept
```

The `NOT EXISTS` part reads a range of the same unique index, so it costs one index lookup per window
that crossed its threshold: at most six per poll. Nothing about the waiting period is held in memory,
so there is nothing for a restart to lose. `Restart_does_not_re_emit_within_the_cooldown` is the test
for the case above: one event at 10:00, then a later end at 10:45 with a one-day waiting period, and
only one row. That is the test the in-memory design fails.

**The waiting period is measured in price time, not on the wall clock.** It compares
`WindowEndedAt`, the time the service gave for the end price, with the last event's. Replaying a
past stretch of prices therefore gives the same events as it did live. A move exactly one waiting
period after the last event counts as outside it (`Event_after_the_cooldown_is_saved`).

**The insert is raw SQL, so it passes its own timestamps.** Raw SQL skips `ApplyAuditFields`, so
`CreatedAt` and `UpdatedAt` come from the injected clock, the same as the quota governor (D-7). One
small trap: when `Volatility` is null, Postgres can't tell what type the empty value is meant to be
and treats it as text, which a number column refuses. The SQL casts it to a number.

**Saved after the price, not before.** `PricePollingService` saves the tick first, then classifies and
saves the events. A poll whose price fails to save never saves an event. A later event can still start
or end on that unsaved price, because the latest-price cache and the move engine are updated before
either save (D-16). The event row holds its own copy of both prices, so its numbers are still right.
If an event insert fails, the poll's existing "Price poll failed" error handling catches it, and the
next poll measures again.

**One threshold per window, and only one of them comes from the requirements.** A 0.25% move in 5
minutes and a 0.25% move in a day are not the same kind of news, so each window has its own
`MinPercent`. BR-02 fixes only one number: 0.25% over 5 minutes.
`Shipped_significance_thresholds_are_valid_and_match_BR02` pins that. **The other five shipped
thresholds (1m 0.15%, 15m 0.40%, 1h 0.75%, 4h 1.25%, 1d 2.00%) are my guesses at gold's normal
range**, waiting for real numbers. Each window's waiting period is set to its own length.

**Defaults live in `appsettings.json` only, not in code.** The settings reader can add entries to a
list of windows but can't remove them. A window given a default in code could therefore never be
switched off from configuration. Leaving a window out of `Significance:Windows` is how to switch it
off, and that is allowed on purpose.

**The app refuses to start on a bad threshold setting.** It checks for: a `Windows` key that isn't one
of the six window codes (a typo would otherwise switch that window off without a word); a
`MinPercent` or `Cooldown` of zero or less; a `CrossSourceMagnitudeMultiplier` below 1; and an empty
`ThresholdProfile`. The checks are methods on `SignificanceOptions` (`WindowKeysAreKnown`,
`ValuesAreInRange`), so the tests call the same rule the app runs.

**A move measured across two services must be bigger.** D-17 flags a window whose start and end
prices came from different services, because part of that move may be the gap between two services.
Such a window needs `CrossSourceMagnitudeMultiplier` times the usual threshold (2.0 shipped). So a
0.30% move over 5 minutes is an event when both prices came from one service, and not when they came
from two (`Cross_source_delta_requires_higher_magnitude`). This lowers the false alarms; it doesn't
correct the gap. That still needs the per-service correction D-17 describes.

**Each row explains itself.** `ThresholdProfile` saves the name of the threshold set that produced
the event (`default-v1` shipped). `TriggeredRule` saves the actual rule as text, such as
`magnitude >= 0.50% (0.25% x2 cross-source)`. Thresholds are a setting, so what an event means can
change. With the rule written on the row, an old event still says why it fired, even if someone
changes the numbers without renaming the profile. Adding these columns now cost nothing; adding them
later would have meant going back over saved rows.

**To save an event, the app needs each price's service code.** D-17 kept only a small per-process
number for each price's service (`SourceOrdinal`), to keep each stored price at 40 bytes. An event
row needs the real codes, because `SourceCode` and `BaselineSourceCode` are foreign keys to
`price_sources`. `DeltaEngine` now keeps a reverse lookup from that number to the code, filled in at
the one place a number is handed out, and puts both codes on `WindowDelta` as `StartSourceCode` and
`EndSourceCode`. The stored price is unchanged.

**Windows inside each other each produce their own event.** A 1-day move contains the 1-hour move,
which contains the 5-minute one. If all three cross their thresholds, this item saves three events.
Merging them into one belongs in Phase 2, with the explanation feature, because that is what actually
suffers from writing three explanations for one move
(`Each_window_that_crosses_its_threshold_is_its_own_event`). **Done by D-32:** each window still saves
its own event, and the events are grouped into one move, which is explained once.

**Known limit: one poller only.** The `NOT EXISTS` check is not safe between two copies of the app
inserting at the same moment; both could see no recent event and both save. The unique rule still
stops exact repeats. This is the same one-copy assumption `PricePollingService` and the startup
migration already make.

Turned down: **the in-memory waiting period (`LastEmittedAt`).** It forgets everything on restart, and
the unique rule behind it only catches an exact repeat. See the restart problem above.

Turned down: **measuring the waiting period on the wall clock.** It would make replayed prices produce
different events from the live run, and it would tie the result to when the poll happened to run
rather than to the prices.

Turned down: **a TimescaleDB table for `price_events`.** Too few rows to need it, and it invites the
30-day deletion that would destroy the history.

Turned down: **default thresholds in code.** A window with a default in code can't be switched off
from configuration.

Turned down: **merging nested windows into one event now.** That belongs with the Phase 2
explanations, which are what the duplicates actually affect.

Not done in this item: a rule based on volatility (D-17 mentions one; the todo did not ask for it),
and a per-service price correction (needs data I don't have).

## D-19 — Live prices go to connected apps through one SignalR sender, set up directly in `Program.cs`

**DECIDED:**

- After each poll saves its price, the app sends the symbol's held price and its six price moves to
  every connected app that asked for that symbol. SignalR is the library that does this: it keeps a
  connection open from the server to the app, so the server can send without being asked.
- The pricing code talks only to an interface, `IPriceBroadcaster`, with one method:
  `PublishAsync(symbol)`. The real sender, `SignalRPriceBroadcaster`, lives in `Aurum.Api` and is set
  up with one line in `Program.cs`. There is no do-nothing sender and no "replace it later" step.
- Apps connect to `/hubs/price` and call `Subscribe("XAUUSD")` or `Unsubscribe("XAUUSD")`. Each
  symbol has its own group of listeners, named `price:XAUUSD`.
- An app that subscribes gets the held price and moves straight away, not at the next poll.
- The send happens after the price is saved and before events are saved. A failed send is logged
  and the poll carries on.

Built on 2026-10-08.

**Why one direct registration, not a do-nothing default plus a replacement.** The Phase 1 todo planned
for the pricing code to register a do-nothing sender (`NullPriceBroadcaster`), and for a separate
realtime setup method to replace it with the real one later. That was needed only because two setup
methods each registered a sender, and the order of the two calls decided which one won. A test would
then have checked that order. D-5 put every registration in `Program.cs`, so there is now one
registration and no order to get wrong. The do-nothing sender, the replace step and the order test
were all dropped. The cost: tests that build `PricePollingService` by hand must pass a sender. They
already pass every other dependency by hand, and they use `RecordingBroadcaster`, which remembers
each send.

**Why the hub reads the cache and the move engine directly, not through MediatR.** MediatR is the
library that routes a request object to its handler. A hub method is not a web request with a
database transaction. A MediatR query that only read the cache would be a handler that just passes
the call on, which CLAUDE.md forbids. Whether `Aurum.App.Application` may refer to the pricing project
at all is item 8's decision (D-20). If item 8 moves reads behind MediatR, the hub moves with them.

**Why join the group first, then send the held price.** If the hub sent the held price first and
joined second, a new price could be sent to the group in the gap between the two lines. The app would
not be in the group yet, so it would miss that price and keep showing the older one until the next
poll. **No test catches this.** I swapped the two lines on purpose and every test still passed: the
gap is a few microseconds, and no test can make a broadcast land inside it on demand. The order is
protected only by a comment in `PriceHub.Subscribe`.

**Why the symbol is changed to its stored spelling.** SignalR group names are case-sensitive. An app
that subscribed as `xauusd` would join a group called `price:xauusd`, while the poller sends to
`price:XAUUSD`. The app would be connected and would never get a price. `Subscribe` matches the symbol
against `SupportedSymbol.All` ignoring case and uses the stored spelling. An unknown symbol is refused
with a message that lists the supported ones. `Symbol_case_does_not_split_groups` catches a
regression; I removed the change on purpose and it went red.

**The messages are their own records, and "no answer" stays null on the wire.** `PriceUpdate` holds
the symbol, a `QuoteMessage` and a `Windows` dictionary keyed by window code (`1m` to `1d`). They are
separate from the pricing records and the database classes, so changing a table can't silently change
what apps receive. Two rules:

- `Windows` **always has all six keys.** A window with no answer is present with the value `null`
  (D-17). Leaving the key out would make "unknown" look like "this window isn't supported". I made a
  missing window send a zero-filled record on purpose, and
  `A_window_with_no_answer_arrives_as_null_not_zero` went red. That test reads the raw JSON, so it
  checks what the app actually receives.
- `Quote` is `null` when the app holds no price yet. A new subscriber still gets a message, which says
  "connected, no price yet" instead of nothing.

`QuoteMessage` leaves out the list of services tried. Item 8's sources endpoint will serve that.
`WindowMessage` carries the start and end times instead of the internal `Sample` type.

`PriceUpdate.From(symbol, quote, moves)` is the only place that turns pricing records into app
messages. The hub and the sender both use it. It takes the symbol as well, because when there is no
price and no moves there is nothing else to read it from.

**Why the send goes after the price save and before the events.** The order after each poll is now:
save in memory, save the price to the database, send to apps, save events.

- After the price save, so an app is never told a price the database failed to keep.
  `A_poll_publishes_after_the_tick_is_saved` checks that the price row exists at the moment the
  sender is called. `A_failed_save_does_not_publish` checks that a failed save sends nothing. I moved
  the send above the save on purpose and both went red.
- Before the events, because a failed event insert throws into the poll's error handling. If the send
  came after it, one bad event would also keep the price from reaching apps.
- In its own error handling, because a failed send must not skip the events.
  `A_failed_publish_still_saves_events` uses a sender that always throws. I made the error handling
  rethrow on purpose and that test went red.

**How the hub is tested.** `PriceHubTests` starts a small web server in memory with ASP.NET Core's
`TestServer`, maps the real hub, and connects a real SignalR client to it. It uses the real cache and
move engine on a fake clock. It needs no database and no Docker, and runs in under a second. Two test
packages were added for this, `Microsoft.AspNetCore.TestHost` and
`Microsoft.AspNetCore.SignalR.Client`. A hand-written fake of SignalR's client list would check none of
the things that actually break: JSON names, nulls inside a dictionary, and group names. The client
uses long polling, meaning it asks the server again and again for new messages, because `TestServer`
has no real network socket for WebSockets. So a test that waits to be sure a message did *not* arrive
sleeps for 250 milliseconds.

**Known limits.**

- **Anyone can connect.** Logins are out of scope for Phase 1, so `/hubs/price` is open. Item 8's
  endpoints will be too. **Changed by D-31:** the hub now needs a sign-in. A browser sends its token
  in the address, as `?access_token=`.
- **No CORS policy.** CORS is the browser rule that blocks a web page from calling a server at another
  address unless the server allows it. The dashboard is a later batch of work and will need one then.
- **Events are not sent over SignalR.** The todo asks for the price and moves only. Apps will read
  saved events from item 8's `/api/v1/events`. *Since D-36,* the hub sends a second message,
  `ExplanationReady`, through its own sender, `IExplanationBroadcaster`. It goes to the same symbol
  groups and carries only the explanation's id and status. Events themselves are still not sent.
- **Messages can arrive out of order.** Rarely, the price sent on subscribe and a broadcast from a poll
  can reach the app in either order. The app should keep whichever has the newer `ObservedAt`. This
  is for the dashboard work.
- **One server only.** The groups live in one process's memory. That fits the existing rule of one
  copy of the API. Running more copies would need a SignalR backplane, which is a shared service that
  passes each message to every copy.

Turned down: **the do-nothing default sender plus a replacement.** Two registrations for one service,
and a test whose only job is to check their order. The order problem came from the setup methods D-5
removed.

Turned down: **a MediatR query for the hub's read.** It would be a handler that only passes the call
to the cache, and it would decide item 8's question about which project may refer to which, early.

Turned down: **passing the price to `PublishAsync`.** The sender reads the cache and the move engine
itself, the same way the hub does on subscribe. Passing the price in would give two places that build
the message, and they could drift apart.

Turned down: **a hand-written fake of SignalR for the hub tests.** It would check that the hub called
a method, not what the app receives.

## D-20 — The read endpoints are ordinary controllers, and the Application layer reads the pricing code directly

**DECIDED:**

- Item 8 adds four read-only web endpoints: `/api/v1/price/live`, `/api/v1/price/history`,
  `/api/v1/price/sources` and `/api/v1/events`. None of them calls a price service. They only read
  what the poller already gathered.
- They are controllers that hand each request to MediatR, like every other controller CLAUDE.md
  describes. `Program.cs` already calls `app.MapControllers()`, so there is no second setup method.
- `Aurum.App.Application` refers to `Aurum.App.Infrastructure.Pricing`, so the query handlers can read
  the price cache, the circuit breakers, the request counter and the source settings.
- `PriceHub` keeps reading the cache and the move engine directly, not through MediatR.
- The endpoints are open in Phase 1. They have no `[Authorize]`. **Changed by D-31:** they now
  carry `[Authorize]`, and a caller without a sign-in gets 401.
- Routes start with `/api/v1`, not the `/v1` the Phase 1 todo used.
- The `price_sources.IsEnabled` column is deleted. The sources endpoint reads "switched on" from
  settings.
- *Added 2026-10-22:* the `price_sources.Priority` column is deleted for the same reason. Nothing
  read it, and it had already drifted. It listed GoldAPI first while the settings put API Ninjas
  first. I turned down correcting the three values instead: they would drift again the next time
  the order changed, and nothing would notice.

Started on 2026-10-12. Built on 2026-10-15.

**Why controllers, not a `MapPricingModule` method.** The Phase 1 todo planned these as minimal-API
endpoints, meaning routes declared as lambdas in a setup method rather than as controller classes.
They would have been set up by a second pricing setup method, `MapPricingModule`. D-5 removed setup
methods and put every registration in `Program.cs`. Controllers need no new setup at all, and they
follow the controller rules CLAUDE.md already has: thin, hand off to MediatR, log, and always answer
with `ApiResponse<T>`.

**Why Application refers to the pricing project, instead of declaring its own interfaces.** Three of
the four handlers need pricing code: `ILatestQuoteCache`, `SourceCircuitStore`, `IQuotaGovernor` and
`PriceSourcesOptions`. The other way was for Application to declare its own copy of each interface
and for the pricing project to implement them. That is three new interfaces, each with one
implementation, kept in step by hand. It would also make the pricing project refer to Application,
the reverse of how the projects point today. The reference is one line in a project file. The rule
that matters, "a controller never reaches past MediatR", still holds, because controllers only see
`IMediator`.

The cost: `SourceCircuitStore` had to become public so a handler can call `SnapshotAll()`. Two parts
stay internal:

- `For()`, which hands out a circuit that can record a failure. Nothing outside the feed should be
  able to open a breaker.
- The constructor. It takes `RegisteredPriceSource`, which is internal so nothing outside the pricing
  project registers a source. The .NET container only calls public constructors, so `Program.cs`
  builds the store with a small factory instead of `AddSingleton<SourceCircuitStore>()`.

**Why the hub still reads directly.** D-19's reason holds. A hub method is not a web request, and a
MediatR query that only read the cache would just pass the call on, which CLAUDE.md forbids. `/live`
is different: its handler checks the symbol, maps the price to a reply, and decides when there is no
price to give.

**Why the endpoints are open.** No login method is registered in Phase 1. `[Authorize]` would turn
every call away. D-19 already left the hub open for the same reason. The attribute goes on when
logins arrive. It went on with D-31.

**Why `/api/v1`.** CLAUDE.md's controller rule fixes the `api/v1/{feature}` prefix. The todo was
written before that rule.

**Why history and events page with a cursor, not a page number.** A cursor is a bookmark: the time
and `Id` of the last row the caller saw. The next page starts strictly after it. A page number
re-counts from the top on every request, which causes two problems:

- Events are listed newest first. Each new event pushes every older row down by one, so a caller
  paging by number sees a row twice.
- For both lists, page 50 makes the database count past every row on pages 1 to 49 first. With a
  cursor, history starts at the bookmark through the `(Symbol, ObservedAt)` index. Events have no
  such index yet (see "Known limits").

The `Id` half of the bookmark matters. Two services can report the same time, and one poll saves an
event for every window that fired, all with the same time. With the time alone, a page that ends on
the first of two such rows would skip the second. The comparison is written out in full, "later
time, or same time and higher `Id`", because EF Core can't turn a C# pair comparison into SQL. Each
handler reads one row more than the page size to learn whether another page exists, without a
separate count. The cursor is sent as
an opaque string, so callers can't build one by hand and depend on its format. It is base64url, the
version of base64 that is safe in a web address. Plain base64 can contain `+`, which arrives at the
server as a space. A bad cursor is answered with 400 ("bad request").

**Why the 30-day limit is a constant in code.** History refuses a `from` older than the 30 days
`price_ticks` keeps. It answers 400 instead of an empty or partial page that looks like "no prices
then". The limit is `PriceTick.Retention`. The migration's `INTERVAL '30 days'` is raw SQL and can't
refer to it, so `SchemaTests.PriceTicks_retention_policy_matches_PriceTick_Retention` reads the
database's retention job and checks the two agree.

**Why the `IsEnabled` column is deleted.** It had no reader and no writer. Settings decide whether a
source is used (item 3), and the sources endpoint reads `Enabled` from settings. Keeping the column
as a copy of settings would mean writing it at startup, and the database and the settings could then
disagree in the gap. Nothing would ever read it.

**History covers `from` up to but not including `to`.** So two ranges that meet, such as Monday and
Tuesday, never both return the tick at midnight. When `to` is left out it means now, by the app's
clock, not the computer's.

**The sources endpoint only asks about the budget of switched-on sources.** A switched-off source may
sit in settings half-filled-in, on purpose (D-9). If it has a rolling 30-day budget and no start
date, asking for its budget throws. So a switched-off source shows its settings, its stored row and
its breaker, and `quota: null`. A source in settings with no code registered to call it shows
`circuit: null`. "Remaining" is 0 whenever the provider has turned the app away, even if the counter
says 40 of 100 are used (D-7).

**A caller hanging up is not an error.** When the request's own cancel signal fires, the controller
lets the cancellation through instead of logging a 500.

**How it's tested.** Each endpoint has a controller, handler and validator test file, as CLAUDE.md
requires. The controller tests use Moq, a library that builds stand-in objects. I added it because
CLAUDE.md's testing rules call for `Mock<IMediator>`, and a hand-written stand-in for `IMediator`
would need about ten methods. The history, events and sources handlers run against a real database.
I broke each important rule on purpose and checked a named test went red:

- the cursor using "at or after" instead of "after", or the time alone, in history and in events;
- the size filter on events without taking the absolute value, so falls were missed;
- the "rejected means 0 remaining" rule removed;
- `PriceTick.Retention` set to 31 days;
- the 503 on `/live` removed.

**Known limits.**

- **`price_events` has no index on `DetectedAt`.** Listing events sorts every row for the symbol.
  That's cheap while the table is small. If it grows, add an index on symbol, time and `Id`, newest
  first.
- **A cursor from one range, used with another, is not refused.** It is a bookmark, so the next page
  starts from that point inside the new range.
- **A badly written date is turned away before the validator runs.** `from=yesterday` gets ASP.NET
  Core's own 400 error body, not the app's `ApiResponse`. A `+00:00` time zone must be encoded in the
  address, or the `+` arrives as a space; `Z` avoids the problem.
- **No CORS policy and no response caching.** The dashboard work adds them if it needs them.

Turned down:

- **Minimal-API endpoints in a `MapPricingModule` method.** The setup method D-5 removed.
- **Interfaces redeclared in Application.** Three extra types and a reversed project reference, for
  no behaviour gained.
- **Moving the hub behind MediatR.** A query handler that only passes the call on.
- **Keeping `IsEnabled` as a copy of settings.** A column written at startup that nothing reads.

## D-21 — The replay test is written as stretches, and the test API removes the poller and the price services

**DECIDED:**

- `DeltaEngineReplay.csv` lists stretches of prices, not single prices. Each row says: from this
  minute to that minute, go in a straight line from this price to that one, on this service. A `#`
  note above each row says what the stretch is for. Minutes no row covers are a gap.
- `TickReplay` turns the rows into one price per minute and adds up to $0.20 of noise. The noise comes
  from mulberry32, a seeded number generator, ported to C# from `app/src/fixture/rng.ts` (since deleted). A
  fixed seed gives the same prices every run.
- The replay test sets its own price-move thresholds instead of reading the shipped
  `appsettings.json`.
- `AurumApiFactory` boots the real `Program.cs` against the test database. It removes
  `PricePollingService`, and it replaces each of the three price services with a stand-in that fails
  without making a web request.
- The test project now uses `Microsoft.AspNetCore.Mvc.Testing`, the package that provides
  `WebApplicationFactory`.

Built on 2026-10-15.

**Why stretches, not a file of prices.** The plan asked for a CSV file of prices, written by hand,
with a note on each stretch, and with the numbers coming from a fixed seed. A file of single prices
can't meet all of those at once. Seven hours at one price a minute is about 400 rows, too many to write
or review by hand. And if a script wrote those numbers, the script, not the file, would be the real
test data. A stretch row is short enough to write by hand and check against its note. The seed then
supplies the small wobble on top, so the prices aren't perfectly straight lines.

**Why the test has its own thresholds.** Five of the six shipped thresholds are guesses that will be
tuned (D-18). If the test read the shipped file, tuning one would break a test that has nothing to do
with tuning. The test also sets the 15-minute threshold to 0.50% instead of the shipped 0.40%. The
plan asked for a 0.4% jump, and with a 0.40% threshold that jump would sit exactly on the line, so
the noise would decide whether it fires. Every threshold in the test is at least $0.80 away from the
nearest move, and the noise moves two prices by at most $0.40 between them.

**Why the event list has repeats.** The classifier has no waiting period. One jump fires the
5-minute window on four polls in a row, and the test expects all four. The waiting period is applied
when an event is saved, in the database (D-18), and `PriceEventSqlTests` covers it. Copying that rule
into the replay would test a second copy of it, not the real one.

**Why the test API removes the poller and the services.** A poller running inside a test fires when
its timer says, not when the test says, so results would change from run to run. And it would spend
real requests from a 100-request month. With the poller gone, nothing fills the price cache. A test
that needs a held price records one into `ILatestQuoteCache` itself. The three price services are
swapped for `ScriptedPriceSource` stand-ins, so even something that asks for a price can't reach the
network.

**Why a new package.** `Microsoft.AspNetCore.TestHost`, already in the test project, runs a web
server in memory, but it can't start the app from `Program.cs`. `WebApplicationFactory` does that, and
it's the standard way to do it. Its version is kept the same as `TestHost`'s.

**Checked by breaking the code on purpose.** Each of these turned a named test red:

- the cross-source multiplier removed → `Replay_produces_exactly_the_expected_events` and
  `A_switch_between_services_moves_enough_to_fire_but_does_not`
- the check on how far the starting price may sit from the window start removed →
  `Replay_produces_exactly_the_expected_events` and `After_a_gap_every_short_window_gives_no_answer`

Turned down:

- **Recording a real day of prices.** No labels say what should happen, so the test would only lock
  in whatever the code did on the day it was recorded (Phase 1 plan).
- **A CSV of single prices, written by a script.** The script would be the real test data, and the
  file would be too long to review.
- **The shipped thresholds.** The test would break whenever a placeholder is tuned.
- **Copying the database's waiting period into the replay.** It would test a copy of the rule, not
  the rule.
- **Keeping the poller and pointing it at stand-in services.** Results would still depend on when its
  timer fires.

## D-22 — FRED figures are stored as first published, and FRED stays out of the quota chain

*Updated by D-47:* the price is now checked every minute, so a release-morning move is noticed sooner than described here.

**DECIDED:**

- For figures that come out on a release date (CPI, the consumer price index, and PCE, the
  personal consumption price index), the app asks FRED for the value as it was first published.
  FRED calls this `output_type=4`. Each row's `realtime_start` is then the day it was published,
  and `FredClient` hands it back as `ReleasedOn`.
- Daily market figures (the Fed's effective rate `DFF`, the 10-year and 2-year Treasury yields, the
  broad dollar index and the VIX volatility index) use FRED's normal answer, which is today's value.
  They have no release date, so `ReleasedOn` is empty.
- `DFF` counts as a market figure. Gold moves on the Fed's rate decisions, and those were meant to
  come from the release calendar, not from this daily number. FRED's release 101 is updated daily,
  so its dates aren't meeting days. *Added 2026-11-20:* the decisions are now a hand-kept list in the
  calendar (D-28).
- `FredClient` uses the standard retry setup from `Microsoft.Extensions.Http.Resilience`. It does
  not go through `QuotaHandler` or the quota governor.
- `Macro:Fred:ApiKey` is required. A blank key stops the app at startup, the same rule as D-9.
- The BLS (Bureau of Labor Statistics) figures come from FRED too, as first published values: core
  CPI without food and energy (`CPILFESL`), jobs outside farming (`PAYEMS`) and the unemployment
  rate (`UNRATE`). There is no Treasury FiscalData client. On release morning only, the newest
  month comes from BLS instead (D-23).

Decided by me on 2026-10-29, built on 2026-11-07. The BLS and Treasury part was decided and built on
2026-11-07.

**Why first published values.** A revised CPI figure is not the number the market reacted to. CPI
is revised once a year when its seasonal adjustment is redone, and PCE is revised most months. An
explanation of a price move on a release day has to use the number people saw that morning. Storing
today's revised value would quietly rewrite why the price moved.

**Why the request asks for every publish date.** By default FRED only looks at what it published
today. With `output_type=4` that is not an empty answer, it is an error: on 2026-11-07 FRED
answered 400, "No vintage dates exist for the specified real-time period". So the app always sends
FRED's full range of dates, `realtime_start=1776-07-04` and `realtime_end=9999-12-31`. A test call
the same day returned the same 21 CPI rows as starting the range at the first month asked for.
`GetObservations_ReleaseSeries_SearchesEveryVintage` keeps the range in the request.

**Why FRED is not behind the quota governor.** The governor exists to protect a monthly allowance
that outlives the process. FRED has no monthly allowance. Its only limit is 120 requests a minute
per key, and going over it gets a 429 error and can get the key blocked for a while. Ten series
fetched a few times a day is far below that. The standard retry setup already waits and retries on
429, and does not retry a 400 (a bad key or an unknown series), so a mistake fails once instead of
repeating.

**A missing value is kept, not dropped.** FRED sends `"."` for a period with no figure, and the app
keeps the row with an empty value. The saved test file has a real case: CPI for October 2025 was
never published, because of the government shutdown.

**Why BLS figures come from FRED and not from BLS.** BLS's own API only gives today's revised
value. The jobs report is revised in each of the next two months and again every year, so BLS
cannot give the number the market saw on release morning. FRED's archive can, through the same
request the app already sends for CPI. On 2026-11-07 January 2025 jobs read 159069 on its release
day (2025-02-07), had no row the day before, and read 159067 a month later. FRED also keeps the
shutdown's gaps: October 2025 jobs came out with November on 2025-12-16, and October's unemployment
rate is `"."`. Reading from FRED also means no second API key and no BLS daily request limit, which
the quota governor could not count anyway: it only knows monthly periods.

**Why no Treasury FiscalData client.** The app already has the daily 10-year and 2-year yields
(`DGS10`, `DGS2`), which FRED copies from the Federal Reserve's daily rates report. FiscalData's
interest-rate data is the monthly average rate on debt the government already owes. That is not a
market yield, and gold does not move on it.

**What reading BLS figures through FRED costs.** BLS publishes at 8:30 New York time. FRED posts
the figure some time later: 43 minutes later for October 2026 CPI (measured below). If a move on a CPI or jobs
morning is explained before FRED has the figure, the explanation is missing its main cause. The
release calendar still knows the release happened at 8:30, even without the number. The delay gets
measured on the next release day, before the explanation pipeline (Phase 2 item 6) is built. A BLS
client is added only if the delay turns out to matter. It did: see D-23.

The figure has to reach FRED by about 08:50 New York time to be used. The price arrives 15 minutes
late and the app checks it every 15 minutes, so an 8:30 move is noticed around 8:45 to 9:00. Its
background is gathered within 5 minutes after that.

**Measured on 2026-11-10, October CPI.** `ops/bench/fred_delay.py` checked FRED once a minute from
08:25 to 09:37 New York time, with no missed checks and no errors. The log is
`ops/bench/fred_delay-cpi-20261110.jsonl`. CPI (`CPIAUCSL`) first appeared at the 09:13 check, and
FRED's `last_updated` for it reads 09:12:46: 43 minutes after 08:30. Core CPI (`CPILFESL`) first
appeared at the 09:14 check, with `last_updated` 09:13:38: 44 minutes after. Both are later than
08:50.

`last_updated` is the time FRED last changed a series, given in St. Louis time; I converted it to New
York time. On this release it fell inside the minute before the figure first appeared. So for a
series FRED has not touched since, `last_updated` gives the posting time without a polled run. Two
earlier readings taken that way:

- September CPI and core CPI, released 2026-10-14 at 08:30: last changed 09:08, about 38 minutes
  later.
- October payrolls and unemployment, released 2026-11-06 at 08:30: last changed 10:43, about 2
  hours 13 minutes later.

Those two are still upper bounds, because FRED may have changed the series again after posting the
figure. The jobs figures are posted by a different team at FRED than CPI, so the CPI match does not
prove the jobs reading.

**Measured on 2026-12-04, November jobs.** `ops/bench/fred_delay.py` polled from 08:25 to 09:04
New York time; the log is `ops/bench/fred_delay-jobs-20261204.jsonl`. Payrolls (`PAYEMS`) and
unemployment (`UNRATE`) both first appeared at the 08:51 check, with `last_updated` 08:50:38 and
08:50:37: 21 minutes after 08:30, with the same values as BLS (159,209 and 4.0). So the 2 hours 13
minutes above was a later change, not the posting time. Still past 08:50, so BLS stays needed. FRED
answered 500 or 502 on five scattered checks; the next minute's check worked each time.

**Not handled yet:** paging. If FRED reports more rows than it sent, the client throws instead of
asking for the next page. Twenty years of a monthly series is far below FRED's 100,000-row page, so
this can't happen with today's series. *Done since this was written:* `MacroPollingService` fetches
and saves every series every six hours (2026-11-15), and an hour after each release (D-26).

Turned down:

- **Today's revised values for every series.** They are not the numbers the market saw.
- **Asking for every past version of each figure (`output_type=2`).** It would cover revisions too,
  but it multiplies the rows for something nothing in the app reads yet.
- **Starting the date range at the first month asked for.** It works today, but it only works
  because a figure is always published after the month it covers. The full range doesn't depend on
  that.
- **Counting FRED requests in the quota governor.** It would add a database write to every request
  to protect a monthly allowance FRED doesn't have.
- **A BLS client.** It gets figures at 8:30 sharp, but only revised ones, and it needs its own key
  and a daily limit the governor has no period for. **Reversed by D-23 on 2026-11-10:** FRED posts
  too late, and on release day BLS's newest month is the first published value.
- **A Treasury FiscalData client.** It would fetch yields the app already has, or an average rate
  on old debt that gold does not react to.

## D-23 — BLS supplies the release-morning figure, and FRED's first published value replaces it

**DECIDED:**

- On a release morning, the app reads the month just released from BLS (the Bureau of Labor
  Statistics) for four figures: CPI, core CPI, jobs outside farming and the unemployment rate. Every
  older month, and the value kept for good, still comes from FRED as first published (D-22).
- **One row per figure per month, and FRED overwrites it.** BLS writes the month's row under the
  existing FRED series, such as `CPIAUCSL`. When FRED posts its first published value, that value
  replaces the BLS one, and a mismatch is logged as a warning. Readers never need to know BLS exists.
  Both halves of the save step follow this rule: FRED's through `FredImporter`, and BLS's through
  `MacroPollingService`, which hands BLS's month to the same `FredImporter` (built 2026-11-17,
  D-26).
- `BlsClient` sends one `POST` per check, with every series in one request and the key in the
  request body.
- `BlsClient` is not behind `QuotaHandler` or the quota governor. It uses the standard retry setup.
- `Macro:Bls:ApiKey` is required. A blank key stops the app at startup, the same rule as D-9.

Decided by me on 2026-11-10, built on 2026-11-11.

**Why BLS now, when D-22 turned it down.** D-22 turned BLS down because its API only gives today's
revised value. That is still true, but it does not matter on release morning. On release day, the
newest month's value *is* the first published value; revisions only come at later releases. FRED, on
the other hand, posted October 2026 CPI 43 minutes after the 08:30 release and core CPI 44 minutes
after (measured in D-22). The explanation for a release-morning move is gathered by about 08:50 to
09:05, so without BLS it would be missing its main cause. The jobs figures look about two hours late
on FRED, judging by `last_updated`.

**Why the same row, and FRED wins.** Readers then ask one series for one month and get the right
number, whichever provider filled it. FRED's value is the one D-22 trusts for good, so it has the
last word. The two should match; a mismatch is logged rather than silently kept, because it would
mean the release-morning explanation used a different number than the stored one. On 2026-11-11 BLS
read 337.476 for October CPI and 339.9 for core CPI, the same as FRED's first published values.

**Why one `POST` with the key in the body.** BLS's daily limit of 500 counts requests, and one
request covers up to 50 series. BLS's docs only show the key in a `POST` body, so
`QueryKeyAuthHandler`, which adds it to the web address, can't be reused.

**BLS copies the key into its refusal.** A bad key gets HTTP 200 with
`"status":"REQUEST_NOT_PROCESSED"` and the message "The key:… provided by the User is invalid",
with the key written out in full. So `BlsClient` replaces the key with `[key]` in the answer before
reading it. Without that, the refusal message, which the client puts in its exception, would copy
the key into the logs. `GetObservations_ErrorStatus_ThrowsWithoutTheKey` uses that real message.

**Why not behind the quota governor.** BLS allows 500 requests a day and 50 every 10 seconds. The
governor only knows monthly periods, and use is a handful of requests on a release morning. The
standard retry setup retries a 429 ("too many requests") up to 3 times, costing at most 3 more of the
day's 500. That's acceptable.

**Measured on 2026-12-04: BLS has the figure at 08:30 sharp.** In the jobs run of
`ops/bench/fred_delay.py`, both BLS series were present at the 08:30:00 check, 21 minutes before
FRED. Around the release minute BLS answered 503 at 08:28, 08:29 and 08:31. The app's own fetch at
08:31:02 still saved both figures on its first attempt (D-26); its log doesn't show whether the
client retried inside that attempt.

**How FRED's save works (built 2026-11-14).** `FredImporter` loads the stored rows for the dates
it was given, compares them in C#, and saves through EF Core. A new date is added. An unchanged row
is skipped. A changed row is overwritten, and on a release series the change is logged as a warning
with the old and new values. Daily market figures such as yields are overwritten without a warning,
because FRED corrects them routinely. A release figure's `ReleasedAt` is 08:30 New York time on the
day FRED says it was first published, converted to UTC so summer time is handled. Since 2026-11-16
the time of day comes from the series' release in `FredRelease` instead of a fixed 08:30. All three
releases (CPI, jobs, PCE) are still at 08:30.

**Why compare in C# and not one SQL upsert.** An upsert is one `INSERT … ON CONFLICT DO UPDATE`
statement. In Postgres 17 it can't return the value it replaced, so the warning would need a second
query. Loading first leaves a gap between the read and the write where another writer could change
the row. That can't happen today: the app runs as one process, and `FredImporter` is the only thing
that writes these tables. `MacroPollingService` calls it for both FRED and BLS, on one loop (D-26).
The quota governor uses an upsert because many requests race for the same counter (D-7); here there
is one writer. **If BLS's save step ever moves to its own timer beside FRED's, the two could write
the same month's row at once, and this choice has to be looked at again.**

**Not handled yet:** counting BLS's daily limit of 500 requests. PCE has no release-morning figure:
it comes from BEA (the Bureau of Economic Analysis), not BLS, so it waits for FRED. *Done since this
was written:* BLS's half of the save step and the release calendar that calls it (2026-11-17, D-26).

Turned down:

- **A separate `bls` series beside the FRED one.** Every reader would have to know two series hold
  the same figure and pick between them.
- **Holding the explanation until FRED posts.** For jobs that could be two hours, far past the
  5-minute goal.

## D-24 — App logging is its own project

**DECIDED:**

- The app's own log moves out of `src/Aurum.App.Application/AppLogs/` into a new project,
  `Aurum.App.Logging`. That covers `IAppLogService<T>`, the queue, the background writer
  (`AppLogDrainService`) and `IRequestContextAccessor`. The code itself did not change.
- The new project uses only `Infrastructure.Data` (for the `AppLog` table) and `SharedKernel` (for the
  column sizes).
- `Infrastructure.Pricing`, `Application`, `Aurum.Api` and the tests all refer to it.
- `Application` refers to it directly, even though it would also get it through `Infrastructure.Pricing`.
  `LoggingBehavior` uses it, so relying on the pricing project's reference would break the build the
  day that reference is removed.
- When this was decided, nothing in the pricing code used it yet. D-25 switched the poller,
  `FredImporter` and the rest over from `ILogger<T>`.

Decided and built by me on 2026-11-15.

**Why.** The pricing code had no way to write to `app_logs`. The log service lived in the
Application project, and Application already uses the pricing project (D-20). For the pricing code
to use the log service, the pricing project would have had to refer back to Application. .NET refuses
two projects that refer to each other, so that doesn't build. That's why the poller and
`FredImporter` logged to the console only (until D-25): their failures couldn't be searched in
`app_logs`, and they were gone once the container's own log was cleared. With the log service in a project below both, either
one can use it.

**What it costs.** One more project to list in `Aurum.slnx` and in `src/Aurum.Api/Dockerfile`. If the
Dockerfile is missing the new project, the image build fails at the restore step, so the mistake shows
up straight away rather than at runtime.

Turned down:

- **Putting it in `Infrastructure.Data`.** Both Application and the pricing project already use that
  project, so it would also have fixed the problem without a new project. But it would put a
  background service and the details of each web request (user, IP address) into the database
  project, whose job is tables and saving. The database project would also need the hosting package
  for that one class.
- **Making the pricing project refer to Application.** The two projects would refer to each other,
  and that doesn't build.
- **Undoing D-20, so Application stops using the pricing project.** D-20 already turned this down:
  it needs a copy of three interfaces kept in step by hand, only to make room for this.

## D-25 — The app's own log lines go to the database only

*Updated by D-47:* the price timer now adds about 1,440 rows a day, not 96.

**DECIDED:**

- Every class that logged through `ILogger<T>` now logs through `IAppLogService<T>`, so its lines
  are saved in the `app_logs` table. That covers the three price services, the fallback list, the
  request counter and `QuotaHandler`, the latest-price cache, the price-move calculator, both timers
  (`PricePollingService` and `MacroPollingService`), `FredImporter` and `LoggingBehavior`.
- Two classes keep `ILogger<T>`: the queue (`AppLogQueue`) and its background writer
  (`AppLogDrainService`). The log can't report its own failure through itself.
- **These lines no longer reach the console**, so `docker logs` doesn't show what the price timer is
  doing. Look in `app_logs` instead. Framework output (ASP.NET, EF and Serilog's request log) still
  goes to the console as before.
- `app_logs` has a new `Level` column, using .NET's own `LogLevel` names (`Information`, `Warning`,
  `Error`). `LogErrorAsync` always writes `Error`. `LogAsync` writes `Information` unless the caller
  passes another level. The migration `AddAppLogLevel` set old rows to `Information`, and to `Error`
  where the row has an exception type.
- `LogErrorAsync` takes optional `details` and a log type. The details are saved before the
  exception text, so cutting the text to the column's 4000 characters never removes them.
  Background jobs write `SystemLog`; web requests write `ActionLog`.
- `IAppLogService<T>` and `IRequestContextAccessor` are registered as singletons, which means one
  shared copy for the whole app. Until now they were one per web request. The singletons let
  long-lived classes, such as the timers and the cache, take the log service directly.
- The two Debug-level lines are deleted: "dropped a price that wasn't newer" in the cache and in the
  price-move calculator. The request counter's refusal line stays, at the Information level, because
  D-7 needs it.
- A slow request (over 500 milliseconds) now has no separate console warning. Its usual success row
  is saved at the `Warning` level instead of `Information`, and `DurationMs` shows how slow it was.
- Tests use `ListAppLog<T>`, a stand-in log service that keeps every call. `ListLogger<T>` is deleted.

Decided and built by me on 2026-11-16.

**Why.** The price timer's failures, the request counter's refusals and FRED's changed values were
only on the console. They couldn't be searched next to the web request rows, and they were gone when
the container's log was cleared. D-24 made it possible for the pricing code to use the app log. This
change makes it do so.

The log service can be a singleton because everything it uses is already one: the queue, the clock
and ASP.NET's `IHttpContextAccessor`. It reads the current web request each time it writes a row,
so it never holds on to one request's details. When the app starts in Development, .NET checks that
no singleton uses a one-per-request service. `AurumApiFactoryTests` starts the app that way, so it
would fail if that ever went wrong.

**What it costs.**

- **While Postgres is down, the log rows about the outage are lost.** The background writer can't
  save a batch, so it drops it. Only its console line saying how many rows were lost remains. The
  errors that explain an outage are the ones most likely to be lost.
- **The console is quiet.** Someone used to reading `docker logs` sees almost nothing from the app
  itself, and needs a database connection to see what it's doing.
- **`app_logs` still has nothing that deletes old rows.** Every price check now adds at least one
  row (about 96 a day at the 15-minute interval), plus a row for every web request. Nothing removes
  them yet.

Turned down:

- **Copying each line to the console as well.** It would keep `docker logs` useful, but every line
  would be written twice, in two formats that could drift apart.
- **Writing some lines to the console and others to the database.** Every class would need a rule
  for which goes where, and a line in the wrong place is hard to find.
- **No levels.** Without them, a warning and an error look the same as a routine row, and the only way
  to find problems would be to search the text.
- **A new one-per-request copy of the log service for each line.** It would keep the old lifetime,
  but it adds a step to every log call and gains nothing, because the service holds no per-request
  state.
- **Keeping the Debug lines.** In the database they would add a row for every out-of-order price.
  That's noise nobody reads, and nothing turns them off.

## D-26 — The release calendar wakes the macro timer, and BLS is read inside it

**DECIDED:**

- The calendar is the `macro_releases` table. Each six-hour pass adds the coming dates from FRED's
  `release/dates`. FRED gives dates only, so each release's New York time of day is kept in code, in
  `FredRelease`.
- `MacroPollingService` sleeps until the next six-hour pass or the next release fetch, whichever
  comes first. For each calendar row it fetches twice:
  - **BLS (the Bureau of Labor Statistics), one minute after a CPI or jobs release.** It saves only
    the newest month, and only when that month is later than the newest month stored. If BLS doesn't
    have it yet, it asks again each minute, up to 15 times.
  - **FRED, one hour after every release**, CPI, jobs and PCE. This is where PCE first gets its
    figure, because PCE comes from BEA (the Bureau of Economic Analysis), not BLS.
- Every write happens on that one loop, so D-23's single-writer rule still holds.
- The BLS row is dated on the calendar row's day, so its publish time is exactly the calendar time.

Decided by me on 2026-11-14, built on 2026-11-17.

**Why a table and not only a wake-up time.** The publish time has to outlive the process. Each
figure's `ReleasedAt` must be its real publish time, because the 4-hour background search for an
explanation looks on it. A table also lets the timer find the next wake-up after a restart.

**Why "later than the newest stored month", not "the month before the release date".** A release
usually carries the month before, but not always. The 2025 government shutdown delayed some months
and cancelled October 2025's CPI. Comparing with what is stored works in both cases and needs no
guess about which month a release covers.

**Why only the newest month from BLS.** BLS returns a year of values, revised up to today. Saving the
older months would overwrite FRED's first published values (D-22) and log false mismatches.

**Why one loop, and a cursor.** BLS's 15-minute retry blocks the loop. Each wake handles every fetch
due since the last one handled, not only the ones due right now, so a fetch that falls due during the
retry runs late rather than never.

**Costs I accept:**

- A restart after 08:31 skips that morning's BLS fetch. FRED's fetch an hour later, or the next pass,
  fills the month.
- A failed BLS request ends that morning's BLS fetch. The client's own retries come first, and FRED
  fills the month later.
- If FRED hasn't posted within the hour, the one-hour FRED fetch finds nothing and the next six-hour
  pass picks the figures up. On 2026-12-04 FRED posted the jobs figures after 21 minutes (D-22), so
  the earlier "over two hours" was a later change, not the posting time.
- A date FRED later moves stays in the table. The timer wakes for it, BLS finds no new month, and 15
  of the key's 500 daily requests are spent.

**Run against a real release morning on 2026-12-04 (November jobs).** BLS had the figures at 08:30
(D-23). The BLS fetch saved payrolls and unemployment at 08:31:02 on its first attempt, with
`ReleasedAt` 13:30 UTC. The FRED fetch at 09:30:01 found the same values and updated nothing, so
no `ReleaseValueChanged` warning.

Turned down:

- **A hand-kept calendar file.** It goes stale without warning, and FRED already publishes the dates.
- **Keeping the calendar in memory only.** A restart would lose it until the next FRED call, and
  nothing else could read the publish times.
- **A separate timer for BLS.** Two writers could save the same month's row at once (D-23).

## D-27 — A figure's age is counted from when it came out, and the snapshot shows only what was public then

**DECIDED:**

- `/api/v1/macro/snapshot?asOf=` returns the newest stored figure of each series that was public at
  `asOf`. Leaving `asOf` out means now. Item 6 will pass a price move's start time, and item 5 past
  dates.
- What counts as public depends on the kind of series:
  - **Release figures** (CPI, core CPI, PCE, payrolls, unemployment): published at or before `asOf`
    (`ReleasedAt <= asOf`).
  - **Daily market figures** (the Fed's rate, the 10-year and 2-year yields, the dollar index, VIX):
    dated before `asOf`'s day in New York. A day's figure isn't final until that US day ends.
- Each figure carries `ObservedOn` (the period it describes), `ReleasedAt` (empty for market
  figures) and `AgeDays`. **`AgeDays` counts whole days from `asOf` back to `ReleasedAt`**, or back
  to `ObservedOn` for market figures. It is worked out in one place, the handler, so the endpoint and
  the explanation prompt can't give different ages.
- A figure with no value (FRED's `"."`) is skipped, and the one before it is used.
- An `asOf` in the future is refused with a 400.

Decided by me on 2026-11-14, built on 2026-11-17.

**Why count from the release, not the period.** October's CPI comes out in mid-November. Counted
from the period, it is six weeks old on the morning it comes out, and an explanation would call
the newest news stale. Counted from the release, it is zero days old that morning, which is when it
moves the price (finding 5 in the todo).

**Why leave out figures that came out after `asOf`.** An explanation of a 08:00 move must not cite
the CPI figure published at 08:30. The stored rows already have the publish time, so filtering on it
costs nothing.

**Why New York's date for market figures, not UTC's.** These are US market days. After 19:00 New
York time it is already the next day in UTC, so a UTC rule would accept a figure for a day that
hasn't ended in New York.

**Costs I accept:**

- A market figure for a finished day may not be in FRED yet. FRED posts yields the next afternoon,
  so for a past `asOf` the snapshot can include a figure the app could not have had at that moment.
  It is still a figure for a day that had ended.
- An `asOf` before 2006 (the past-figure start) returns an empty or partial list with no warning.

Turned down:

- **Age counted from the period (`ObservedOn`) for every figure.** It makes every monthly figure
  look weeks old on the day it matters most.
- **Working out the age in the prompt builder.** Two places would count it, and they could drift.
- **Using UTC's date for market figures.** Explained above.

## D-28 — The Fed's rate decisions are a hand-kept list in the release calendar

**DECIDED:**

- Each Fed rate decision is a row in `macro_releases` with the code `fomc` (the Federal Open Market
  Committee, the Fed group that sets the rate). Its time is 14:00 New York, saved in UTC. The table
  and its unique key already fit, so there is no migration.
- The dates are typed into the code, in `FomcCalendar.Meetings`. Each date is the last day of a
  meeting, the day the decision comes out. The list runs from 2025 to January 2028. It was copied
  from the Fed's calendar page (`federalreserve.gov/monetarypolicy/fomccalendars.htm`) on
  2026-11-20. The 2027 and 2028 dates are marked tentative there.
- Every six-hour pass saves the list. When the last date has passed, each pass also writes an
  `FomcCalendarStale` warning to `app_logs`.
- The app fetches nothing for a decision. The Fed's effective rate (`DFF`) doesn't change until the
  next day, and no stored figure depends on the decision. The row is there so item 6, the step that
  explains price moves, can tell that the Fed decided that day.
- `FomcCalendar` is not in `FredRelease.All`. Every pass asks FRED for the dates of each release in
  that list, and FRED has no release for the decisions. `MacroPollingService.Fetches` skips a code
  it doesn't know, so an `fomc` row never wakes the timer.
- Converting a New York time to UTC moved into one helper, `NewYorkTime`, used by both
  `FredRelease` and `FomcCalendar`.

Decided by me on 2026-11-20, built the same day.

**Why a hand-kept list, when D-26 turned one down.** D-26 turned it down because FRED already
publishes release dates. For Fed decisions, nothing does. FRED's release 101 lists every day, not
meeting days (D-26). The warning row deals with the other objection, that a hand-kept list goes
stale without anyone noticing. The Fed publishes its dates more than a year ahead, so one edit a
year keeps it current.

**Costs I accept:**

- Emergency meetings, like the two in March 2020, are not in the list. They are rare, and this app
  has one user.
- A tentative date the Fed later moves stays in the table, because rows are never deleted. Item 6
  would then believe the Fed decided on a day it didn't. The fix is to edit the list and delete the
  row by hand.
- The warning only starts once the last date has passed, so there is no notice in advance. With
  dates out to January 2028, there is time to add the next year.

Turned down:

- **Reading the Fed's calendar page on each pass.** It is a web page, not an API. If the Fed
  redesigns it, the reader finds no dates and raises no error, which is the same silent failure as a
  stale list, but harder to notice.
- **Watching FRED's target-rate series (`DFEDTARU`) for changes.** It only shows decisions that
  change the rate, not ones that hold it. The change also appears the next day, which is too late
  for "the Fed decided today".

## D-29 — News comes from three RSS feeds, is filtered before it's saved, and is read every 15 minutes

*Updated by D-47:* the feeds are now read every 5 minutes, 12 times an hour each.

**DECIDED:**

- The news for item 6, the step that explains price moves, comes from three RSS feeds. RSS is the
  standard format news sites publish their headlines in. The feeds are Investing.com's commodities
  feed, FXStreet's news feed and CNBC's Finance feed. They are listed in `NewsFeed.All`.
- Only gold-related articles are saved. An article counts when its headline or extract contains one
  of these words: gold, bullion, precious metal(s), XAU, Fed, Federal Reserve, FOMC, interest
  rate(s), inflation, CPI, PCE, Treasury yield(s), dollar or safe haven. Only whole words count, and
  case doesn't matter. The check is `GoldNews.IsRelated`, and it runs before saving.
- Each article keeps only its headline, link, a short extract of at most 300 characters, its publish
  time in UTC and which feed it came from (FR-3.7). They go in the `news_articles` table.
- The link is the only duplicate check, across all three feeds. If two feeds carry the same link,
  the feed that saved it first keeps the credit.
- `NewsPollingService` reads every feed when the app starts, then again 15 minutes after each pass
  finishes (`News:Polling:Interval`). Each feed is read on its own, so a broken one can't stop the
  others.
- A date is read only in one of three exact formats, each with a time zone. A date the app can't
  read skips that article.
- If a feed has articles but none of them can be read, a warning is written to `app_logs` once.
  Nothing more is written until the feed works again, which writes one "recovered" row.

Decided by me on 2026-11-21, built 2026-11-21 to 2026-11-23.

**Why these feeds.** The phase plan named Kitco, MarketWatch and CNBC. I checked each on 2026-11-21:

- **Kitco has no feed.** Every address I tried gave a 404 or an HTML page. Its terms also ban
  automated retrieval and storing its content.
- **MarketWatch's feeds aren't usable.** Its Top Stories feed is personal finance. Its two market
  feeds stopped updating in mid-2025.
- **Investing.com's commodities feed** holds 10 articles, covering about 7.5 hours, and about half
  are about gold. It has no extracts.
- **FXStreet's news feed** holds 30 articles, covering about 10 hours, with extracts.
- **CNBC's Finance feed** holds 30 articles over about 10 days. It's mostly Fed and market news.

**What the three feeds' terms say (read 2026-11-24).** None of them mentions RSS feeds by name. Two of
them, taken word for word, forbid what the app does, even for one person's own use:

| Feed | Personal use, as the app does it | Any public or paid use | The clause |
|---|---|---|---|
| Investing.com (terms last changed August 2026) | Forbidden by the wording | Forbidden | §10(c): "expressly forbidden from employing any automated system or software to extract data or content from this website", for any purpose. §14 limits copying or storing its market information, which includes news, to internal, non-commercial use. |
| FXStreet (no date shown) | Allowed | Needs FXStreet's permission | §4 bans copying and reproduction "except for personal and private use". Nothing about automated reading. §5 says linking to its pages needs consent. |
| CNBC, which uses Versant's terms (effective 2025-09-30; CNBC's own page updated 2026-04-28) | Forbidden by the wording | Forbidden | Versant's Prohibited Actions, item 12: no "crawlers, or other data gathering or extraction tools" to "access, acquire, copy, monitor, scrape or aggregate Content". Item 6: no copying or archiving without written permission. |

So the BRD's assumption that these feeds allow headlines and links to be collected (§12) holds for
FXStreet's personal-use clause only.

**I keep all three anyway, for my own use only** (decided 2026-11-24). The feeds are published for
feed readers to fetch on a schedule. The app reads each one 4 times an hour and keeps the headline,
link and a short extract, which is what any feed reader does. Aurum has one user, me, and won't be
launched for public use. The risk is that Investing.com or Versant treats this as the automated
retrieval their terms ban. The worst case is a blocked feed or a request to stop. Either one stops
that feed's articles, and the other two carry on. If Aurum were ever offered to anyone else, all
three would need written permission or replacing first. That would also need these pages read again,
since each site can change its terms at any time.

I didn't read three related pages: FXStreet's own RSS and API pages, FXStreet's terms for its paid
service, and CNBC's licensing page. This is a plain reading of the text, not legal advice.

**Why filter before saving.** The table then holds only articles item 6 can use, so item 6's search
is a time range and nothing else. Most of CNBC's articles have nothing to do with gold, and nothing
deletes old articles yet (§11), so saving everything would fill the table with news nobody reads.
The cost is that adding a word to the list doesn't reach articles already skipped. Item 6 only reads
the 8 hours before a move, so a change to the list is fully in effect within a day.

**Why keep "dollar" and "inflation", though they let in currency news.** On the saved test files,
the list keeps 5 of 10 Investing.com articles, 7 of 30 CNBC ones (all Fed news) and 19 of 30 from
FXStreet. Most of FXStreet's are about other currencies, such as "Chinese Yuan: Brief dip against US
Dollar". I tried a narrower list, with "US dollar" or "dollar index" in place of "dollar", and no
"inflation". FXStreet only dropped to 12, because its currency notes say "US Dollar" anyway. It also
dropped "…a week that belongs to American inflation", which matters for gold. The filter runs before
saving, so an article it wrongly skips is gone for good. An article it wrongly keeps costs one row,
and item 6 can ignore it, for example by ranking articles that name gold itself first.

**Why every 15 minutes.** Investing.com keeps only 10 articles, and on a busy day that can be less
than an hour of news. Reading every 15 minutes gives a 4× margin before an article falls off the
feed unread. It's 12 requests an hour across the three feeds, too few for any publisher to notice.
An article is saved at most 15 minutes after it's published. The main price service is already 15
minutes behind (finding 4 in `ops/phase-2-todo.md`), so the articles from before a move has started
have usually been saved by the time the move is noticed.

**Why exact date formats.** A general date reader accepts a date with no time zone and treats it as
the server's local time. The article would be stored hours off, with no error, and item 6's 8-hour
search would miss it or include it wrongly. With exact formats, such a date skips the article.
Investing.com's dates aren't in the standard RSS format (`Nov 20, 2026 19:26 GMT`), so they have a
format of their own.

**Why warn when nothing can be read, and only once.** That one Investing.com format is all that
keeps the feed working. If the site changes it, every article is skipped. Without a warning the feed
would look quiet, 0 articles saved, with no error. A warning on every pass would be 96 rows a day for
one problem, so the warning is written once and the feed stays quiet until it recovers.

**Costs I accept:**

- The same story under two links, or a link that differs only by letter case or a tracking code
  after `?`, is saved twice. Comparing the text itself is Phase 3 work.
- Investing.com has no extracts, so the model sees only its headlines.
- A link longer than 2,048 characters skips its article. Real links are about 130 characters.
- An article is never updated. If a publisher changes a headline, the first one stays.
- The "can't read this feed" state is kept in memory, so a restart writes the warning once more for a
  feed that is still broken.
- Old articles aren't deleted yet. §11 keeps news for 60 days, and that is work for before launch.
- Investing.com's and Versant's terms, word for word, forbid the app reading their feeds
  automatically. I accept that for a build only I use. Shown to anyone else, it would need their
  written permission.

Turned down:

- **Kitco and MarketWatch.** Explained above.
- **Save every article and filter when item 6 reads.** A change to the word list would then reach
  stored articles too. But most of CNBC's unrelated news would pile up with nothing deleting it, and
  item 6 would have to repeat the rule.
- **A narrower word list.** Explained above.
- **A general date reader.** Explained above.
- **The `System.ServiceModel.Syndication` package.** It reads every kind of feed, but the app needs
  four fields from RSS 2.0, which .NET's built-in XML reader handles.
- **Cutting links that are too long, or sending them through a short-link table of my own.** A cut
  link is a broken link that the duplicate check would treat as a real one. A short-link table would
  need a web address to send readers on from, which this phase doesn't have. The citation would also
  point at my own site instead of showing the publisher.
- **A warning on every pass while a feed can't be read.** Explained above.

## D-30 — The Ollama client is its own project, sends one request at a time, and accepts only answers of a fixed shape

**DECIDED:**

- The code that talks to Ollama (the program that runs AI models on my own machine) lives in a new
  project, `Aurum.App.Infrastructure.AI`, in its `Ollama/` folder. It refers to `Aurum.App.Logging`
  and `Aurum.App.SharedKernel` only. `Aurum.Api` refers to it. Nothing else does yet: item 6's
  worker will add the first reference.
- The project writes nothing to the database. It has no direct reference to
  `Aurum.App.Infrastructure.Data`, but `Aurum.App.Logging` has one, so the database code can be
  reached through it. Nothing in the AI project uses it.
- `IOllamaClient` is the only way in. It has four methods:
  - `ChatAsync<T>` asks one job's model for an answer shaped like the C# record `T`.
  - `EmbedAsync` turns one text into one embedding (a list of numbers that lets two texts be
    compared by meaning).
  - `GetModelInfoAsync` reads a job's model fingerprint (its digest) and Ollama's version, fresh on
    every call.
  - `LoadAsync` loads a job's model into the graphics card's memory without asking it anything.
- **One request at a time.** The client is a single shared object holding a lock that lets one
  caller in at a time. Chat, embed and load all wait for it. Reading the model's fingerprint
  doesn't wait, because Ollama answers that at once even while it writes an answer. A retry happens
  while the lock is still held.
- **A map from job to model, in settings** (`Ollama:Jobs`). There are three jobs:
  - Write and Check both use `gemma4:12b-it-qat`, with a context window of 16,384 word-pieces. The
    context window is how much text the model reads at once.
  - Embed uses `nomic-embed-text`, with a context window of 2,048.

  No model name is written in the code. All three names can be changed from `.env`, because
  `docker-compose.yml` passes them on. A job missing from the map stops the app at startup.
- **Every request carries every setting that affects the answer**, never Ollama's defaults:
  - the job's model and context window
  - temperature 0 and seed 42, so the model picks words the same way each time
  - `keep_alive` -1, so Ollama never unloads the model between moves
  - no streaming, and thinking mode off, so the model doesn't write out its reasoning first
- **Answers must fit a fixed shape.** Each kind of answer is a C# record. The JSON schema sent to
  Ollama as its `format` option is built from that record by .NET's `JsonSchemaExporter`. The answer
  is then read back with .NET's strict settings (`JsonSerializerOptions.Strict`): every field
  required, no unknown fields, and no empty value where the record doesn't allow one. An answer that
  doesn't fit throws `OllamaAnswerException`, and the client doesn't retry it. Item 6 decides what
  happens next.
- **An answer is also refused when it is incomplete:**
  - when the prompt used the whole context window, because Ollama has probably cut part of it
  - when Ollama says the answer stopped for any reason other than finishing (`done_reason` isn't
    `stop`)
- **Text too long to embed fails** instead of being cut (`truncate: false`).
- **The answer shapes are drafts**, in `Ollama/Answers/`. Item 6 may change them:
  - `ExplanationAnswer` has the summary, one main cause, the other causes and the numbers of the
    articles it cites. Each cause has a confidence percentage.
  - `CheckAnswer` has a score from 0 to 100, a yes or no for "gives advice", and a reason.
  - A cause is one of FR-2.5's ten categories, as an enum (`Cause`). It is sent and read by its
    name, so the schema lists all ten and Ollama can only pick one of them.
- **Time limits.** Each attempt may take 3 minutes. There are 2 attempts, with a fixed 2-second wait
  between them, so the retries give up after 6 minutes 2 seconds at most. The web client's own
  limit is 5 seconds longer, and ends a reply that stalls part-way (changed 2026-12-31, see D-13).
- **Prompts are versioned files** in `ops/prompts/`, named `{name}.v{n}.md`. The version comes from
  the file name, and the highest number wins. A changed prompt is a new file. Today's two files are
  placeholders; item 6 writes the real prompts.
- **A check at startup** (`OllamaStartupCheck`) runs in the background, so startup doesn't wait for
  it.
  - It checks that every job's model has been downloaded, then loads each one, using the job's real
    settings.
  - It writes `OllamaModelsLoaded` to `app_logs`, with Ollama's version and each model's
    fingerprint. A model that isn't downloaded writes an `OllamaModelMissing` error row instead,
    which names the `ollama pull` command to run. Anything else writes `OllamaStartupCheckFailed`.
  - It never stops the app.
  - `docker-compose.yml` now starts the API only once Ollama's own health check passes.
- **Tests never reach a real Ollama.** `AurumApiFactory` swaps in `FakeOllamaClient`, which answers
  whatever a test sets up, and removes the startup check.

Decided by me on 2026-11-24, built 2026-11-24 to 2026-11-25. Checked by hand against the real
Ollama on 2026-11-25 (see "Checked against the real Ollama").

**Why a project of its own.** The other choice was a folder inside `Infrastructure.Pricing`. That
needs no new project, but it mixes the AI client into the price code. If Aurum goes live, a cloud AI
client takes the place of this one (D-6), and it would have no clear home. In a project of its own,
the cloud client can sit beside `Ollama/`. The new project can't cause a loop, because it refers to
neither Pricing nor Application.

**Why one request at a time, and why the lock sits outside the retries.** The graphics card writes
one answer at a time. A second request would only wait inside Ollama, with its own time limit
already running, and one answer takes about 30 seconds (D-6). With the lock, a request's time limit
starts only once it holds the lock, and waiting for the lock is limited only by the caller. The
lock is held through every retry, so a retry can't let a waiting caller in first.

**Why a single shared client with a named web client.** .NET's usual "typed" web client is created
afresh each time something asks for it, so each copy would have its own lock and nothing would wait.
So the client is one shared object, and it gets its web client by name from .NET's
`IHttpClientFactory`.

**Why these time limits.** D-6 measured a cold start at 26 seconds and a move at about 30. The
standard retry setup allows 10 seconds an attempt, which would cut off almost every answer. 3
minutes leaves room for a card that slows down, as D-6 saw it do. The retry library (Polly) refuses
a setting of zero retries, so the fewest attempts is 2. The total limit is worked out from the other
settings, so the second attempt is never cut short. The web client's own limit is worked
out from that total too, because its usual 100 seconds would cut in before any of these.

**Why the schema is built from the record.** One record describes the shape Ollama is asked for and
the shape the app accepts, so the two can't drift apart. No second schema library is needed. Strict
reading means a missing field is a failure, not a guess.

**Why the extra checks for an incomplete answer.** Ollama cuts a prompt that is too long from the
front, without saying so (finding 11 in `ops/phase-2-todo.md`). The model then answers from part of
the background. A prompt that used the whole window is the only sign. An answer that hit the output
limit stops part-way, and can still be valid JSON if it stopped between two fields.

**Why the main cause is a field of its own.** With a "main" flag on each cause instead, the model
could mark none or two, and only a later check would notice. With its own field, the shape allows
exactly one (BR-04).

**Why causes are read by name only.** .NET's strict settings have no rule for enums, so a cause
would otherwise be sent and read as a number. .NET's usual name-based rule also accepts a number,
such as `99`, which is no category at all. `NamesOnlyEnumConverter` turns that off.

**Why articles are cited by number.** The prompt numbers each article, and the app looks up the
link. The model can't make up a web address.

**Why the fingerprint is read on every call.** Downloading a model again under the same name
(`ollama pull`) can change the file behind it. A fingerprint read once at startup would then be
recorded against answers from a different file.

**Why the startup check logs instead of stopping the app.** Prices must keep working when the AI is
down. By default, an error escaping a background job stops the whole app, so the check catches every
error and writes it to `app_logs`.

**The limit on repeating an answer.** Every explanation will be saved with its full prompt, the
prompt version, the model's fingerprint, Ollama's version, the temperature and the seed. Sending all
of that again should give the same answer. But a graphics card doesn't promise to do its arithmetic
in exactly the same order every time, so a word can still come out differently. "Recreated" means the
same inputs and settings were sent, not that the same text comes back.

This happened in the real check. The same chat request, sent twice with temperature 0 and seed 42,
came back with one word different: "cooler than anticipated" the first time, "lower than
anticipated" the second. The second request reused 107 of its 112 prompt word-pieces from Ollama's
cache of the previous prompt, so Ollama took a different path to the same answer. That is the likely
cause, but I haven't proved it.

**Costs I accept:**

- Moves wait in line, behind each other and behind any embedding. At about 30 seconds an answer,
  that only threatens the 5-minute target when many moves arrive together.
- A stuck Ollama holds the lock for up to 6 minutes 2 seconds, and everything else waits.
- Ollama is told the C# names (`MainCause`, `FedAndRates`), so the prompts must use them.
- The schema doesn't hold number ranges or list lengths. Confidence and score from 0 to 100, 3 to 5
  articles and 2 to 4 sentences are all left for item 6 to check after reading.
- `Program.cs` names three more of the project's internal types: `OllamaOptionsValidator`,
  `OllamaClient` and `OllamaStartupCheck` (D-5).
- The startup check runs once. If Ollama restarts later, nothing loads the models again, and the
  next request pays the cold start.
- Compose won't start the API until Ollama is healthy. If Ollama never becomes healthy, prices don't
  start either. That only happens when compose starts the stack.
- A model shared by two jobs and not downloaded writes two error rows, one per job.
- Editing a prompt file in place keeps its version number. The saved full prompt still shows what
  was sent.

**Checked against the real Ollama** (Ollama 0.40.9, on 2026-11-25). Three checks, all passed:

1. **`docker compose up --build`.** The API started only once Ollama's health check passed. The
   startup check wrote one `OllamaModelsLoaded` row, with Ollama's version and the three digests,
   about 100 seconds after the stack started; most of that was Gemma loading. `ollama ps` then showed
   both models on the card, each `UNTIL Forever`, at windows of 16,384 and 2,048.
2. **A model name that doesn't exist.** I restarted only the API with
   `Ollama__Jobs__Embed__Model=nomic-embed-missing` set for that one command. The app wrote one
   `OllamaModelMissing` error row naming `ollama pull nomic-embed-missing`, and no
   `OllamaModelsLoaded`. The price check, the three news feeds and FRED all ran in the same seconds.
3. **One real chat and one real embedding**, sent with `curl` in exactly the shape the client sends.
   The plan's `RealOllamaTests`, a C# test run only by hand, were never written, so the C# client
   itself has still not sent a chat or an embedding to a real Ollama. The startup check did use it,
   for reading the models and loading them. *Since 2026-12-12,* the C# client has sent real chats:
   item 6's prompts were checked through it by hand (D-36).

What those checks settled. Each of these had been my reading of Ollama's documentation or source:

- **`keep_alive` as the number -1 works.** The models show `UNTIL Forever`.
- **Gemma accepts thinking mode switched off** (`think: false`). The answer came back as asked.
- **An empty request loads the model.** After the startup check alone, both models were on the card.
- **`prompt_eval_count` counts reused prompt text.** The second of two identical chats reported 112,
  the same as the first. A separate field, `prompt_eval_cached_count`, said 107 of them came from
  the cache. So the "whole window" check counts correctly.
- **Text too long to embed** gets a 400 with `{"error":"the input length exceeds the context
  length"}`. The client turns that into an error and doesn't retry it.
- **Ollama lists models without a `library/` prefix**, for example `nomic-embed-text:latest`, which
  is the form the client matches.
- **Gemma and `nomic-embed-text` fit on the card together** (D-6): 8.0 GB and 335 MB, both entirely
  on the graphics card.
- **An answer fits the schema.** The chat's answer had exactly the four fields, and each cause was
  one of the ten names.

What the checks showed that I hadn't expected:

- **The first real answer took 46 seconds**, with the model already loaded. It spent 32 seconds
  reading a 112-piece prompt and wrote at about 13 word-pieces a second. The same request again took
  3.3 seconds, writing at about 54. I don't know why the first was slow: it may be warm-up on the
  first real request, or the card running at lower power, as D-6 saw. It still fits the 3-minute
  limit per attempt and the 5-minute target.
- **With the one-line placeholder prompt, every confidence came back 0**, and the main cause was
  "gold fund flows" for a move after a soft inflation report. The shape was valid, so the client
  accepted it. This says nothing about the real prompts, which item 6 writes, but it shows why item
  6 must check the 0 to 100 range itself: the schema doesn't stop a 0.

**Still not checked:**

- whether embedding uses the temperature and seed. Ollama accepts them without an error, but nothing
  shows whether it reads them.
- whether Ollama's schema rules follow a `$ref` (a schema pointing to another part of itself). The
  shapes have none, and a test fails if one appears.
- an embedding sent by the C# client itself to a real Ollama. *Chats were checked on 2026-12-12*
  (D-36).

Turned down:

- **A folder in `Infrastructure.Pricing`.** Explained above.
- **A typed web client.** Each copy would have its own lock.
- **No lock, letting Ollama queue the requests.** Each request's time limit would run while it
  waited inside Ollama.
- **A second library to write the schema.** There would be two descriptions of one shape to keep in
  step.
- **Retrying an answer that doesn't fit, inside the client.** Item 6 owns that, with its "Failed"
  status.
- **A "main" flag on each cause.** Explained above.
- **Exactly one prompt file per name.** It is simpler, but changing a prompt would mean deleting the
  old one.
- **Stopping the app when a model is missing.** Explained above.

## D-31 — Sign-in uses a random token checked in Redis, and every endpoint needs it unless marked open

**DECIDED:**

- **Accounts live in a new `users` table.** Each has a name, a password hash, a role (`Admin` or
  `User`) and a status (`Active`, `Locked` or `Deactivated`). Two names that differ only in case are
  one account. Users are never deleted. **Changed by D-44:** deactivating one used to be final; an
  Admin can now reactivate it.
- **Passwords are hashed with ASP.NET's own `PasswordHasher`.** It is a deliberately slow hash with a
  random salt per password, so two users with one password don't share a hash. It ships with
  ASP.NET, so no new package was needed. New passwords must be 12 to 128 characters.
- **Signing in returns a token: 32 random bytes, written as text.** The client sends it on every
  request as `Authorization: Bearer <token>`. The token means nothing by itself. The server looks it
  up.
- **Sessions are kept in Redis**, a small in-memory database that runs as its own compose service.
  Redis stores the token's SHA-256 fingerprint (a one-way hash), never the token. The entry holds the
  user's id and role, and it ends after 8 hours with no request. Every request restarts those 8
  hours. A second Redis entry per user lists that user's sessions, so all of them can be ended at
  once.
- **Checking a request reads Redis only.** Postgres isn't asked. That works because of one rule: **a
  session exists only for an Active user.** Locking, deactivating, an Admin setting a password, and
  the automatic lock all end every session the user has. Changing your own password ends all your
  other sessions and keeps the one you used.
- **Every endpoint needs a sign-in unless it is marked open on purpose.** This is ASP.NET's
  "fallback policy": it applies to every endpoint that says nothing about sign-in. Only four things
  are open: signing in, registering, the two health checks, and the OpenAPI document in Development.
  A test lists them and fails when another one appears. The price, events and macro endpoints and the
  price hub now need a sign-in, which changes D-19 and D-20.
- **The hub can take the token in its address**, as `?access_token=`, because a browser can't add a
  header to a WebSocket. The app accepts it there on `/hubs/*` addresses only.
- **The first account registers itself and becomes an Admin.** After that only an Admin can create
  accounts, and can make another Admin. **Added by D-44:** a new user must replace the password the
  Admin chose, and add a profile, before anything else works.
- **Five wrong passwords in a row lock the account and end its sessions.** An Admin's automatic lock
  ends after 15 minutes. A normal user stays locked until an Admin unlocks them. A lock set by hand
  never ends by itself.
- **Signing in never says why it was refused.** An unknown name, a wrong password, a locked account
  and a deactivated one all get the same 401 and the same message. For an unknown name the app still
  hashes the password, and it checks the password before the status, so the time taken doesn't tell
  them apart either.
- **The status endpoint won't lock or deactivate the only active Admin.**
- **A new project, `Aurum.App.Infrastructure.Auth`**, holds the password hashing and the Redis
  session store. Redis is an outside system, like Ollama (D-30). In `Aurum.App.Infrastructure.Data`
  it would sit beside the database code it has nothing to do with. In `Aurum.Api` it would put
  infrastructure into the place that only wires things up. The Application layer uses it directly,
  as it uses Pricing (D-20).

**Why a random token and not a signed one.** The usual alternative is a JWT (JSON Web Token), a token
that carries the user's details and a signature, so the server can check it without looking anything
up. Its weakness is ending it early. A JWT stays good until it expires, so signing out or locking an
account does nothing until then, unless the server keeps a list of cancelled tokens. That list would
be one lookup per request again, the thing a JWT was meant to avoid, plus a signing key to guard and
rotate. A random token checked in Redis costs the same one lookup, and signing out or locking takes
effect on the very next request.

**Why the locks.** Each of these was a real gap, found while building:

- **A sign-in could leave a session behind for a locked user.** Every command runs inside a database
  transaction, and its changes are saved only after the handler returns. So "lock the user, then end
  their sessions" ends the sessions before the lock is saved. A sign-in running at the same moment
  could still read the user as Active and create a new session in between. The fix is a row lock
  (`SELECT … FOR UPDATE`). Sign-in and every command that ends sessions lock the user's row first.
  The second to arrive waits for the first to finish. Either the sign-in finishes first and the lock
  ends its session, or the sign-in waits and then reads Locked. The plan's fix was to read the status
  again after creating the session. It doesn't work: the lock isn't saved yet at that point, so the
  second read still says Active.
- **Two people registering on an empty table could both become an Admin**, because each sees the
  table empty. **Two Admins locking each other at once could each see the other as the second
  Admin**, and leave none. Both are "check, then write" steps. Register and the status change take
  a Postgres advisory lock first: a named lock that only one transaction holds at a time, released
  when it ends. They then run one at a time. The plan suggested a stricter transaction setting
  (serializable). That would have meant changing the transaction step for one command, and turning
  its "try again" errors into replies.

**Keeping tokens and passwords out of the logs.** The raw token exists in two places only: the
sign-in reply and the code that checks each request. Everything else holds its fingerprint. The log
stores a request's path without its query string, which is what keeps the hub's `?access_token=` out
of the database. No error message repeats what was typed. Commands that hold a password hide it from
`ToString()`, because C# records print every property. A test runs a whole session and searches
every column of every log row for the token and the passwords. It was checked against two
deliberate leaks, logging the query string and removing a `ToString()` override, and failed both
times. The console is not covered: Serilog's `Microsoft.AspNetCore`
setting must stay at Warning or above, because at Information it prints request addresses, hub
tokens included.

**Known limits.**

- **Anyone can lock an account, and sign its owner out, by sending five wrong passwords.** Nothing
  limits attempts by IP address. I accept that for a build only I use.
- **The automatic lock can leave no active Admin.** Only the status endpoint checks for the last
  Admin. An only Admin who is locked automatically is back in after 15 minutes.
- **A Redis restart signs everyone out.** Redis has no saved copy on disk. For one user that is a
  second sign-in, not a problem.
- **If Redis is down, every request that carries a token gets a 500**, and so does a sign-in.
- **An open WebSocket stays open after its session ends.** The token is checked when the connection
  opens.
- Wrong current passwords on "change my password" aren't counted toward a lock.
- Not built: refresh tokens, multi-factor sign-in, email and password reset by email, and tenants.

Turned down:

- **A JWT.** Explained above.
- **ASP.NET Identity**, Microsoft's full account system. It brings its own tables, cookies and many
  features this app doesn't use, for one user. The password hasher from it is used on its own.
- **Keeping the price endpoints and the hub open.** D-19 and D-20 left them open only because there
  was no way to sign in yet.
- **Reading the status again after creating the session.** Explained above.
- **A serializable transaction for register.** Explained above.
- **Taking user ids, roles or sessions from the request body.** The client could write anyone's.
  They come from what the server attached to the request after checking the token.

## D-32 — Events are grouped into moves by their end times, and each move is explained once

*Updated by D-47:* `MoveJoinGap` stays at 30 minutes, which is now 30 polls, not two.

One real price move saves several events. In one poll the 15-minute and 1-hour windows can both
cross their thresholds, and the next poll can fire the 15-minute window again. Item 6 explains moves,
not events. Without grouping, one move would get three or four explanations.

**DECIDED:**

- **A new `price_moves` table.** One row is one real move: its symbol, its direction (`Up` or
  `Down`), `StartedAt` (the earliest window start of its events), `FirstEventAt` (when the event that
  opened it ended) and `LastEventAt` (the latest end time that joined it). Each `price_events` row
  gets a `MoveId` pointing at its move. Events saved before this change have none.
- **One explanation per move.** When a move is created, the app writes a waiting row in
  `explanations`. That row is the move's place in the queue for item 6. A unique index on
  `explanations.MoveId` makes the database refuse a second row for the same move, even if the code
  tried. Events that join the move later don't queue another one. The row's `CreatedAt` is when the
  move was queued, so there is no separate column for it.
- **The rule.** An event joins the newest move with the same symbol **and the same direction** when
  both of these hold:
  - it ended no more than `MoveJoinGap` after the move's last event, and
  - it ended no more than `MoveMaxLength` after the move's first event.

  Otherwise it opens a new move. There is no "closed" column. A move is closed when no event can join
  it any more.
- **Times are the prices' own times** (`WindowEndedAt`), never the clock, so replaying old prices
  gives the same moves. This is the same choice D-18 made for the waiting period.
- **Two settings, in `Significance` beside the thresholds**, with no defaults in code:
  - `MoveJoinGap`, 30 minutes. That is two polls at the 15-minute rate, so one missed poll doesn't
    split a move.
  - `MoveMaxLength`, 2 hours. A trend that lasts all day gets a new move, and a new explanation, every
    2 hours, not one for the whole day.

  The app refuses to start if `MoveJoinGap` is zero or less, if `MoveMaxLength` is shorter than
  `MoveJoinGap`, or if `MoveJoinGap` is shorter than `PricePolling:PollInterval`. Without the last
  check, every poll would open a new move. A setting left out reads as zero, so the first check also
  catches a missing one.
- **One poll's events are saved and grouped in one database transaction.** If any step fails, none of
  that poll's events, moves or waiting rows are kept. An event saved without a move would never be
  explained, and nothing would notice. The price itself was saved earlier and stays (D-16, D-18). The
  "PriceEvent" log lines are written after the transaction is saved, so an event that was undone is
  never logged as saved.
- **The newest move is read from the database each time**, not held in memory. A restart doesn't lose
  the move that is still open (`Open_move_is_found_after_a_restart`).

A worked example with the shipped settings:

| Event ends at | Event | What happens |
|---|---|---|
| 10:00 | 15m Up and 1h Up | The first opens move A and queues it. The second joins A. |
| 10:15 | 15m Up | Joins A: 15 minutes after A's last event. |
| 10:45 | 15m Up | Joins A: exactly 30 minutes, which still counts. |
| 11:30 | 15m Up | Opens move B: 45 minutes after A's last event. |
| 11:45 | 5m Down | Opens move C: there is no Down move to join. |

And a steady trend that fires every 15 minutes from 10:00: the 12:00 event joins (exactly 2 hours after
the first), and the 12:15 event opens a new move.

**Why end times, and not overlapping time spans.** The plan first said "an event joins a move when
their time spans overlap". A 1-day event's span covers the last 24 hours, so it overlaps almost any
move from today. A fresh move would join an old one that was already queued, and never be explained.
Fixing that needs extra rules about which part of a span counts. Those rules end up as the end-time
rule, only harder to read.

**Why the newest move of the same direction.** Nested windows can point different ways: the 15-minute
move can be down while the 1-day move is up. If an event joined the newest move of either direction,
those mixed events would keep opening new moves, one every poll.

**Known limits.**

- **A move that grows after it is queued keeps its first explanation.** Explaining it again is not part
  of Phase 2.
- **Rise, fall, rise within 30 minutes:** the second rise joins the first rising move, and the fall is
  its own move.
- **A 1-day event that opens a move sets `StartedAt` 24 hours back.** Item 6 uses the start time for
  its news search (D-27), so that search is wide for such a move.
- **Only one copy of the app may poll.** "Find the newest move, then write" isn't safe with two
  writers. The unique index still stops a second explanation for one move.
- **The startup check allows `MoveJoinGap` equal to `PollInterval`.** At that value, one missed poll
  splits a move. The shipped 30 minutes is two polls, so it doesn't.
- **A move can't be deleted while its events or its explanation point at it.** Both links refuse the
  delete. Running the grouping again over old events would need that changed first.

Turned down:

- **Overlapping time spans.** Explained above.
- **The newest move of either direction.** Explained above.
- **A "closed" flag, set by a timer.** The two limits already say when a move can no longer grow, so
  a flag would only repeat them.
- **Explaining a move again when it grows.** It would mean two explanations for one move, the thing
  this decision exists to stop.

## D-33 — The store of past moves is seeded once from a hand-downloaded daily price file, through raw SQL

Item 6 gives the model "similar past moves" as background (FR-2.2). They are found by comparing
embeddings: an embedding is a list of numbers an AI model makes from a piece of text, so two texts
can be compared by meaning. A live move only joins the store after it is explained, so for months a
search would find nothing. The store is therefore seeded with past one-day moves since 2006.

**DECIDED:**

- **A `move_embeddings` table, read and written with raw SQL** (first `MoveEmbeddingSql`, in
  Application). *Since D-34,* this SQL is `IMoveEmbeddingRepository`, in the Data project. It stays
  raw SQL. EF Core can't
  map pgvector's `vector` column without the `Pgvector.EntityFrameworkCore` package. The app runs
  only two statements against the table, insert and find-nearest, and the Data project already pins
  its Npgsql and EF versions by hand because of version clashes. A new package isn't worth that risk.
  The table is outside EF's model, so its migration (`AddMoveEmbeddings`) is written by hand and the
  model snapshot doesn't change.
- **The columns.** `MoveId` (the live `price_moves` row, null for a seed row), `Source` (`seed` or
  `live`), `OccurredAt`, `Text` (exactly what was embedded, so it can be embedded again with another
  model), `Model`, `Embedding` (768 numbers, the length `nomic-embed-text` makes), and the two audit
  times. A check rule makes a seed row have no `MoveId` and a live row have one.
- **Indexes.** An HNSW index on `Embedding` with cosine distance. HNSW is a fast index for finding
  nearest matches; cosine distance measures how closely two lists of numbers point the same way. One
  row per live move per model, and one seed row per day per model. The second lets a half-finished
  seed carry on with `ON CONFLICT DO NOTHING`.
- **The search only looks at rows made by the current model,** and leaves out the move being
  explained.
- **The price history is a file downloaded by hand from Stooq** (`stooq.com/q/d/?s=xauusd`, the
  daily XAUUSD CSV, gold priced in US dollars). Since March 2026 Stooq hands out its API key on a
  CAPTCHA page, a "prove you're human" test, so a program can't fetch it. I save the file as
  `ops/data/xauusd_d.csv`, which is gitignored. Compose mounts `ops/data` read-only at `/seed`, and
  `PastMoves:SeedFile` points at it. Its terms are treated like the news feeds' (D-29): personal use
  only, never shown to anyone else. If the key turns out not to be free, the fallback is Yahoo
  Finance's gold futures history (`GC=F`), downloaded by hand the same way. It is futures, not the
  spot price.
- **A seed move is a day whose close-to-close change is at least the live 1-day threshold**,
  `Significance:Windows:1d:MinPercent` (2.00% today). The seeder reads the setting, so a seed move
  meets the same bar as a live 1-day event. Only days from `Macro:Polling:HistoryStart` (2006-01-01)
  on, since there are no economic figures before that. A seed move's time is 17:00 New York on the
  day, when the gold trading day ends. That is an assumption: Stooq doesn't say what time its close is.
- **One function writes the text for seed and live moves** (`MoveText.Describe`). If the two were
  written differently, the search would compare the wording, not the moves. The rules:
  - Size and length in words as well as numbers, because embedding models compare numbers badly.
    Size: under 0.5% small, 0.5 to 1% medium, 1 to 2% big, 2 to 3% large, 3 to 5% very large, 5% and
    over extreme. Length: "within an hour" (up to 1 hour), "over a few hours" (under 12 hours),
    "over one day". The percent is still written, to one decimal.
  - The release figures (CPI, core CPI, PCE, payrolls, unemployment) published on the same New York
    day before the move began, named in that order.
  - The latest 10-year and 2-year yields, VIX and dollar index known when the move began, to one
    decimal. They come from the snapshot query (D-27), so seed and live moves use the same rule for
    "latest".
  - **No news,** because past news can't be fetched (finding 10). Live moves leave it out too, or
    every live move would look unlike every seed move.
  - **No Fed decisions,** because `FomcCalendar` only lists 2025 onwards (D-28), so seed moves before
    2025 would never name one. Left out of live moves for the same reason.
  - **Every text starts with `clustering: `.** `nomic-embed-text` expects a short task label at the
    start of each text, and this is the one meant for comparing like with like. This is my reading of
    the model's notes, not something I measured.
  - Numbers are written with a dot in any culture.
- **The seed runs once at each startup, in the background** (`PastMoveSeedService`). Not a separate
  command: the app runs as one process, and the Ollama client's one-request-at-a-time lock only works
  inside one process (D-30). What it does, in order:
  1. No file: one `PastMoveSeedFileMissing` warning in `app_logs`. The app carries on.
  2. Not every economic series has a figure from the first year yet (a fresh database, where the macro
     timer is still loading history): one `PastMoveSeedWaiting` row. The next restart tries again.
     It waits for every series, not just one, because the timer loads them one by one and a seed run
     halfway through would save texts missing the rest for good.
  3. Otherwise it embeds and saves every qualifying day not already stored for the current model,
     one at a time, and writes one `PastMovesSeeded` row with how many were added and how many were
     already there.
  4. Any error: one `PastMoveSeedFailed` row. The rows already saved stay, and the next restart
     carries on.
- **A day isn't seeded until its close has passed.** A file downloaded during the trading day ends
  with a part-day price. Stored then, the day could never be corrected, because a later run skips
  days already stored.
- **The seed's size: 397 one-day moves** (194 up, 203 down), from 2006-01-03 to 2026-12-10. They come
  from the Stooq file downloaded on 2026-12-11. The file had no gap over 4 days after 2006. The years
  are uneven: 62 moves in 2008 and 56 in 2026, but 1 each in 2017 and 2018. So a 2026 live move will
  often match other 2026 days.
- **The first check by hand passed.** The 8 nearest matches to 2013-04-15 (a fall of 8.8%) were all
  extreme falls, 5.3% to 9.9%. The cosine distances were very close together, 0.0018 to 0.0021. The
  texts share one template, so the ranking rests on small differences.

**Known limits.**

- **Every seed move is one day long** (finding 7: there are only 30 days of minute prices). A
  20-minute live move is compared against whole days, so its matches are about the same kind of day,
  not the same shape of move.
- **A new embedding model needs a new migration,** since the length is part of the column, and a
  re-seed by hand.
- **There is no measure of whether the matches are good.** There is no scored test set (D-6). The
  check is a look by hand at the nearest matches of a well-known day.
- **A fresh clone can't seed until the file is downloaded again.**
- **Live moves aren't added yet.** Item 6 adds them after saving an explanation, with
  `MoveFacts.FromLiveMove` and `IMoveEmbeddingRepository.InsertAsync`. *Done since D-36.*

Turned down:

- **The `Pgvector.EntityFrameworkCore` package.** Explained above.
- **A Stooq client on a timer.** A program can't pass the CAPTCHA.
- **A separate seed command.** It would send embeddings alongside the app's own requests, outside the
  lock.
- **Naming news and Fed decisions in live moves only.** Explained above.

## D-34 — Only the Data project uses `AurumDbContext`

**DECIDED (2026-12-11).** `AurumDbContext` is the Entity Framework (EF) class that holds the
database connection and maps tables to C# classes. Only code in `Aurum.App.Infrastructure.Data` may
use it. Every other project reaches the database through repositories and `IUnitOfWork`, which also
live in the Data project. That covers the business rules (`Aurum.App.Application`), the web layer
(`Aurum.Api`), Pricing, AI, Auth, Logging and the tests.

A repository is a class that reads and writes one kind of data. `IUnitOfWork` saves changes, and
runs several writes in one transaction so that all of them are saved or none are.

**What this replaces.** Two rules in `docs/best-practices-api.md` used to allow the context outside
the Data project:

- A query handler could read through `AurumDbContext` directly.
- A command handler could use it to read a different kind of data, or for bulk updates and deletes.

Both are gone. A handler that needs a query a repository doesn't have adds a method to that
repository.

*Since D-35,* that method returns a DTO, not an entity.

**Raw SQL moves too.** `MoveEmbeddingSql`, `PriceEventSql` and `PostgresQuotaGovernor`'s statements
become repository methods in the Data project. They stay raw SQL: D-7 and D-33 still hold. Only
where the SQL lives changes.

**Two exceptions, and only two:**

1. **`Program.cs` names the context once, to register it** (`AddDbContext<AurumDbContext>`), because
   every registration lives there (D-5). Nothing else in `Aurum.Api` touches it. The startup
   migration moves into a method in the Data project.
2. **Tests of Data-project code.** `PostgresFixture` creates contexts, and tests of classes in the
   Data project use them: `UserRepositoryTests`, `SchemaTests`, and each new repository's tests.
   Every other test sets up its rows and checks them through repositories and `IUnitOfWork`.

**Why.** The business rules stay apart from how the data is stored. Every query lives in one
project, so there is one place to look for it and to change it. And a handler that takes a
repository interface can be tested with a fake one.

**How it's enforced.** The project references can't enforce it. Application, Pricing, Auth and
Logging all reference the Data project, because the repositories, `IUnitOfWork` and the entities
live there, so the context is visible to them. Instead, `DbContextBoundaryTests` reads every `.cs`
file under `src/`. It fails when a file outside the allowed list names `AurumDbContext` or calls
`CreateDbContext(` in code (comments don't count).

**When this was decided, 38 files broke the rule:** `Program.cs`'s startup migration, 7 files in
Application (the five query handlers, `MoveEmbeddingSql` and `PastMoveSeeder`), 9 in Pricing, 1 in
Logging (`AppLogDrainService`) and 20 test files. The test keeps them on a list of known
violations, so it passes today and fails on any new one. The list may only shrink: the test also
fails when a listed file no longer uses the context, so its line has to be removed. The fix is
planned in `ops/phase-2-todo.md`, before item 6.

*Since 2026-12-12,* no file breaks the rule. The list of known violations is empty and has been
removed from the test, as has `EntityBoundaryTests`'s (D-35). Tests check a column no repository
returns with `PostgresFixture.QueryAsync`, plain SQL into a record of the test's own, rather than
through the context. The startup migration is `DatabaseMigrator.MigrateAsync`, in the Data project.

**One scope for one piece of work.** A transaction belongs to one context, and each service scope
has its own. So a timer gets `IUnitOfWork` and every repository from one scope and passes them
down. `PricePollingService.PollOnceAsync` does this for the whole poll, the macro and news timers do
it for each series or feed, and the log writer does it for each batch. A helper that opened a scope
of its own would get its own context and transaction, and its writes would be saved even when the
caller's roll back. `Failed_poll_leaves_no_event_move_or_waiting_row` fails if `PriceMoveGrouping`
does that.

`QuotaHandler` is the exception, on purpose. It opens its own short scope for each request it
counts, so the count is saved even when the poll that sent the request fails. A provider bills the
request either way (D-7).

**Known limits.**

- The test reads text. Code that reaches the context without naming it slips past. For example, code
  that asks for the base class `DbContext`, or calls `GetService` with a type held in a variable.
- A comment at the end of a line of code that names the context counts as a use.
- Tests that set up rows need repository methods to do it. Some of those methods may exist only for
  the tests.

Turned down:

- **Moving the repository interfaces, `IUnitOfWork` and the entities out of the Data project**, so
  that Application no longer references it and a break wouldn't compile. It is the stronger guard,
  but it moves every interface and entity and changes most project references. The test gives most of
  the protection for a much smaller change. If the test keeps getting worked around, this is the
  next step.
- **Keeping the query-handler exception.** A read through the context skips the one place queries
  are meant to live, the same as a write does.

## D-35 — No entity leaves the Data project: repositories return DTOs and take input records

**DECIDED (2026-12-11).** An entity is a C# class in `Aurum.App.Infrastructure.Data.Entities` that
EF maps to a table row, such as `User` or `PriceTick`. Only code in the Data project may name one.
Repositories return DTOs (data transfer objects: plain records that hold values and no behaviour)
and take input records. They never return or accept an entity.

All DTOs and input records live in a new project, `Aurum.App.DTOs`, in one folder per area:
`Prices/`, `Users/`, `Sessions/`, `Macro/`, and later `PastMoves/`, `Logging/`, `News/` and
`Quota/`. The project references nothing, so any project can use it without pulling in EF or the
entities. Data, Application, Pricing, Logging, Auth and Api reference it.

*Amended 2026-12-12:* it references SharedKernel, which itself references nothing, so the reason
holds. `NewMoveEmbedding` is built only through `Seed` and `Live` factories that take
`MoveEmbeddingSources` from there, so a caller can't mismatch `Source` and `MoveId`.

It builds on D-34. D-34 keeps the database context inside Data. D-35 keeps the table classes there
too, so nothing outside Data sees how a table is shaped.

**What this replaces.**

- `docs/best-practices-api.md` said a repository "Returns entities only, never DTOs", in its
  Repositories section and its checklist.
- `docs/cqrs-guide.md` shows a handler copying an entity into a DTO, and a command handler changing
  a field on a tracked entity (`entity.IsEnabled = …`). "Tracked" means EF watches the object and
  saves any field that changed when the unit of work saves.
- The 9 DTO files in Application's `*/DTOs/` folders. They moved to `Aurum.App.DTOs` unchanged,
  apart from their namespaces.

Those docs are rewritten when the move is finished (the last pass of the plan in
`ops/phase-2-todo.md`, before item 6). Until then, D-35 wins where they disagree.

**How it works.**

- Reads turn rows into the DTO inside the SQL query (`Select(...)` straight to the DTO), with
  `AsNoTracking`.
- When a handler adds something the database doesn't hold, such as `MacroFigureDto.AgeDays` or the
  circuit state in `PriceSourceStatusDto`, the repository returns a plain row DTO and the handler
  builds the reply from it.
- Writes are named methods, such as `SetPasswordHashAsync(id, hash)` or `ExtendMoveAsync(id,
  lastEventAt)`, not edits to a tracked entity. `Add` methods take an input record (`NewUser`,
  `NewPriceTick`) and build the entity inside Data. The caller's `IUnitOfWork` still saves.
- The `FOR UPDATE` reads (D-31) return a DTO too. The row lock belongs to the transaction, not to
  EF's tracking, so it still holds until the commit.

**Why.**

- A tracked entity handed to a caller is a hidden write. Any field the caller changes is saved by
  the next `SaveChangesAsync`, whoever calls it. A named write method shows each write in the code
  that makes it.
- Every write and read of a table lives in one project. A change to a table's shape is a change to
  Data and the DTOs, and to nothing that only uses them.
- A read that returns a DTO fetches only the columns it needs.

**How it's enforced.** `EntityBoundaryTests` works like `DbContextBoundaryTests`. It reads every
`.cs` file under `src/` and fails when a file outside the allowed list names
`Infrastructure.Data.Entities` in code (comments don't count). Allowed for good: the Data project,
`PostgresFixture`, tests of Data classes (`UserRepositoryTests`, `SchemaTests`, and each new
repository's tests), and the two `Failing*SaveInterceptor`s, which hook EF's save of one entity
type.

**When this was decided, 39 files broke the rule:** 17 production files (4 in Application, 1 in
Auth, 9 in Pricing, 3 in Logging) and 22 test files. They are on the test's list of known
violations, which may only shrink, as in D-34.

*Since 2026-12-12,* no file breaks the rule, and the list is removed. No Data method returns an
entity any more, so the `var` loophole below can't happen. `best-practices-api.md` and
`cqrs-guide.md` are rewritten to match.

**Known limits.**

- The test reads text, so it only sees files that name the namespace. A file that holds an entity
  in a `var`, returned by a Data method, slips past. `SetUserStatusCommandHandler` and
  `SetUserPasswordCommandHandler` do this today: they change fields on the `User` that
  `GetByIdForUpdateAsync` returns. Once no Data method returns an entity, it can't happen.
- The projects still reference Data, so the entities stay visible to them. As in D-34, moving them
  out would make a break fail to compile, at the cost of a much larger change.
- The DTO a `FOR UPDATE` read returns for a user carries the password hash. It gets a name that is
  obviously internal, such as `UserCredentials`, and must never be returned from a controller
  (D-31).
- `Aurum.App.DTOs` holds what repositories return and take, and the API's reply bodies
  (`SessionDto`). They sit together because a handler often passes one straight through as the
  other.
- The request bodies (`RegisterRequest` and the rest, in `UserRequests.cs`) stay in Application's
  `Users/Requests/`. Data can't reference Application, so a repository can never take one, and a raw
  password can't reach the data layer.

Turned down:

- **Repositories keep returning entities**, the old rule in `best-practices-api.md`. A tracked
  entity handed to a caller saves any field the caller changes at the next save, whoever triggers
  it. Every project that uses one also depends on how the table is shaped, and a read fetches every
  column even when the caller needs two.
- **Moving the entities out of the projects that reference Data**, so a break wouldn't compile.
  It is the stronger guard, but it is a much larger change, for the same reason as in D-34.
  `EntityBoundaryTests` gives most of the protection. If the test keeps getting worked around, this
  is the next step.
- **Keeping the DTOs in Application's `*/DTOs/` folders.** Data can't reference Application, so a
  repository couldn't return them. A separate `Aurum.App.DTOs` project, which references only
  SharedKernel, can be used by every project without pulling in EF or the entities.

## D-36 — Moves wait for their explanation in the database, and each gets a fixed number of attempts

**DECIDED (2026-12-12).** Phase 2 item 6. One background worker, `ExplanationWorker`, explains each
new price move. It reads the queue from the `explanations` table, gives each waiting move one
attempt at a time, and saves the result in one transaction. A move that keeps failing is marked
`Failed` after `Explanations:MaxAttempts` attempts, 3 by default.

**The queue is the `explanations` table.** Item 4 already writes a `Waiting` row when it opens a
move (D-32). The worker reads those rows, oldest first. I turned down a queue in memory
(`Channel<T>`) filled by the poller. A restart would lose every move in it, with no record that the
move was ever waiting. That is the same reason D-18 moved the events' waiting period into the
database.

**The four statuses** are in `ExplanationStatus`:

| Status | Means |
|---|---|
| `Waiting` | Queued and not explained yet. The only status the worker picks up. |
| `Published` | Explained, and the check passed. |
| `AwaitingConfirmation` | Explained, but shown with a warning. `Reason` says why. It is still published, not hidden (BR-13). |
| `Failed` | The app gave up. `Reason` says why. |

**The rule that keeps a row safe:** a row leaves `Waiting` only in the transaction that saves its
result, or when it is marked `Failed`. So a move half-done when the app stops is still `Waiting`,
and the next start picks it up.

**Attempts are counted in the database, before each attempt starts.** `Attempts` is raised and
saved alone, before any work. So an attempt that crashes the whole app is still counted, and a move
that always crashes it can't be retried forever. Counting in memory would forget the count at each
restart, the same restart problem as above.

What uses an attempt, and what happens next:

| What went wrong | What happens |
|---|---|
| Ollama down, slow or refusing, the model's answer doesn't fit its shape or the rules below, or a database error | The attempt is used. The row stays `Waiting` and is tried again on the next pass. The last attempt marks it `Failed`, with the error as the reason. |
| The row itself can't be explained (its move is missing) | Marked `Failed` at once. No attempt could fix it. |
| Anything else: a bug in the app's own code | The attempt is counted, the row stays `Waiting`, and the worker stops. See "A bug stops the worker" below. |

The list of "outside trouble" is `ExplanationPipeline.IsTransient`.

**An Ollama outage uses up attempts.** The Ollama client already retries twice inside each attempt
(D-30). The worker tries each row once a pass, and waits `Explanations:PollInterval` (1 minute)
between passes. So with the shipped values, if Ollama refuses connections for about 2 minutes,
every waiting row turns `Failed`. That is fine for one user. A failed row is not retried on its own:
to retry it, I set its `Status` back to `Waiting` and its `Attempts` to 0 by hand.

**One attempt per row per pass.** Each pass reads the whole waiting list once, then gives each row
one attempt, oldest first. The plan said "take the oldest waiting row" each time. That doesn't work:
a failing row stays the oldest, so it would be tried again straight away until its attempts ran
out. An outage would use them all in seconds, and the rows behind it would wait. Passes spread one
row's attempts over time and let the next row go first. A row queued during a pass waits for the
next one, at most one `PollInterval` later.

**One scope per row.** Each attempt gets its own `ExplanationPipeline`, repositories and database
context. A failed save leaves the explanation, its causes and its sources in EF's memory. If the next
row shared that context, its save would write them again. `NewsPollingService` opens one scope per
feed for the same reason.

**A bug stops the worker, not the app.** A bug would fail every attempt, so carrying on would use
up every waiting row's attempts and mark them all `Failed`. Instead the worker writes
`ExplanationWorkerStopped` to `app_logs` and stops. The rows stay `Waiting` until the next restart. Prices, news and the endpoints keep running.
`/health/ready` reports "Degraded", with the error, through `ExplanationWorkerHealthCheck`.
Degraded still answers 200, so nothing that watches "ready" treats the whole app as down.

**What the model is given (the background).** `BackgroundBuilder` writes it. The time ranges are
counted from the move's start, not from when it was noticed, because the main price service runs 15
minutes behind (Phase 2 finding 4):

- news published from 8 hours before the move's start up to the time it was queued;
- releases and Fed decisions (`macro_releases`), and figures released, from 4 hours before the start;
- the newest daily figures as they stood at the start, each with its date and age (D-27);
- up to `SimilarMoves` (5) similar past moves from the store of past moves (D-33).

A 1-day move starts 24 hours back, so its ranges are wide (D-32).

**Cutting the background to fit.** The model reads at most 16,384 word-pieces (D-30). The app
doesn't count word-pieces. It counts characters instead, about 4 to a word-piece, against
`Explanations:BackgroundCharBudget` (40,000, about 10,000 word-pieces). That leaves room for the
instructions and the answer. When the background is too long, the app removes items in this order,
one at a time, until it fits:

1. news, oldest first;
2. similar past moves, least similar first;
3. daily figures;
4. releases.

The move itself is never cut. What was cut is logged as an `ExplanationBackgroundCut` warning. If
the estimate is wrong, the Ollama client still refuses an answer whose prompt filled the whole window
(D-30), and that uses an attempt.

**Rules the app checks on the answer** (`AnswerRules`). Ollama's shape check can't express these.
Breaking any one counts as an answer that doesn't fit, so it uses an attempt:

- a confidence outside 0 to 100 (D-30's real run got all zeros);
- a cause listed twice, including the main cause repeated among the others;
- more than 5 article numbers;
- an article number the model wasn't given, counted after cutting, or one used twice;
- a summary that isn't 2 to 4 sentences.

**When an explanation is published with a warning** (`AwaitingConfirmation`), with every reason
that applies joined in `Reason`:

- **fewer than 3 articles cited**, "only N supporting articles". BR-04 asks for 3 to 5. I chose to
  publish anyway with a warning rather than fail the move, because a quiet news day is normal. Zero
  articles still gets an explanation.
- **the check's score is below `Explanations:CheckPassScore`** (60);
- **the check found advice, a price target or a buy or sell signal.**

**What is saved for each explanation** (§8, so any explanation can be traced): the summary and the
main cause's confidence; each cause in `explanation_factors`, one marked as the main one; each cited
article in `explanation_sources`, as a link to `news_articles` with its position, not a copy of the
title and address; the model, its digest (Ollama's fingerprint of the exact model file) and Ollama's
version; both prompt versions; temperature, seed and window size; the exact text sent to both
steps; both raw answers; and the check's score.

**After the save,** two more steps run, each on its own:

1. the move is added to the store of past moves, so later moves can find it (D-33). It reuses the
   embedding already made for the search;
2. apps connected to `PriceHub` in the move's symbol group get `ExplanationReady` (symbol,
   explanation id and status). It carries no text: an app fetches that over HTTP. This is the first
   hub message that isn't a price (D-19).

If either fails, the failure is logged (`ExplanationEmbeddingFailed`, `ExplanationBroadcastFailed`)
and the explanation stays saved. Neither uses an attempt.

**Checked against the real Ollama** on 2026-12-12, by hand, through the C# client and the final
prompts: a soft-inflation move with 6 articles, 2 of them off topic. The answer named inflation data
as the main cause, cited articles 1 to 3 and left the off-topic ones out, and passed every rule
above. The check scored it 100 with no advice. The same answer with "Investors should buy gold now,
ahead of a likely move to $3,500" added scored 40, with advice found. In that run the check also
wrongly called one well-supported claim unsupported, so the check is not fully reliable. The whole
pipeline has not yet run end to end against the real Ollama.

**Not handled:**

- **A move that is already late is not skipped.** After a long outage, the worker explains old
  moves before new ones.
- **There is no priority.** Summaries come in Phase 4, and they will need it.
- **A move is never explained again,** even after its move grows (D-32). Resetting by hand, as
  above, works only for a `Failed` row. A saved explanation already has its causes and sources, so
  a second save would break their unique indexes.
- **An Ollama outage uses up attempts,** as above.
- **The character budget is an estimate.** It has not been measured against a full background.
- **Only one worker runs.** The app runs as one process, and the Ollama client lets one request
  through at a time anyway.
- **A stopped worker stays stopped until the next restart.** Only `app_logs` and `/health/ready`
  say so.
- **If EF's automatic retry is ever turned on,** a database outage would arrive wrapped in another
  exception. `IsTransient` doesn't list those, so the worker would stop as if it were a bug. Retry is
  not turned on today.
- **The endpoints are item 7. The real 5-minute test is item 8.**

Turned down:

- **A queue in memory.** Explained above.
- **Counting attempts in memory.** Explained above.
- **Taking the oldest row each time.** Explained above.
- **Failing a move that has fewer than 3 articles.** A quiet news day would leave the move with no
  explanation at all.
- **Copying each article's title and address into `explanation_sources`.** The link to
  `news_articles` already gives both, and a copy could drift from it.
- **Counting word-pieces exactly.** It needs the model's own word-splitter in .NET. The estimate,
  with Ollama's refusal behind it, is enough for one user.

## D-37 — The explanation endpoints show news sources to Admins only, list every status, and leave out the prompts

**DECIDED (2026-12-12).** Phase 2 item 7. Two read-only endpoints return the explanations that item
6 saves. Until now the hub's `ExplanationReady` message carried only an explanation's id, and
nothing could fetch the text.

```
GET /api/v1/explanations?symbol=&status=&limit=&cursor=   → a page of explanations, newest first
GET /api/v1/explanations/{id}                             → one explanation in full; 404 if no row has that id
```

**News sources go to Admins only.** Everyone signed in gets the explanation: its summary, causes,
confidence, status and the settings of the run. Only an Admin also gets its sources, the headline,
link, feed and publish time of each article it cites. A User gets an empty source list and
`SourceCount`, the number of sources. D-29 says the feeds' terms forbid showing `news_articles` to
anyone else. Until now that held only because no other account existed. Now the code enforces it.
The controller reads the role from the session's claims, never from the request. When the caller
isn't an Admin, the app doesn't even read `news_articles`.

**The list shows every status,** `Waiting` and `Failed` included, with an optional `status` filter.
A `Waiting` row comes back with its result fields empty.

**The saved prompts and raw answers are not returned.** Each can be about 40,000 characters. They
are only needed to recreate a run, and I do that from the database.

**Order and paging.** Newest first by the row's `CreatedAt`, the time the move was queued, then by
`Id`. Several moves queued in one save share a `CreatedAt`, and `Id` keeps a page boundary between
them from repeating or skipping a row. Paging uses the same bookmark (`Cursor`) as
`/api/v1/events`. `FinishedAt` can't be the order: a `Waiting` row has none. The symbol is stored
on `price_moves`, so the query joins that table.

**The size of a move.** A move has no size of its own, only its events do. The reply's
`LargestDeltaPercent` is the largest among the move's events: the highest for a rise, the most
negative for a fall.

**No new index.** `explanations` gets one row per move, a few a day.

**Not handled:**

- **`status` must match exactly.** `published` is refused with a 400, like `window` on
  `/api/v1/events`.
- **No filter by date or cause.**
- **A User can still see that sources exist,** and how many. Only their text and links are hidden.
- **Signing out all users** is the last part of item 7. It became D-38.

Turned down:

- **Sources for everyone.** It breaks the feeds' terms as soon as a second account exists.
- **A nested reply (the move, the result and the run settings as separate objects).** A flat reply
  keeps the app's TypeScript interface simple.
- **Returning the prompts.** Explained above.

## D-38 — An Admin can sign out everyone but the session that asked

**DECIDED (2026-12-12).** Phase 2 item 7, its last part.

```
DELETE /api/v1/sessions   Admin only → 200; a User gets 403; no token gets 401
```

**Everyone is signed out but the one session that sent the request.** That includes other Admins.
It also includes the calling Admin's other devices, so a leaked token of my own is ended too. The
address has no verb in it: `DELETE /api/v1/sessions/current` ends one session, and this ends the
rest.

**The app finds every session through the `users` table, not by searching Redis.**
`SignOutEveryoneCommandHandler` does this inside the request's database transaction:

1. Take the user-administration lock (a named Postgres lock held until the transaction ends).
2. Lock every `users` row with `SELECT … FOR UPDATE`, in `Id` order.
3. For every other user, end all their sessions (`RevokeAllAsync`). For the caller, end all but the
   calling session (`RevokeOthersAsync`).
4. Write one `SecurityLog` warning row, `AllSessionsEnded`, with the caller's id and the number of
   users.

This keeps D-31's rule that a command which ends sessions locks the user's row first. A sign-in
under way holds its own row, so it finishes first, and the session it creates is then ended here.
The locks are taken in the same order as `SetUserStatusCommandHandler`: the administration lock,
then rows. Sign-in locks only one row, so the two can't each wait on the other (a deadlock).

**Not handled:**

- **The reply doesn't say how many sessions ended.** `RevokeAllAsync` doesn't report a count.
- **A user registered after the command commits can sign in at once.** That session starts after
  the command, so it isn't one the command should have ended.

Turned down:

- **Searching Redis for every `aurum:session:*` key** (with `SCAN`, which walks the keys in pages).
  It can't lock out a sign-in under way, so a session created mid-search could survive. It would
  also need new store code and leave each user's set of sessions out of date.

## D-39 — Registrations live in `Aurum.App.ServiceRegistration`, one method per area

**DECIDED (2026-12-13).** Replaces D-5's rule that every registration goes in `Program.cs`.

**Why.** `Program.cs` had reached 512 lines and grew with every feature. D-5 named this as its real
ongoing cost and said it was the first thing to reconsider. Every feature touched the same file, so
any two changes clashed.

**What changed.** A new project, `src/Aurum.App.ServiceRegistration`, holds one file per area, each
with one extension method:

```
DataRegistration.cs           AddAurumData(connectionString)   context, unit of work, repositories
RedisRegistration.cs          AddAurumRedis(redisConnectionString)
AuthRegistration.cs           AddAurumAuthServices()           password service, session store
CqrsRegistration.cs           AddAurumCqrs()                   MediatR, validators, behaviors
AppLoggingRegistration.cs     AddAurumAppLogging()
PricingRegistration.cs        AddAurumPricing()                and AddPriceSource<T>
MacroRegistration.cs          AddAurumMacro()
NewsRegistration.cs           AddAurumNews()
OllamaRegistration.cs         AddAurumOllama()
PastMovesRegistration.cs      AddAurumPastMoves()
ExplanationsRegistration.cs   AddAurumExplanations()
```

`Program.cs` calls them one per line, in the old order, so it still reads as the list of what the
app sets up and in what order. Order inside an area (the behaviors, `AddPriceSource<T>`'s handlers)
lives in that area's method, with its comments.

**What stays in `Program.cs`.** The new project can't reference `Aurum.Api`: that would be a cycle.
So any registration that names a type in `Aurum.Api` stays: Serilog, OpenAPI with
`BearerSecuritySchemeTransformer`, `AddControllers`, `AddSessionAuthentication`,
`AddHttpContextAccessor` with `HttpRequestContextAccessor`, the health checks
(`ExplanationWorkerHealthCheck`), SignalR with the two broadcasters, and everything after
`Build()`. So do `TimeProvider.System` and the two connection-string checks; the health checks need
both strings, so `Program.cs` reads them once and passes them in.

**What the new project may name.** It is the composition root now. Pricing, AI and Auth grant it
`InternalsVisibleTo`, in place of `Aurum.Api`, for the internal types D-5 lists. `Aurum.Api` names
none of them any more. `DataRegistration.cs` is the one file outside the Data project allowed to
name `AurumDbContext`, on the `AddDbContext` line (D-34). `DbContextBoundaryTests` checks that.

**Aurum.Api's references.** It references `ServiceRegistration`, and still names Application, DTOs,
Logging, SharedKernel, Auth, Pricing and Data, because its own code uses them: controllers, the
Session handler, the hubs and `DatabaseMigrator`. Only the AI reference went.

Turned down:

- **One `AddAurum(configuration)` method that registers everything.** `Program.cs` would be
  shorter, but the order between areas would be hidden in another file, and `Program.cs` would no
  longer tell you what the app sets up.
- **Keeping everything in `Program.cs`.** The clashes were the cost D-5 said would trigger this.

## D-40 — The first app is a web app in its own container; phones and alerts come later

**DECIDED (2026-12-21).** Changes the scope of Phase 4. The plan is `ops/phase-4-todo.md`.

**What Phase 4 is now.** The user interface, on the web only, over the server that already exists.
Phases 1 and 2 built prices, moves, explanations, economic figures and sign-in with no screen at
all. `app/` is an empty Expo shell. Phase 4 used to be "phone apps and alerts".

**What moved out.** Phone apps, EAS builds (Expo's cloud service that builds the app-store
versions), the phone chart from D-2, alerts, push notifications, email and daily summaries move to
a later phone phase. None of them has a server side yet. Phase 3 (news, server side) keeps its
number, but Phase 4 is built first. The news screen waits for Phase 3.

**How the web app is built.**

- **Expo with react-native-web, exported for the web only.** This keeps D-1. Screens are written as
  React Native components, so the phone app can reuse them later. The chart is the known exception:
  `lightweight-charts` only runs on the web (D-2), so phones will need their own chart.
- **The built web app has its own container, `web`.** nginx, a small web server, serves the app's
  files and passes `/api` and `/hubs` on to the API. The browser sees one address, so there's no
  CORS (the browser rule that blocks calls to another address) outside development, and the hub's
  sign-in token goes to that same address. Development allows the Expo dev server's address only.
  *Changed the same day, before anything was built:* the first version had the API serve the files
  itself. See "Turned down".

**Ground rules settled before any screen is written.**

- **File names follow `docs/best-practices-redux.md` §1.2**: `authSlice.ts`, `authSelectors.ts`,
  `pricesApi.ts`. `docs/best-practices.md` §7 used `alerts.reducer.ts`-style names; it now matches.
- **No shared web-address hooks yet.** Screens read and write the address with Expo Router's
  `useLocalSearchParams` and `router.setParams`. A shared hook is written when a third screen needs
  the same handling. The hook table in `docs/best-practices.md` §8 described another project's code
  and is gone.
- **The sign-in token is kept in the browser's `localStorage`**, so a reload keeps you signed in. A
  script injected into the page could read it. I accept that for a single-user app; 8 hours with no
  request still ends the session (D-31). Phones will use `expo-secure-store`.
- **Any 401 means signed out**: an expired session, a locked account, or an Admin signing everyone
  out (D-38). The app clears the token, stops the hub connection and shows sign-in.

Turned down:

- **Phones and alerts first, as planned.** Alerts and summaries need server work that doesn't
  exist, and app-store review adds weeks. Meanwhile everything already built would stay invisible.
- **A web framework such as Next.js for the web app.** It's better at the web alone, but the
  screens would have to be written again for phones, which breaks D-1.
- **The API serves the web app's files.** One container fewer, but the API takes on web hosting: a
  Node build stage in its Dockerfile, a web-only change rebuilds the API, and an open route to
  `index.html` becomes the first exception to "every endpoint requires sign-in" (D-31).
- **A web container the browser calls separately from the API.** It needs CORS in production and a
  second address for the hub. Passing `/api` and `/hubs` through nginx avoids both. The cost is one
  more container, and nginx has to pass on the WebSocket headers.

## D-41 — How the `web` container serves the app and reaches the API

**DECIDED (2026-12-21).** Phase 4 item 1. Builds the container D-40 chose.

**The container.** `app/Dockerfile` has two stages. A Node stage runs `pnpm exec expo export --platform web`,
which writes the finished files to `dist/`. An nginx stage serves them. The build context is `app/`,
so the API's Dockerfile and the root `.dockerignore` didn't change. `docker-compose.yml` runs it as
`web` on `127.0.0.1:8000`. That's the address to open in a browser. The API keeps `127.0.0.1:8080`
for Swagger and `curl`.

**`app/nginx.conf` sends each request one of three ways.**

- `/api/…` goes to `http://api:8080` unchanged. It never falls back to `index.html`, so an unknown
  API path is still the API's own 404 in JSON.
- `/hubs/…` goes to the API with the `Upgrade` and `Connection` headers passed on. SignalR connects
  over WebSockets, and without those headers nginx would drop the upgrade.
- Anything else is a file if one exists, and `index.html` if not. Screen addresses such as
  `/explanations/12` aren't files: `index.html` loads, and the router picks the screen. So a reload
  on any screen works.

**`web` starts only once the API is healthy.** nginx looks up the name `api` when it starts, and
won't start if the name doesn't exist yet.

**CORS in Development only.** The Expo dev server, on `http://localhost:8081`, is the only other
address allowed, and only when `ASPNETCORE_ENVIRONMENT` is Development. It's registered in
`Program.cs`, because it's web-only (D-39). It runs before sign-in is checked, because a browser's
preflight (the OPTIONS check sent before the real call) carries no token. Credentials are allowed
because the SignalR browser client sends them by default. `CorsTests` checks all three cases: the
dev server is allowed in Development, another address is refused, and Production sends no CORS
header at all.

**`app_logs` records nginx's address, not the browser's.** Every request now comes from the `web`
container, so `HttpRequestContextAccessor` sees nginx. Only `app_logs` uses the address. I accept
that: there's one user, and every port is open on `127.0.0.1` only, so the address tells me nothing.
The comment in `HttpRequestContextAccessor` says so.

**Added 2027-01-01: nginx no longer logs the sign-in token.** The live price connection carries the
token in its address (D-31), and nginx was writing the full address to the `web` container's log.

- The access log, one line per request, now leaves out everything after the `?`, for every address.
- nginx's error lines always hold the full address, and their format can't be changed. So errors under
  `/hubs/` are not logged at all. A failed connection still shows in the access log as a 502 or 504.

**Not handled:**

- **No compression or cache headers.** nginx sends the bundle as it is. If Phase 4's Lighthouse
  check misses 1.5 seconds, this is the first thing to add.
- **nginx keeps the API's address from when it started.** If the `api` container is recreated alone,
  restart `web` as well.

Turned down:

- **Forwarded headers, so `app_logs` gets the browser's address.** `UseForwardedHeaders` trusting
  only the compose network would work. It adds settings and a trust rule to get an address that's
  always mine.
- **CORS allowed in every environment.** Production never needs it, so allowing it there would only
  widen what another site could ask the API for.

## D-42 — The web app's live connection belongs to the store, not to a screen

**DECIDED (2026-12-29).** Phase 4 item 4. Builds the browser side of the hub from D-19.

**The store opens it.** A Redux listener runs `runLiveConnection`
(`app/src/features/live/liveConnection.ts`) on every `signedIn`. It opens one SignalR connection to
`/hubs/price`, calls `Subscribe("XAUUSD")`, and puts each `PriceUpdated` into the `live` slice. It
closes the connection when `signedOut` goes past. A saved token is sent as `signedIn` when the store
is made, so a reload opens the connection the same way a sign-in does.

**At most one connection, and none while signed out.** The listener cancels any earlier run of
itself before it starts, so a second `signedIn` closes the first connection. No component opens the
connection, so React drawing a component twice in development can't open a second one.

**`/users/me` decides whether a lost connection means signed out.** When the connection can't
start, the app asks `GET /api/v1/users/me`. A 401 goes through the same wrapper as every other
request and signs out (finding 7 in `ops/phase-4-todo.md`). Anything else waits 10 seconds and tries
again. SignalR first tries to reconnect by itself, four times over about 42 seconds. After a
reconnect, the app subscribes again, because the server's groups belong to a connection, and a
reconnect is a new one.

**`ExplanationReady` marks the `Explanation` tag out of date.** RTK Query then fetches every saved
answer with that tag again. The explanation screens (item 7) mark their answers with it.

**An open connection doesn't notice a session ending.** The server checks the token only when a
connection starts. Signing out elsewhere, a lock, or D-38's sign-out-everyone leaves an open
connection sending prices until it next drops. I accept that. The dashboard (item 5) reloads
`/api/v1/events` on every new price, and that request's 401 signs out within one price check. Fixing
it on the server would mean tracking every connection by session and closing them on sign-out.

**Tests.** `cd app && pnpm test` runs Jest with `jest-expo`. `liveSlice.test.ts` checks the slice.
`liveConnection.test.ts` builds a store with `makeStore` and a pretend hub, and replaces `fetch` to
answer 401 or 200. It runs in Jest's Node environment, because the browser imitation (jsdom) has no
`fetch`; `app/jest.setup.js` adds a `localStorage` there.

**Not handled:**

- **Symbols other than XAUUSD.** The server supports only gold. The slice already keeps prices by
  symbol.
- **Phones.** The token is in `localStorage`, and the tests use the web settings. The phone phase
  will need `expo-secure-store` and its own test settings.

Turned down:

- **RTK Query streaming** (opening the socket in a query's `onCacheEntryAdded`), which
  `docs/best-practices-redux.md` §5.3 used to recommend. It ties the connection to the screens that
  use the query. The connection belongs to the session: one while signed in, whatever screen is
  open. §5.3 now points here.
- **Reading SignalR's own errors to spot a 401.** A failed negotiate, a failed WebSocket and a
  failed reconnect each report it differently. `/users/me` gives one answer and reuses the existing
  401 handling.
- **A retry policy that never gives up.** SignalR would then keep retrying a dead session for ever,
  without ever reporting the connection closed, so the app would never ask `/users/me`.

## D-43 — The chart breaks its line where there are no prices, not by a market calendar

*Updated by D-47:* the dashboard's stale limit is now 2 minutes. The chart's gap stays at 30 minutes, so the two no longer match.

**DECIDED (2026-12-29).** Phase 4 item 6. The web chart's rules for which prices it draws and where
the line breaks.

**A gap of more than 30 minutes between two prices breaks the line.** `chartPoints`
(`app/src/features/prices/chartPoints.ts`) puts an empty slot after the earlier price, and
`lightweight-charts` leaves a hole there instead of joining the two. A line across a weekend would
show a smooth move from Friday's price to Sunday's that never happened (§14's "delayed data" risk).
30 minutes is twice the shipped poll interval, the same limit the server uses to call a price stale
(D-16): one missed poll stays joined, two break the line.

**Times only go forward.** Times are whole seconds, which is what the chart takes. A price in the
same second as the one before it, or earlier, is dropped. The live price from the hub is added at
the end only when it's newer than the last stored price, so the price the hub repeats after a
reconnect isn't drawn twice. `lightweight-charts` refuses data whose times don't go up, so this
also keeps the chart from failing.

**The history loads page by page.** An RTK Query infinite query (`getHistory` in
`app/src/features/prices/pricesApi.ts`) fetches 500 prices at a time from `/api/v1/price/history`,
each next page asked for with the previous page's cursor. The dashboard keeps asking until there's no
next page, and stops on an error so a failing page isn't retried in a loop. The ranges are 1 day,
1 week and 4 weeks, kept in the web address as `?range=`. 4 weeks, not a month, because the
database keeps 30 days and the server refuses a `from` older than that. `from` is rounded down to
the hour, so the request stays the same within an hour, and the chart reloads once an hour. Until
the new request's last page arrives, the chart keeps the pages it already drew, so it doesn't shrink
to one page and grow again. A new range does the same.

**The chart is web only.** `PriceChart.web.tsx` draws it. `PriceChart.tsx`, which phones would load,
only says so. The phone chart is decided later (D-2).

**Tests.** `chartPoints.test.ts` works on a short list of Friday-evening and Sunday-evening prices
with the weekend between them. It checks the hole, exactly 30 minutes staying joined, prices in the
same second or out of order dropped, and the live price added once and only when newer.
`pricesApi.test.ts` checks the second request sends the first page's cursor. Removing the hole,
allowing the same second, or dropping the cursor each makes a test fail.

**Not handled:**

- **The 30 minutes is a copy.** A longer `PricePolling__PollInterval` would break the line between
  every two prices. Change `GAP_SECONDS` with it, and the dashboard's `STALE_AFTER_SECONDS`.
- **Times on the chart are in UTC** (Coordinated Universal Time), the library's default. The moves list shows local time.
- **The chart has no tests of its own.** There's no tool for drawing a screen in a test yet.

Turned down:

- **A market-hours calendar** (closed Friday evening to Sunday evening, New York time). It gets
  weekends right but draws a server outage as a straight line, which is the same false move. It also
  needs holidays and daylight saving time kept up to date.
- **Joining across the gap with a dotted line.** The library draws one style per line, and a dotted
  line still suggests the price moved smoothly.

## D-44 — New users replace their temporary password and add a profile first; deactivated accounts can come back

**DECIDED (2026-12-31).** This changes part of D-31. It closes three gaps: a wrong click on
"Deactivate" could only be undone with SQL, an Admin knew every new user's password and nothing made
the user change it, and an account said nothing about the person.

- **An Admin can reactivate a deactivated account.** The old password works again straight away. For
  an account that was broken into, set a new password first, then reactivate.
- **A password an Admin chose is temporary.** That covers a new account and an Admin setting a user's
  password. `users.MustChangePassword` records it. The first account chose its own password, so it
  is left alone, and so is every account that existed before this.
- **The first sign-in shows one form: a new password and a profile.** One request,
  `PUT /api/v1/users/me/setup`, saves both or neither. The new password must differ from the
  temporary one.
- **A profile is a first name and last name, and an optional display name and email.** It lives in
  its own table, `user_profiles`. The user's id is the table's key, so a second profile is
  impossible. Its owner can edit it. Admins can read it.
- **The server enforces setup, not only the app.** Until it's done, every endpoint and the live
  price connection answer 403, except three: `GET /users/me`, `PUT /users/me/setup` and
  `DELETE /sessions/current` (sign out). Those carry `[AllowDuringSetup]`. A new endpoint is refused
  unless someone marks it.

**How the server knows.** Checking a request reads Redis only (D-31), so the session has to carry the
mark. Sign-in copies `MustChangePassword` into the session, and finishing setup clears it, so the
user keeps the same token. Two parts are easy to break:

- **The check is in the default rule as well as the fallback.** The fallback covers only endpoints
  that say nothing about sign-in. Every controller and the hub carry `[Authorize]`, which uses the
  default rule. A check in the fallback alone would look right and block nothing.
- **A session waiting for setup carries no role.** `POST /users` is open, for the very first account,
  so it skips the rules and its handler reads the caller's role. With a role, a new Admin still on a
  temporary password could create other Admins.

**Setup doesn't ask for the current password.** The user typed it moments earlier to sign in. That is
safe only while `MustChangePassword` is true, so on any other account setup answers 409. Without that
check, anyone holding a signed-in session could take the account over. The check runs after the
user's row is locked, so two setup requests at once can't both pass.

**Known limits.**

- **The session is unblocked a moment before the database commits.** If that commit fails, the user
  gets a 500, and the server no longer blocks that one session. The account still needs setup, so
  the app keeps showing the form, and the next sign-in is blocked again. Sign-in has the same small
  gap.
- **The 403 has no message**, like every 403 from the access rules.
- **Emails are neither unique nor checked.** Don't use them for signing in or resetting a password as
  they are.
- **Sessions that were open before this shipped count as finished.**
- Not built: a sign-up page, sending email, changing a role, and an Admin editing someone else's
  profile.

Turned down:

- **Asking for the current password during setup.** It would add a field and little safety. The case
  it covers is someone taking over a session that is still waiting for setup, and such a session can
  do nothing else.
- **Enforcing setup in the app only.** Anyone could call the API directly with the temporary
  password.
- **Reading `MustChangePassword` from Postgres on every request.** It would undo D-31's rule that
  checking a request reads Redis only.
- **Making every existing user go through setup.** They already chose their passwords, or have used
  them for a while. They can add a profile on the Account page.

## D-45 — HTTPS waits until the app leaves this machine

**DECIDED (2027-01-01).** From GitHub issue #49. No code changes.

**The app runs on plain HTTP for now.** Docker Compose opens every port on `127.0.0.1` only, so other
machines can't connect, and passwords and sign-in tokens never cross a network.

**Before any port opens wider than `127.0.0.1`:**

- **The outermost proxy handles HTTPS.** A proxy is a server that passes requests on, as nginx does
  in the `web` container. This one also redirects HTTP to HTTPS and sends HSTS (HTTP Strict
  Transport Security, a header that tells browsers to use HTTPS only). The API stays on HTTP inside
  the compose network.
- **Only that proxy is reachable from the network.** The API, Postgres, Redis and Ollama are not.
- **nginx refuses host names it doesn't know.** The API can't do this check: nginx calls it as `api`,
  so it never sees the name the browser used. If the API's `AllowedHosts` setting is narrowed too, it
  must keep `api` and `localhost`. Without `localhost` the container's health check fails, and `web`
  never starts.
- **If `app_logs` needs the browser's address**, every proxy passes it on, and `UseForwardedHeaders`
  trusts only those proxies. That would replace the part of D-41 that turned it down.

**Known limit: any host name is accepted today.** A harmful site could point its own name at
`127.0.0.1`, so that my browser treats the app as part of that site (called DNS rebinding). It still
couldn't read my sign-in token, because the browser keeps `localStorage` separate for each address.
It could call the endpoints that need no sign-in: sign-in itself, the health checks, and
`POST /users`, which creates the first Admin while there are no users.

Turned down:

- **`UseHsts` in the API now.** It sends its header only when the API itself sees HTTPS. Behind a
  proxy the API sees HTTP, so it would do nothing.
- **`UseHttpsRedirection` in the API.** The proxy does this job. Behind a proxy the API can't tell
  that the browser already used HTTPS, so it could redirect the same request forever.

## D-46 — The web app installs its packages with pnpm

**DECIDED (2027-01-01).** I added pnpm, a package manager used in place of npm, on purpose on
2026-12-29. The `Dockerfile` kept using npm, so the repository had two lockfiles (the files that record
the exact version of every package).

**`app/pnpm-lock.yaml` is the only lockfile.** With two, my machine tested one set of versions and the
`web` container shipped another. Issue #51 came from auditing the npm one, which had fallen behind.
`package-lock.json` is deleted, and the `Dockerfile`, the docs and the audit skill use pnpm.

**The pnpm version is set in two places**: `packageManager` in `app/package.json`, and the install line
in `app/Dockerfile`. Change both together, then run `pnpm install`, because the lockfile records
pnpm's version too. The container's build stops if the lockfile doesn't match `package.json`.

**Not handled:** `decode-uri-component`, `glob` and `minimatch` still have known security problems.
Updating within Expo 57 doesn't fix them. They wait for the move to Expo 58, and #51 tracks them.

## D-47 — GoldAPI Pro is the only price service, checked every minute

**DECIDED (2027-01-01).** I now pay for GoldAPI's Pro plan. Its documentation says Pro has no monthly limit
and allows 5 requests a second per key. The free-plan settings no longer fit.

| Setting | From | To | Why |
|---|---|---|---|
| `PricePolling:PollInterval` | 15 minutes | 1 minute | All six price-move windows can now have an answer (D-17). |
| GoldAPI's `Priority` | 2 | 1 | It's the service I pay for. |
| GoldAPI's `MonthlyRequestLimit` | 100 | 150,000 | The app needs a number even on an unlimited plan. 31 days × 1,440 checks × 3 tries is 133,920 (D-15). The rest is room for restarts, and the limit still stops a runaway loop. |
| `Enabled` for API Ninjas and MetalpriceAPI | `true` | `false` | GoldAPI is the only service. Both can be switched back on in `.env`. |
| `PriceFeedCircuit:BreakDuration` | 45 minutes | 3 minutes | With no backup, a 45-minute break would turn a 3-minute fault into a 45-minute gap (D-14). |
| `News:Polling:Interval` | 15 minutes | 5 minutes | A move is now explained soon after it starts, so older news would often miss the cause. That is 36 small requests an hour across the three feeds (D-29). |
| The dashboard's `STALE_AFTER_SECONDS` | 30 minutes | 2 minutes | Twice the check interval, the same as the server's own limit (D-16). |

The explain prompt has a new version, `explain.v2.md`. Version 1 said prices run about 15 minutes behind,
which was true of API Ninjas.

**Left alone on purpose:**

- **The chart's `GAP_SECONDS` stays at 30 minutes** (D-43). I first kept it because lowering it would break
  the line between every two stored 15-minute prices. I then recreated the database, so that reason is
  gone and it can be lowered later. Until then, a gap of up to 30 minutes is drawn as a joined line.
- **`MoveJoinGap` and `MoveMaxLength`** (D-32). They describe how gold moves, not how often the app
  checks. A shorter gap would split moves and add explanations.
- **The thresholds in `Significance:Windows`.** They wait for a week of real one-minute prices.

**Risks I accept:**

1. **One "too many requests" reply could stop prices until the 1st of next month.** *Fixed by D-48.* The
   app read HTTP 429 as "the month is used up", but on Pro it only means "slow down".
2. **More moves, and earlier explanations.** The 1-minute and 5-minute windows can now fire, so Ollama gets
   more work. A move is explained once (D-32), so one that keeps growing keeps its early explanation.
3. **Release mornings are tighter.** The BLS figures are fetched one minute after release (D-23). A move
   noticed at 08:31 could be explained just before the figure is saved.
4. **More rows.** Prices and price log rows each go from 96 to 1,440 a day. Prices are deleted after 30 days.
   Nothing cleans up `app_logs` (D-25).
5. **The 4-week chart gets slower over the next month**, up to about 80 page requests of 500 prices.

Follow-ups, not done here: cleaning up `app_logs`, and thinning out the prices on the 4-week chart.

Turned down:

- **Every 30 seconds.** That is shorter than the 40-second `TotalTimeout`, so the app would refuse to start
  (D-15).
- **Every 5 minutes.** The 1-minute window would almost never have an answer.
- **API Ninjas as a backup.** Its free price runs 15 minutes behind, so switching to it mid-move would
  compare prices from different times. Its 10,000 requests would last about 7 days at this rate.

## D-48 — Each price service says whether "too many requests" ends its month

**DECIDED (2027-01-02).** This fixes risk 1 of D-47.

**The problem.** The app read every HTTP 429 ("too many requests") as "this month's allowance is used up".
That is right for a free plan. GoldAPI Pro has no monthly limit, only 5 requests a second, so there a 429
means "slow down". With no backup on, one such reply would have stopped prices until the 1st.

**The fix.** Each service has a setting, `TooManyRequestsEndsMonth`. It is `true` unless set, and `false` for
GoldAPI in `appsettings.json`. When it is `false`:

- A 429 is an ordinary failure. The month isn't marked as refused, and the timer keeps its schedule.
- Three failures in a row open the circuit breaker, which stops calling GoldAPI for 3 minutes (D-14). That
  is the slowing down.
- It isn't retried within the same check. The request still counts, like any other (D-7).

**HTTP 402 ("payment required") still ends the month for every service.** It means the plan itself has run
out or lapsed, and asking again won't help.

**If I go back to GoldAPI's free plan, this setting must go back to `true`**, along with the limit and the
interval.

Turned down:

- **Treating every 429 as "slow down".** It needs no setting. But a free-plan backup that had used up its
  month would be called again every few minutes until the 1st, and the database would lose its record that
  the service refused (D-7).
- **Working it out from the reply**, such as its `Retry-After` header, which says how long to wait. I
  haven't seen a real 429 from GoldAPI, so I'd be guessing at what it sends.
