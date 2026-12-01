# Aurum

Aurum tracks the price of gold. It asks outside price services for the current price on a regular
schedule, stores every answer, and will later show those prices in an app.

**Where things stand: Phase 1, the server side, is finished.** All eleven items (0 to 10) in
`ops/phase-1-todo.md` are done, and so is its "done when" list, apart from one box in item 7 left
open on purpose (see the top of that file). Phase 2 has started. It adds an
explanation for each big price move, written by an AI model running on my own machine. The plan is
in `ops/phase-2-todo.md`. So far the model is chosen (item 0), and the app can fetch economic
figures such as consumer prices, the jobs report and Treasury yields from FRED, the St. Louis Fed's
free data service (item 1). FRED also carries the figures the Bureau of Labor Statistics
(BLS) publishes, as they were first published. It also carries the daily Treasury yields, so the app
has no client for the Treasury (D-22).
But FRED posts a new CPI (consumer price index) figure 40 minutes or more after BLS releases it at
08:30 New York time. That is too late to explain the price move it causes. So on release morning
the app reads the newest month straight from BLS, and FRED's copy replaces it later (D-23).
`MacroPollingService` fetches FRED's figures every six hours and `FredImporter` saves them. An empty
series loads its past figures back to 2006 in one request. Each pass also adds the coming CPI, jobs
and PCE (personal consumption expenditures, a second inflation measure) release dates to a calendar
table, `macro_releases`. The service wakes a minute after each CPI or jobs release to save BLS's new
month, and an hour after every release to read FRED again (D-26). The Fed's rate decisions are
on the calendar too, at 14:00 New York time, from a list of meeting dates I keep by hand. FRED has
no list of meeting days. When the last date passes, the app writes a warning to its log on every
pass until I add more (D-28). `GET /api/v1/macro/snapshot` returns the newest
figure of each series, with how old it is (D-27). `ops/bench/fred_delay.py` measures how late each
provider posts a figure; the jobs report on 2026-12-04 is its next run. Nothing has yet proved that
BLS has the figure at 08:30 sharp.

The app also collects gold news now (item 2). Every 15 minutes `NewsPollingService` reads three
RSS feeds (RSS is the standard format news sites publish headlines in): Investing.com's commodities
feed, FXStreet and CNBC Finance. It keeps only gold-related articles and saves their headline, link,
a short extract and publish time in `news_articles`. The explanations will cite these. The original
plan named Kitco and MarketWatch: Kitco has no feed and its terms ban collecting it, and
MarketWatch's market feeds stopped updating in mid-2025 (D-29). See "Gold news for the explanations"
below.

The app can now talk to the local AI model (item 3). `IOllamaClient` sends one request at a time to
Ollama, the program that runs the model, because the graphics card writes one answer at a time. Every
request for an answer or an embedding names its model, how much text the model may read, and a fixed temperature and seed, so the
same request is answered the same way as far as the card allows. An answer that doesn't fit the
expected shape exactly, or was cut off, is refused. At startup the app checks that each model is
downloaded and loads it, and writes the result to its log; a missing model doesn't stop the app.
Nothing uses the client yet: item 6 will. I checked it by hand against the real Ollama on
2026-11-25: the models load and stay loaded, a missing model is reported without stopping the app,
and a real answer fits its shape (D-30).

The app now needs a sign-in for everything (D-31). Every web address and the live price connection
refuse a request that has no valid token. The only exceptions are signing in, creating the first
account, and the two health checks. Sessions are kept in Redis, a small in-memory store that runs as
its own container. See "Signing in" below.

Aurum is a personal project, used by me alone. If I ever run it in production, the explanations will
come from a paid cloud AI service instead of the local model, most likely Anthropic's Claude (D-6). The app screens for both phases come later, as one batch.

What has been built and checked by hand:

- The database is set up. Prices are stored in a table called `price_ticks`. You read and write it
  like any other table, but behind the scenes a database add-on called TimescaleDB stores each day's
  prices separately. That lets the database delete prices older than 30 days by throwing away whole
  days at once, which is much faster than finding and deleting old rows one by one. This cleanup
  runs on its own; no code in this app does it.
- A request counter keeps track of how many requests the app has sent to each price service this month,
  so it never goes over the free allowance. The count is saved in the database, so it survives a
  restart. I tested that with a real restart, not only in the test suite.
- Starting from a completely empty database, `docker compose up` brings the whole system up, and both
  health-check pages (`/health` and `/health/ready`) answer "OK".
- Real prices have come in from the live GoldAPI account. On 2026-09-07 I compared one against a
  public gold price and they matched.
- All tests pass.

The numbers in brackets, like (D-7), point to entries in the decision log,
`ops/decisions/decisions.md`. Each entry explains a choice I made and what I turned down.

## Contents

- [The three price services](#the-three-price-services)
  - [How much of this I have actually confirmed](#how-much-of-this-i-have-actually-confirmed)
- [What happens when a service fails (item 3, done)](#what-happens-when-a-service-fails-item-3-done)
- [How much the price moved, and which moves are saved (items 5 and 6, done)](#how-much-the-price-moved-and-which-moves-are-saved-items-5-and-6-done)
- [Live prices sent to connected apps (item 7, done)](#live-prices-sent-to-connected-apps-item-7-done)
- [Reading prices over the web (item 8, done)](#reading-prices-over-the-web-item-8-done)
- [Signing in (D-31)](#signing-in-d-31)
- [Gold news for the explanations (Phase 2 item 2, built)](#gold-news-for-the-explanations-phase-2-item-2-built)
- [Decisions that were made without testing](#decisions-that-were-made-without-testing)
- [Where things are](#where-things-are)
- [Running it](#running-it)
- [Tests](#tests)
- [Why the request counter matters](#why-the-request-counter-matters)

## The three price services

I use the free plans of three services instead of paying for one. That gets prices often enough
at no cost, and gives the app somewhere to turn when one service stops answering (D-11).

| Order tried | Service | Free allowance | How long it can cover for the others | Notes |
|---|---|---|---|---|
| 1st | `api-ninjas` | about 10,000 requests a month | it is the main one | one price only; **gold only** |
| 2nd | `goldapi.io` | 100 requests a calendar month | about 1 day | buy price, sell price and a middle price |
| 3rd | `metalprice-api` | about 1,000 requests a month | about 10 days | one price only; the API key goes in the web address; its answer also has an upside-down ounces-per-dollar figure, which the app ignores |

"How long it can cover" assumes the backup works on the first try. A backup that keeps failing and
retrying uses up its allowance up to three times faster.

**Why API Ninjas goes first:** it is the only free plan big enough to let the app check the price every 15
minutes. Every check can take up to three tries, and each try counts against the allowance, so a
31-day month can need about 8,928 requests. GoldAPI's 100 requests would allow one check roughly
every 22 hours. That is too slow for the "how much did the price move" feature (item 5), which would
almost never have two readings close enough together to give an answer.

The downside: API Ninjas gives one price, not separate buy and sell prices. The app only sees buy and sell
prices when GoldAPI is standing in. Those prices can't be compared across services anyway (see the
note under D-1).

**Only the first service has to last the whole month.** The backups are allowed to run out during a
long outage. When they do, the counter notices and stops sending them requests (D-10). So how often
the app checks the price is set by the first service alone. The extra 11,000 or so requests from the
others buy time during an outage, not faster updates.

### How much of this I have actually confirmed

I checked GoldAPI's limit on the account page itself: **100 requests per calendar month, reset at
midnight UTC on the 1st.** If you set a check interval that the first service can't afford for a
whole month, the app refuses to start and tells you the shortest interval that would work. No code
depends on the number 100 (D-8, D-9).

Moving to a paid plan means changing two settings and restarting, but **the new limit only applies
from the next period.** The counter keeps the limit each period started with in that period's
database row, and never rewrites it. Raise GoldAPI to 10,000 on the 10th, and the app still stops
asking GoldAPI after October's 100th request. Lowering a limit has the same catch the other way: the
app keeps spending against the old, higher number until the period ends. To change the current
period too, update its row by hand. For a calendar-month service, `PeriodKey` is the year and month:

```sql
UPDATE api_quota_windows SET "RequestLimit" = 10000
WHERE "SourceCode" = 'goldapi.io' AND "PeriodKey" = '2026-10';
```

> **The other two limits come from each service's published documentation. Nobody has checked them
> on an account page.** That matters most for API Ninjas, because the whole schedule depends on its
> 10,000. If the real limit is lower, or resets on a different day, the app's counter and theirs will
> disagree. You would see it as a row in the counter table that says the app still has requests left but
> also says the service turned it away. Check both account pages before relying on them.

## What happens when a service fails (item 3, done)

The part of the app that checks the price on a schedule no longer picks a service itself. It asks
for "a price", and a separate piece goes down the list:

1. Try the services in the order above, skipping any that are switched off in the settings.
2. Skip any service that has failed several times recently. It gets a rest before the app tries it again.
   This is called a **circuit breaker**, after the electrical kind: it "trips" to stop sending
   requests to something broken.
3. If a service has used up its monthly allowance, move straight to the next one.
4. Return the first price any service gives back.

What changed as a result:

- **Switching a service off in the settings now works.** Before, the setting existed but nothing
  read it.
- **One service running out no longer stops the whole feed.** The app only pauses when *every*
  service has run out, and then only until the *first* one resets. A single failure or a single
  tripped breaker doesn't pause anything, because those clear up in minutes and an allowance can
  take a month to come back.
- **I wrote my own circuit breaker instead of using the one in the Polly library** (D-14). Polly
  (the library that handles the app's retries and timeouts) only sees whether the request went through. A
  service can answer "OK" with a page of nonsense, and the app only finds that out later, when it tries to
  read the price out of it. Polly's breaker would think that service was fine and keep paying for
  requests to it. Mine sits where the nonsense is visible.
- **The breaker's memory is thrown away on restart, on purpose.** The request counter works the
  other way and is kept forever. The difference: a request the app spent is spent no matter what, but "this
  service was failing" is only the app's own recent impression, and a fresh start has none. For people
  looking at the database, the `price_sources` table shows each service's most recent failure and
  why.

Two smaller changes:

- A successful price no longer wipes out the reason for the last failure. Compare the time of the last
  failure with the time of the last success to tell whether the failure is current.
- When a service is skipped because its breaker is tripped, nothing is written, so the original
  failure reason stays visible.

**The latest price is now kept in the app's memory** (D-16). After each check the app saves it in
memory first, then to the database. At startup it reloads the newest saved price, so a restart doesn't
leave it empty. How old the price is gets worked out when it's read, from the time the service says
the price was taken. A price counts as out of date after twice the check interval, which the
`PricePolling:StaleAfter` setting can change. `GET /api/v1/price/live` serves it (item 8).

**Only the settings decide which services are on.** The `price_sources` table used to have an
`IsEnabled` column that nothing read or wrote. Item 8 deleted it (D-20).

## How much the price moved, and which moves are saved (items 5 and 6, done)

**The app works out how far the price moved over six windows**: 1 minute, 5 minutes, 15 minutes,
1 hour, 4 hours and 1 day (D-17). It keeps a day and a half of prices in memory and reloads them from
the database at startup. Each move is worked out from two real prices. If the app doesn't have two
prices spaced right for a window, the answer for that window is "no answer", never 0%. With the
15-minute check interval, the 1-minute and 5-minute windows almost always say "no answer", and that
is correct.

**A move big enough to matter is saved as a price event** (D-18), a row in the `price_events` table.
Each window has its own threshold, the smallest move in percent that counts. For example, a 0.25%
move counts over 5 minutes, but over a day the move has to reach 2%. A move measured across two
different services must be twice as big, because part of it may only be the gap between their
prices. Each row records the threshold set it was judged by and the rule that fired, so an old event
still explains itself after the settings change.

- **Only the 5-minute threshold comes from the requirements** (0.25%, from BR-02). The other five
  are my guesses and need real numbers. They are in the `Significance` section of `appsettings.json`.
- **After an event, that window stays quiet for a while** (one window length by default), so a
  big daily move isn't saved again on every check. The database checks this when it saves the
  event, so a restart can't cause a repeat.
- **`price_events` keeps its rows for good.** Unlike `price_ticks`, nothing deletes them after 30
  days, because the events are the history the later phases build on.
- A big daily move usually means a big hourly move too, so one check can save several events.
  Merging those into one is left for Phase 2.

## Live prices sent to connected apps (item 7, done)

**Apps can now get each new price the moment it arrives** (D-19). The API uses SignalR, a library
that keeps a connection open from the server to the app, so the server can send messages without
being asked. An app connects to `/hubs/price` and calls `Subscribe("XAUUSD")`. From then on it gets a
`PriceUpdated` message after every poll that saves a price.

- **A new subscriber gets the held price and moves straight away**, not at the next poll. Without
  that, an app that connects during an eight-hour gap would see nothing for hours, and "connected"
  would look exactly like "the feed is dead". If the app has no price yet, the message says so with
  `quote: null`.
- **Each message has all six windows.** A window with no answer is `null`, never 0%, the same rule as
  in the database (D-17).
- **The symbol can be typed in any case.** `xauusd` works. An unknown symbol is refused with a
  message listing the ones that are supported.
- **A price is sent only after it's saved**, so an app is never told a price the database lost. If
  sending fails, the app logs it and still saves the events.

What a message looks like with two prices 15 minutes apart (other fields left out):

```json
{ "symbol": "XAUUSD",
  "quote": { "mid": 4010, "sourceCode": "api-ninjas", "isFallback": false, "isStale": false },
  "windows": { "1m": null, "5m": null, "15m": { "deltaPercent": 0.25 }, "1h": null, "4h": null, "1d": null } }
```

**Only a signed-in app can connect.** A browser can't add a header to this kind of connection, so the
app puts its token in the address instead: `/hubs/price?access_token=<token>`. See "Signing in" below.

**Only one copy of the API can serve it.** The list of who is listening lives in the API's memory,
which fits the rule below about running one copy.

## Reading prices over the web (item 8, done)

Four ordinary web addresses read what the app already holds (D-20). **None of them asks a price
service for anything.** Every request to a service uses up part of a monthly allowance, and an app
can reload these pages as often as it likes.

| Address | What it returns |
|---|---|
| `GET /api/v1/price/live?symbol=XAUUSD` | The price held in memory, with its age, whether it is stale, whether a backup supplied it, and which services were tried. Answers 503 ("unavailable") with a reason when the app has no price yet. |
| `GET /api/v1/price/history?symbol=XAUUSD&from=…&to=…` | Saved prices, oldest first, from `from` up to but not including `to`. Leaving out `to` means "now". |
| `GET /api/v1/events?symbol=XAUUSD&window=5m&minPercent=0.3` | Saved price events, newest first. `window` and `minPercent` are optional. `minPercent` is a size, so a 0.4% fall passes 0.3. |
| `GET /api/v1/price/sources` | Every service in the settings, in the order tried, including switched-off ones: its last success and failure, its circuit breaker, and its requests used, limit, remaining and reset time. |

Phase 2 adds one more, for economic figures. Like the four above, it never calls FRED or BLS.

| Address | What it returns |
|---|---|
| `GET /api/v1/macro/snapshot?asOf=…` | The newest saved figure of each series, as it was known at `asOf` (leave it out for now). Each figure has its period, its publish time and its age in days. A figure published after `asOf` is left out, so a past move is never explained with news that came later (D-27). An `asOf` in the future is refused with 400. |

- **Every answer has the same outer shape**: `success`, `data`, `message`, `statusCode`, and
  `errors` for bad input.
- **A `from` older than 30 days is refused with 400 ("bad request")**, naming the limit. The database
  deletes prices after 30 days, so quietly returning a shorter range would mislead.
- **Long lists come in pages.** A page holds 50 rows by default and never more than 500. A larger
  `limit` is cut down, not refused. Each page carries a `nextCursor`, a bookmark to pass back as
  `cursor` for the next page. It is empty on the last page.
- **"Remaining" is 0 once a service has turned the app away**, whatever the count says (see "Why the
  request counter matters" below).
- **`symbol` can be left out**, and then means gold (`XAUUSD`). It can be typed in any case.
- **Every one of them needs a sign-in.** Without a valid token the answer is 401 ("not signed in").
  See "Signing in" below.
- **Dates must be full timestamps**, such as `2026-10-15T00:00:00Z`. A value like `from=yesterday`
  is refused with the web framework's own error format, not the shape above.

## Signing in (D-31)

**Everything needs a sign-in unless it is marked open on purpose.** The app sets this as its
default rule, so a new web address is closed too until someone opens it. Only these are open:

- `POST /api/v1/sessions`, to sign in.
- `POST /api/v1/users`, to create an account, but only while there are no accounts at all.
- `/health` and `/health/ready`.
- In Development only: `/openapi/v1.json`, the machine-readable list of web addresses, and Swagger UI
  at `/swagger`, a web page for trying them out.

### The first run

After `docker compose up --build`, create the first account, sign in, and use the token:

```bash
curl -s -X POST localhost:8080/api/v1/users -H 'Content-Type: application/json' \
     -d '{"userName":"admin","password":"choose-a-long-password"}'
TOKEN=$(curl -s -X POST localhost:8080/api/v1/sessions -H 'Content-Type: application/json' \
     -d '{"userName":"admin","password":"choose-a-long-password"}' | jq -r .data.token)
curl -s localhost:8080/api/v1/price/live -H "Authorization: Bearer $TOKEN"
```

The first account is always an Admin, whatever role the request asks for. After that, only an
Admin can create accounts.

In Swagger UI, press **Authorize** and paste the token. Swagger then sends it with every request.

### How a session works

- **Signing in answers 201 with a `token` and its `expiresAt` time.** Send the token on every
  request as `Authorization: Bearer <token>`.
- **The live price connection also takes the token as `?access_token=<token>`.** Only addresses
  under `/hubs/` accept it this way. A web address is easy to leak, because it ends up in browser
  history and in the logs of anything in between, so every other address takes the header only.
- **The token is 32 random bytes**, written in base64url (letters, digits, `-` and `_`). Redis keeps
  only its SHA-256 hash, a one-way fingerprint of it, so a copy of Redis's contents holds no token
  anyone could use. The key is `aurum:session:{hash}` and holds the user's id and role. A second
  key, `aurum:user-sessions:{userId}`, lists all of one user's sessions, so they can all be ended at
  once.
- **A session ends after 8 hours with no request.** Every request starts the 8 hours again.
  Checking a token costs one Redis read; the database isn't touched.
- **Every failed sign-in gets the same 401 and the same message**: unknown name, wrong password,
  locked account or deactivated account. For an unknown name the app still hashes the password, so
  the reply doesn't come back faster and give away that the name doesn't exist.
- **`DELETE /api/v1/sessions/current` signs out this session only.** Other sessions of the same user
  keep working.
- **Redis keeps nothing on disk, so restarting Redis signs everyone out.** For an app with one user,
  that is fine.

### Accounts

| Address | Who may call it | What it does |
|---|---|---|
| `POST /api/v1/users` with `{userName, password, role?}` | anyone while there are no accounts; then an Admin | Creates an account. The first is always an Admin. An Admin can create another Admin with `role: "Admin"`. 401 if not signed in, 403 if signed in but not an Admin, 409 if the name is taken. |
| `GET /api/v1/users/me` | any signed-in user | Returns the signed-in user. |
| `PUT /api/v1/users/me/password` with `{currentPassword, newPassword}` | any signed-in user | Changes your own password. Your other sessions end; this one stays. 400 if the current password is wrong. |
| `PUT /api/v1/users/{id}/password` with `{newPassword}` | an Admin | Sets a user's password and ends all of that user's sessions. |
| `PUT /api/v1/users/{id}/status` with `{status}` | an Admin | `Active` unlocks and clears the failure count. `Locked` locks with no end time. `Deactivated` is final. Anything but `Active` ends all the user's sessions. 409 for locking or deactivating the only active Admin, and for any change to a deactivated user. |

- **Accounts live in the `users` table** (migration `AddUsers`). A user is either `Admin` or `User`,
  and is `Active`, `Locked` or `Deactivated`. Users are never deleted, only deactivated.
- **Names that differ only in case are the same account.** `Admin` and `admin` can't both exist.
- **A new password must be 12 to 128 characters.**
- **Passwords are stored with ASP.NET's `PasswordHasher`**, which uses PBKDF2: a hash that is slow
  on purpose, so guessing is expensive, and salted, so two equal passwords hash differently.
- **Five failed sign-ins in a row lock the account and end all its sessions.** An Admin's automatic
  lock lifts after 15 minutes. A normal user stays locked until an Admin unlocks them. A lock an
  Admin sets by hand never lifts by itself.
- **Known weakness: anyone can lock an account, and sign its owner out, with five wrong
  passwords.** The app doesn't limit how many attempts one address can make.

### What keeps it safe

- **Only an Active user can hold a session.** Locking, deactivating and changing a password all end
  sessions in Redis. To stop a sign-in at the same moment from leaving a session behind, each of
  these changes locks the user's database row until it is saved (`SELECT … FOR UPDATE`). Creating
  an account and changing a status also take a named database lock that lasts until the change is
  saved (a Postgres advisory lock). Without it, two accounts created at once could both become the
  first Admin, and two Admins could lock each other out.
- **Tokens and passwords never reach the logs.** `app_logs.RequestPath` holds the path without the
  part after `?`, so a hub token is left out. Error messages about bad input never repeat the value.
  Log rows never carry a password or a token, and a sign-in row doesn't carry the user name either,
  because people sometimes type a password into the name box.
- **An unknown token writes a `SecurityLog` warning, `InvalidSession`**, with nothing that
  identifies the token. An automatic lock writes `AccountAutoLocked`.
- **`app_logs.UserId` is now filled in** for every signed-in request.
- **Keep Serilog's `Microsoft.AspNetCore` setting at `Warning`** in `appsettings.json`. At
  `Information`, the console log prints every request's full address, hub tokens included.

Not handled: limiting sign-in attempts per address, refresh tokens (a second token that gets a new
session without the password), a second sign-in step such as a phone code, password reset by email,
and tenants (separate groups of users sharing one app).

## Gold news for the explanations (Phase 2 item 2, built)

The explanations in Phase 2 must cite 3 to 5 news links (BR-04). RSS feeds only show recent
articles, so the app has to save the news as it appears. It can't fetch it later (D-29).

| Feed | What it holds |
|---|---|
| Investing.com commodities | 10 articles, about 7.5 hours; about half are about gold; no extracts |
| FXStreet | 30 articles, about 10 hours; mostly currencies; has extracts |
| CNBC Finance | 30 articles, about 10 days; Fed and market news |

- **The app reads all three when it starts, then every 15 minutes.** Investing.com keeps only 10
  articles, so a slower schedule could miss some. Each feed is read on its own, so one broken feed
  doesn't stop the others.
- **Only gold-related articles are saved.** An article counts when its headline or extract has a
  word such as gold, bullion, Fed, inflation, CPI, Treasury yields or dollar. Whole words only, so
  "Goldman" doesn't count. "Dollar" and "inflation" also let in news about other currencies. I kept
  them anyway, because a narrower list also dropped news that matters for gold.
- **Each link is saved once**, even when two feeds carry the same story.
- **A feed that stops making sense writes one warning** to `app_logs` (`NewsFeedUnreadable`), and
  then nothing more until it recovers. The most likely cause is a site changing how it writes dates.
  Investing.com already writes them in its own format.
- **There's no web address for news yet.** The news screen and `/news` come in Phase 3.
- **Checked with a real run on 2026-11-24.** The first pass saved 31 articles from the three feeds.
  The second, 15 minutes later, saved none, because every link was already stored.
- **The sites' terms don't all allow this.** I read them on 2026-11-24. FXStreet allows personal
  use. Investing.com's and CNBC's terms, taken word for word, forbid reading their sites with
  automated tools at all. I keep all three because I'm the only person who uses Aurum, and it won't
  be launched for public use. Showing this news to anyone else would need each site's written
  permission. D-29 quotes the clauses.

## Decisions that were made without testing

Three early experiments were closed without being run. D-1 and D-2 are decisions I stated rather
than measured. D-6 measured speed and memory on the real graphics card and chose `gemma4:12b-it-qat`,
but skipped the planned test of how good its explanations are. D-2 picks `lightweight-charts` for charts on the web
and leaves the phone version until Phase 4, when there is a real phone to test on. Phone simulators
give misleading speed numbers. Each entry says this in its status line, so read that before treating
one as a measured result.

The decision log has **D-1 to D-31** so far. `ops/phase-2-todo.md` lists the next work in an order
where each item can be checked when it is finished. Its first item closed D-6. Item 1, the economic
figures, added D-22, D-23 and D-26 to D-28. Item 2, the news feed, added D-29, and item 3, the
Ollama client, added D-30. Sign-in, which is not on that list, added D-31. A decision number is only
given out when the decision is actually made, so the next one will be D-32.

## Where things are

```
docker-compose.yml                 starts the database, Redis (where sessions are kept), Ollama
                                   (a local AI model) and the API
ops/bench/                         measurements run by hand: the AI model's speed (D-6), and how
                                   late FRED and BLS post a figure (D-22, D-23)
ops/db/init/                       one-time database setup, runs only on an empty database
ops/decisions/                     the decision log (D-1 onward; the code refers to these numbers)
ops/phase-1-todo.md                Phase 1's work list, all done
ops/phase-2-todo.md                Phase 2's work list: AI explanations for big price moves
ops/prompts/                       the instructions sent to the AI model, one file per version
docs/                              guides on how the code is organised
src/Aurum.App.SharedKernel/        small pieces every project uses
src/Aurum.App.Infrastructure.Data/ the database: tables, changes to them, saving
src/Aurum.App.Logging/             the app's own log: rows are queued, then saved to the database
                                   in the background
src/Aurum.App.Infrastructure.Pricing/
  Sources/                         the three price services, the fallback order, the circuit breaker
  Quota/                           the request counter
  Cache/                           the latest price, kept in memory
  Deltas/                          how much the price moved, and which moves become events
  Jobs/                            the three timers: one checks the price, one fetches economic
                                   figures every six hours and on release mornings, and one reads
                                   the news feeds every 15 minutes
  Realtime/                        the interface the timer uses to send prices to apps
  Macro/                           fetches economic figures from FRED, and from BLS on release
                                   morning; saves both; the release dates and their times of day
  News/                            reads the three news feeds, keeps the gold-related articles,
                                   and saves them
src/Aurum.App.Infrastructure.AI/
  Ollama/                          talks to the local AI model one request at a time, checks each
                                   answer's shape, loads the prompts, and checks the models at startup
src/Aurum.App.Infrastructure.Auth/
  Passwords/                       hashes and checks passwords
  Sessions/                        creates, checks and ends sessions in Redis
src/Aurum.App.Application/         the rules for handling requests
  Prices/                          the four price endpoints' queries, input checks and answers
  Macro/                           the economic-figures endpoint's query, input check and answer
  Sessions/                        sign-in and sign-out, with their input checks
  Users/                           creating accounts, passwords, locking and unlocking
src/Aurum.Api/                     the web API; Program.cs sets everything up
  Auth/                            reads the token from each request and checks it in Redis
  Controllers/                     the web addresses; each one passes the request on and wraps the answer
  Hubs/                            the live connection apps subscribe to, and its messages
src/Aurum.Api.Tests/               tests, run against a real database
app/                               the start of the mobile app; nothing much in it yet
```

The code is split into eight projects, based on the layout in `docs/best-practices-api.md`, with
these differences (D-5 records the first three):

- The code that talks to outside services (prices, economic figures and news) and runs the timers
  has its own project, `Infrastructure.Pricing`, because it doesn't fit the database project.
- The code that talks to the AI model has a project of its own too, `Infrastructure.AI`, so a cloud
  AI service could later sit beside it (D-30).
- The password and session code has its own project, `Infrastructure.Auth`. It uses only the
  database project and the shared pieces (D-31).
- `Aurum.Api` can see every other project, because it is the one place where everything gets
  connected together.

**All of that connecting happens in one file: `src/Aurum.Api/Program.cs`.** No other file sets up
services. D-5 explains why, and what that costs.

`docs/best-practices.md` and `docs/best-practices-redux.md` describe a finished app that doesn't
exist here yet. `app/` is an empty starting point. Treat those two guides as the goal for Phase 4, not
as a description of code you can use today.

## Running it

```bash
cp .env.example .env      # fill in the database password, the three price-service keys, and the FRED and BLS keys
docker volume create aurum_aurum-postgres-data     # once per machine
docker volume create aurum_aurum-ollama-models     # once per machine
docker compose up -d ollama                         # then download the two models, once per machine:
docker exec aurum-ollama ollama pull gemma4:12b-it-qat
docker exec aurum-ollama ollama pull nomic-embed-text
docker compose up --build
```

Then create the first account and sign in, as shown under "Signing in" above. Until then every
price address answers 401.

The two volumes hold the database and the downloaded AI models. `docker-compose.yml` marks them
`external`, which means Compose uses them but never creates or deletes them. Without the two
`docker volume create` lines on a fresh machine, `docker compose up` refuses to start and names the
missing volume.

The API starts without the models, but its startup check writes an
`OllamaModelMissing` row to `app_logs` naming the model to download, and nothing can be explained.
When both are there, it writes `OllamaModelsLoaded` instead. The API waits for Ollama to answer
before it starts, so if Ollama never starts, neither does the API. It also waits for the database
and Redis to answer.

Redis has no volume. Its port, 6379, is open only to this machine. The API finds it through the
`Redis__ConnectionString` setting, which Compose sets to `redis:6379` when `.env` leaves it out. If
the setting is blank, the API refuses to start.

On startup the API brings the database up to date by itself. `/health` only tells you the API is
running. `/health/ready` also checks it can reach the database and Redis. Neither needs a sign-in.

**Every API key is required.** The settings file ships each key blank on purpose. A missing key stops
the app at startup. Without that, the app would start fine and then be turned away by the service
on every request for a month, and every turned-away request still counts against the allowance. A
fake key in the settings file would bring that problem back. The FRED key follows the same rule.
FRED has no monthly allowance, but without a key every request would fail. FRED's only limit is 120
requests a minute per key (D-22). The BLS key follows the same rule. BLS allows 500 requests a day
and 50 every 10 seconds (D-23). A free key comes from data.bls.gov/registrationEngine. The news feeds
need no key, so there's nothing to add to `.env` for them.

**A setting in `.env` only reaches the API if `docker-compose.yml` lists it.** Compose passes on
the variables named under the `api` service and nothing else, and it gives no warning about the
rest. The list covers the database connection, the Redis connection, the Ollama address and the three AI model names, whether the API runs as
Development or Production (`ASPNETCORE_ENVIRONMENT`, Production when `.env` leaves it out), the three price-service keys, the FRED and BLS keys, switching each price service on or off
(`PriceSources__ApiNinjas__Enabled=false`), GoldAPI's monthly limit, the check interval and the
number of tries. Anything else is changed in `src/Aurum.Api/appsettings.json`, or by adding a line
to `docker-compose.yml`.

To watch the fallback work, switch off the first service, API Ninjas. GoldAPI then goes first, and
its 100 requests a month can't pay for a check every 15 minutes, so the app would refuse to start.
Raise the check interval at the same time, for example:

```bash
PriceSources__ApiNinjas__Enabled=false PricePolling__PollInterval=1.00:00:00 docker compose up
```

`/api/v1/price/live`, called with your token, should then show `isFallback: true`.

**`docker compose down -v` keeps the database and the AI models**, because both volumes are
`external`. To start from an empty database, stop the stack and recreate that volume by hand:

```bash
docker compose down
docker volume rm aurum_aurum-postgres-data && docker volume create aurum_aurum-postgres-data
```

An empty database has no accounts, so the next start lets anyone create a new first Admin again.
Create it straight away.

The models' volume (about 10 GB) is only removed the same way, on purpose.

**Only run one copy of the API.** If two copies ran, both would check prices and spend the allowance
twice, and both would try to update the database at the same moment.

You need permission to use Docker. If `docker ps` says "permission denied", run
`sudo usermod -aG docker $USER` and log out and back in. Nothing here works without it.

## Tests

```bash
dotnet test
```

There are 565 test methods (counted on 2026-11-30 by searching for `[Fact]` and `[Theory]`). The 53
`[Theory]` methods run once per `[InlineData]` line, so more test cases run than that: 685
in a full run on 2026-11-30. Most tests start a real copy of the
database in Docker rather than a fake one. The special table types the app uses behave differently
from a plain database, so a fake would prove nothing. Tests that start the whole API also start a
real Redis in Docker. One database and one Redis are started per group of tests, and each test
cleans up after itself.

Tests worth knowing about:

- **The circuit breaker and fallback tests** (`SourceCircuitTests`, `FailoverPriceFeedTests`) don't
  need Docker and finish in a few milliseconds. That's because the breaker reads the time from a clock
  the tests can control, instead of setting a real timer.
- **`ShippedConfigurationTests`** checks the real settings file. Every other test makes up its own
  settings, which is how a setting that the app couldn't afford once shipped and only failed when the
  app started for real.
- **`QuotaGovernorTests` and `QuotaHandlerTests`** describe exactly how the request counter should
  behave. One of them sends 40 requests at the same moment against a limit of 10, to prove none slip
  through.
- **`ResilienceWiringTests`** checks that every retry is counted against the allowance. It uses the
  real setup code from `Program.cs` rather than rebuilding it, because the thing being tested is the
  order of two lines in that code. The first time it ran it found that the app never retried when a
  service answered with an error code. The retry setting looked right and did nothing.
- **`PriceEventSqlTests`** checks that a restart can't save the same event twice. Each save uses a
  fresh database connection, the way a restarted app would, and
  `Restart_does_not_re_emit_within_the_cooldown` is the case an in-memory "last event" time would get
  wrong (D-18).
- **`PriceHubTests`** starts a small copy of the web server in memory and connects a real SignalR
  client to it. It needs no database and no Docker, and finishes in under a second. It reads each
  message as raw JSON, so it checks what an app actually receives, including the `null` windows
  (D-19). These tests are about the messages, so they open the live connection without a sign-in.
  Signing in to it is tested through the real `Program.cs`.
- **`TokenNeverLoggedTests`** signs in, calls a protected address, connects to the live price
  connection with `?access_token=`, sends a wrong password and signs out. Then it checks that no
  `app_logs` row contains the token or either password (D-31).
- **`SessionAuthenticationHandlerTests`** checks how each request's token is read: no token, a good
  one, an unknown or ended one, `?access_token=` on `/hubs/` and anywhere else, and Admin-only
  addresses.
- **`DeltaEngineReplayTests`** feeds seven hours of made-up prices through the price-move feature and
  checks the exact list of events that comes out. The prices are written by hand in
  `DeltaEngineReplay.csv`, as stretches with a note on each saying what it's for: a sharp jump that
  must be flagged, a slow fall that must not, a gap where the short windows must give no answer, and
  a switch between services that must not look like a move. A small amount of noise is added from a
  fixed seed, so the prices are the same every run. It needs no Docker (D-21).
- **`AurumApiFactory`** starts the whole API from `Program.cs` inside a test, against the test
  database and the test Redis. It removes all three timers (prices, economic figures and news) and swaps the three price
  services for stand-ins that never make a web request. A test that used it could otherwise spend real requests from a 100-request
  month (D-21). It also removes the AI startup check and swaps the AI client for `FakeOllamaClient`,
  which answers whatever the test sets up, so no test reaches the real model (D-30).
- **`OllamaClientTests`** use the real setup code from `Program.cs` with a fake network. Three of them
  check that only one request reaches Ollama at a time, retries included, and all three fail if the
  lock is taken out.

**Some tests guard a decision, not a bug.** For example, the app never gives back a request that failed,
because the service still counts it. Nothing in the code says so; the rule is simply that there is
no code to give it back. `Transport_failure_still_spends_the_lease` is what makes adding that code
fail loudly. If you delete a test like that because "it tests nothing", you remove the guard.

## Why the request counter matters

Every service the app uses limits how many requests it gets per month, and the smallest limit is 100. A
counter kept only in memory starts from zero on every restart. It could spend a month of requests in
an afternoon, and each single request would look fine while it happened. So:

- **The count is saved in the database.**
- **It's checked on the way out the door.** The counter sits just before the request leaves the app,
  underneath the retries and the fallback logic. If it sat any higher, retries would slip past it
  uncounted.

**Each service is counted separately, and the counter knows nothing about any particular service.**
It looks up that service's limit and reset schedule in the settings. There is no shared limit and no
default. If a service has no settings, the counter stops with an error rather than guessing, because
a guessed limit looks exactly like a real one to everything downstream (D-9).

Services reset on different schedules, and each one is set to match its provider:

- **Calendar month:** resets at midnight UTC on the 1st.
- **Rolling 30 days:** resets every 30 days, counting from a start date set for that service.

If the app's counter reset on a different day from the service's, the two would drift apart with no sign
anywhere.

**How the count is stored.** The `api_quota_windows` table has one row per service per month. Each
service's rows are separate, so one service running out says nothing about the others. A new month
means a new row, so nothing ever has to be reset, and old rows stay as history.

Taking one request from the allowance is a single database statement that checks and adds one in the
same step, while the row is locked. Doing it in two steps (read the count, then add one) leaves a gap
where two requests can both see "one left" and both go through.

**When a service turns the app away for going over.** The app records the time it happened on that month's row
(`ProviderRejectedAt`) and leaves the count alone. So a row can say "0 used out of 10,000, turned
away", and that mismatch is the point: it's the only sign the app's count and theirs have drifted apart.
It also means "limit minus used" is **not** how many requests are left. Once a row is marked as
turned away, none are left.

**How often the app checks, and the allowance, are linked.** Three settings go together: how often the app checks
the price, the first service's monthly limit, and how many tries it allows per check. If the first
service can't afford the schedule for a whole month, the app won't start, and it tells you the
shortest interval that would work. Changing one of these usually means changing another, or
changing which service goes first. Holding every service to a full month sounds safer but is worse:
the schedule would then be set by the smallest allowance, and adding a service could only ever slow
things down (D-10).

**One check can be up to three requests.** Every try is counted, so the startup check multiplies
checks per month by tries per check (D-15). Nothing stops that while the app is running. The circuit
breaker only sees whether a check worked in the end, so a service that fails twice and then succeeds
costs three requests every time while looking perfectly healthy. The overall time limit for a check
must also leave room for every try plus the waits between them. If it doesn't, the last try gets cut
off, is still counted, and "3 tries" really means fewer.

**There is one check interval for the whole feed.** Each service used to have its own interval
setting, but the app only ever makes one check at a time, so only the first service's setting was
ever used. That setting was removed. If an old `PriceSources__GoldApiIo__PollInterval` is still in
someone's `.env`, it does nothing and gives no warning.

**All times come from one clock.** Every time the app saves, including "created at" and "updated at"
on each row, comes from the same clock object that is handed to the database code. It's required,
not optional. An optional clock that falls back to the computer's own clock would work everywhere
and quietly give two different times in the same table.

If you're thinking of replacing the counter's database statement with ordinary Entity Framework code
(the library the app uses to talk to the database), first read the notes at the top of
`PostgresQuotaGovernor` and D-7 in the decision log.
