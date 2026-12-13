# Phase 3 — News, the server side

This is my list of the Phase 3 work. Phase 2's server side is built (`ops/phase-2-todo.md`), with
two of its checks still open: reading an explanation as Admin and as User (item 7), and the busy-week
speed replay (item 8). See `ops/decisions/decisions.md` for what's already decided. Nothing below has
been started. Written 2026-12-12.

**The goal:** at least 10 news sources collecting, with fewer than 1% of daily collections failing
(BR-06, §16). Each article gets a duplicate check on its text, a relevance score, topic tags and a
mood (bullish, neutral or bearish). The app works out an hourly mood index, a "Conflicting Signals"
flag, and a Trust Score per source. Explanations then get better news to work from.

Aurum is a personal project, used by me alone, and won't be launched for public use. Every new
source's terms are still read and recorded, the same way D-29 did for the first three.
**`news_articles` is never shown to anyone else** (D-29, D-37).

**This is server-side only**, the same split as Phases 1 and 2. The news screen goes into the later
batch of app work.

**Order.**

- Items 1 and 2 don't depend on each other. Item 1 (choosing the sources) is reading, not code.
- Item 3 needs item 1. Item 4 needs item 3's articles to test on.
- Item 5 (scoring) needs item 2's design choice to be settled first.
- Items 6 and 7 need item 5. Item 8 needs item 5.

Decisions get written into `ops/decisions/decisions.md` **as each item is finished**, not at the
end. New numbers start at D-39.

**Every endpoint requires sign-in (D-31).** News endpoints are also Admin only, for the reason above.

A few terms used below:

- **Source**: one place news comes from: an RSS feed, or a news service reached through its API.
- **Fingerprint (SimHash)**: a 64-bit number made from an article's words. Two articles that say
  nearly the same thing get numbers that differ in only a few bits, so near-copies can be found
  without comparing whole texts.
- **Relevance score**: a number from 0.0 to 1.0 the model gives each article for how much it matters
  to gold (FR-3.3).
- **Mood**: bullish (good for the price), neutral or bearish (bad for the price) (FR-3.5). The
  requirements call it sentiment.
- **Trust Score**: a score per source, made of five weighted parts (FR-3.6).

---

## Found while planning: changes to the original Phase 3 outline

These come from reading the code and the requirements against the original plan in
`plans/aurum-phased-plan.md`.

1. **Scoring articles competes with explanations for the one model.** The requirements want a small
   model for relevance and mood. D-6 found the 12 GB card holds one model of about 14 billion
   settings, and swapping models costs about 15 seconds. So `gemma4:12b-it-qat` scores articles too,
   and `IOllamaClient` sends one request at a time (D-30). A burst of articles must never push an
   explanation past its 5-minute target. This is the priority queue Phase 2 put off to Phase 4
   (Phase 2, finding 6). It's needed now. See the design choice below.
2. **A different context window size may make Ollama reload the model.** Ollama loads a model with a
   fixed context window size. A request with a different size can make it unload and load again,
   which costs seconds every time a scoring call and an explanation alternate. Check this on the
   real Ollama before choosing the scoring job's size. If it reloads, the scoring jobs use 16,384,
   the same as Write and Check.
3. **One call per article, not three.** Relevance, topics and mood can come back in one answer of a
   fixed shape. That's one model call per article instead of three, a third of the time the model
   is busy.
4. **The keyword filter stays, in front of the model.** `GoldNews.IsRelated` throws away articles
   before they're saved (D-29). With 10 or more sources, scoring every article with the model would
   waste most of its time on news that has nothing to do with gold. The keyword filter keeps cutting
   the obvious ones, and the model scores what's left. Articles the filter rejects are still never
   saved, so FR-3.3's "archived" band only holds articles the model scored below 0.60.
5. **The request counter only knows monthly allowances.** `PostgresQuotaGovernor` works per month
   (`MonthlyRequestLimit`). Marketaux allows about 100 requests a day and Alpha Vantage 25 a day
   (§9.3). Either the counter learns daily periods, or those sources are read on a schedule slow
   enough that a monthly count is safe. Decide in item 3.
6. **Kitco and MarketWatch need replacing** (D-29). The 7 planned RSS feeds are really 5 at most,
   plus FXStreet, which is already in use. The count of 10 has to be checked against what actually
   works and what each site's terms say.
7. **Investing.com has no extracts.** Its fingerprint is made from the headline alone, so the
   duplicate check is weaker for it. Accepted; written down in item 4's decision.
8. **"Past accuracy" can't be measured.** It's 25% of the Trust Score (FR-3.6), but nothing measures
   whether a source turned out right, and the quality test set was dropped (D-6). The five parts are
   set by hand, per source, in settings, with the reason for each written down.
9. **Scores for paid news services are dropped for the personal build.** The plan says to work out
   Trust Scores in advance for Reuters, Bloomberg, FT and WSJ. Aurum won't launch, so it won't
   license them.
10. **The hand-labelled article set is dropped too.** The plan's check of relevance against a set of
    articles labelled by hand is the same kind of quality measurement D-6 dropped. The duplicate
    check still gets a real test, from saved files (item 4).
11. **"Explanation quality measured again" is dropped** for the same reason (D-6). Nothing measures
    quality.
12. **Old news needs deleting now.** Phase 2 put it off because three feeds kept the table small.
    Ten or more sources won't. §11 keeps news 60 days in the database.

### The main design choice: how scoring gives way to explanations

**Recommended:** the existing `ExplanationWorker` becomes the only code that talks to the model in
the background. Each pass, it explains every waiting move first, as today. Only when no move is
waiting does it score a batch of unscored articles, oldest first. Articles wait in the database with
no score, the same way moves wait as `explanations` rows (D-36), so a restart loses nothing. The
most an explanation can wait is one article's scoring call, a few seconds.

**Turned down:** a separate scoring worker that checks for waiting moves before each call. It keeps
the two jobs apart in the code, but there's a gap between its check and its call. A move queued in
that gap waits behind the scoring call, and two workers have to agree on the rule forever. One loop
makes the order impossible to get wrong.

The cost of the recommendation: on a day with many moves, articles wait unscored. Explanations then
fall back to the news they use today, by time only (item 8 decides how unscored articles are
treated).

---

## 1. Choose the sources · BR-06, FR-3.7

- [ ] List candidates to reach at least 10: the three in use, Mining.com, BullionVault, the World
      Gold Council, and replacements for Kitco and MarketWatch (finding 6). Then the four API
      services: Marketaux, Finnhub, Alpha Vantage, GNews or NewsData.io.
- [ ] For each: does it work, how many articles does it hold, over how many hours, does it have
      extracts, and how many are about gold. The same checks D-29 made.
- [ ] Read each source's terms, and record what they allow for one person's own use, the same table
      as D-29.
- [ ] For each API service: its free allowance, per day or per month, and whether it needs a key
      (finding 5).
- [ ] Decision written up: which sources, and what their terms say.

---

## 2. Settle how scoring shares the model · design

- [ ] Check finding 2 on the real Ollama: send a request with a different context window size and
      see whether `ollama ps` shows the model reloaded, and how long the next answer takes.
- [ ] Measure how long one scoring call takes, warm, on a typical article.
- [ ] Count how many articles a day pass the keyword filter today, and estimate the total for the
      chosen sources. Multiply by the call time: it must fit comfortably in a day.
- [ ] Decision written up: the design choice above, with the numbers.

---

## 3. One reader per source · FR-3.1

- [ ] Each new RSS feed added to `NewsFeed.All`, with one saved real answer for the tests. Check its
      date format: an unreadable date skips the article (D-29).
- [ ] A client per API service, with its key in `.env`, `docker-compose.yml` and `.env.example`. A
      blank key stops the app at startup, like FRED's.
- [ ] Each API service counted by `IQuotaGovernor`, or read on a schedule that can't exceed its
      allowance (finding 5). Retries count too.
- [ ] Each source read on its own, with its own scope, so one failure can't hold up the others. This
      is already how the three feeds work.
- [ ] Count each source's failed reads per day, and write a warning to `app_logs` when a day's failure
      rate goes over 1% (§16).
- [ ] Controller-free tests per client, against saved real answers. Tests never call a real source.
- [ ] By hand: `docker compose up --build`, and after the first pass `news_articles` has rows from
      every source.
- [ ] Decision written up: the per-day count, and how API allowances are counted.

---

## 4. Removing duplicates by text · FR-3.2

- [ ] A `content_hash` column on `news_articles`: a 64-bit fingerprint (SimHash) of the headline and
      extract. Migration, and an index that makes the "close fingerprint" search fast enough.
- [ ] Decide how close counts as a copy (how many bits may differ), on real articles.
- [ ] Decide what happens to a copy: not saved, or saved and linked to the first. Saved and linked
      keeps a record of which sources ran the story, which item 7's Trust Score could use.
- [ ] Fill `content_hash` for articles already saved.
- [ ] A test from saved files: one news agency story run on 4 sites is kept once, and two different
      stories with similar headlines are both kept.
- [ ] Decision written up, including the Investing.com limit (finding 7).

---

## 5. Scoring each article · FR-3.3, FR-3.4, FR-3.5

- [ ] New Ollama job `Score` in `Ollama:Jobs`, using `gemma4:12b-it-qat` (finding 1), with the
      context window size from item 2. In `appsettings.json`, `docker-compose.yml` and
      `.env.example`, like the other jobs.
- [ ] A fixed answer shape: relevance (0.0 to 1.0), topics from FR-3.4's 8 as an enum, and mood as an
      enum (finding 3).
- [ ] A versioned prompt in `ops/prompts/`, `score.v1.md`.
- [ ] Columns on `news_articles`: relevance, mood, the model and prompt version used, and when it was
      scored. Topics in their own table, since an article can have several.
- [ ] The two thresholds, 0.60 and 0.80, in settings. Below 0.60: archived; 0.60 to 0.80:
      background; above 0.80: Active News Feed.
- [ ] Scoring runs inside `ExplanationWorker`, only when no move is waiting (the design choice).
- [ ] An article whose answer never fits the shape is marked failed with the reason after a fixed
      number of attempts, like a move (D-36). It isn't retried forever.
- [ ] Handler tests with `FakeOllamaClient`, including: a waiting move is explained before any
      article is scored.
- [ ] By hand: with the real Ollama, a pass scores a batch, and a move inserted during scoring is
      finished within 5 minutes of being queued.
- [ ] Decision written up: the scoring job and its answer shape.

---

## 6. The hourly mood index and Conflicting Signals · FR-3.5

- [ ] Decide how an hour's moods combine into one number: for example bullish count minus bearish
      count, over all scored articles, each weighted by relevance. Decide whether archived articles
      count (recommended: no).
- [ ] A table with one row per hour, written by a timer after the hour ends. Late scoring means an
      hour can change after it's written: decide whether to rewrite it.
- [ ] Conflicting Signals: the index points one way and the price the other, over the same hour.
      Decide what counts as "points one way" (a minimum size for each), and where the flag is stored.
- [ ] Tests for the rule, from made-up hours.
- [ ] Decision written up.

---

## 7. Trust Scores · FR-3.6

- [ ] The five parts per source set by hand in settings: editorial independence 30%, past accuracy
      25%, recognition by institutions 20%, openness 15%, how up to date it is 10% (finding 8).
- [ ] Each source's score worked out from them, and the reason for each hand-set part written in the
      decision.
- [ ] Decide what the score is used for. The obvious use: ranking articles in an explanation's
      background (item 8).
- [ ] Decision written up.

---

## 8. Better news for explanations

- [ ] The background takes only articles scored 0.60 or above, best first by relevance and Trust
      Score.
- [ ] Unscored articles: decide whether they're included as today, by time only, or left out.
      Recommended: included after the scored ones, so a busy day still has news.
- [ ] Copies found by item 4 appear once.
- [ ] Cutting the background to fit (D-36) removes the lowest-ranked articles first, not the oldest.
      D-36 changes; record it there.
- [ ] Optionally give the model each article's mood and the hour's index. Only if the prompt stays
      inside the character budget.
- [ ] New prompt version `explain.v2.md` if the prompt changes. Old explanations keep pointing at v1.
- [ ] Tests for the ranking and the cutting order.

---

## 9. Text search · §9.1

- [ ] A `tsvector` column (PostgreSQL's built-in search index of an article's words) on headline and
      extract, with a GIN index (the index type PostgreSQL uses for it). Raw SQL lives in a Data
      repository (D-34).
- [ ] Only if there's a use for it now. The news screen is later, and explanations pick news by time
      and score, not by words. Recommended: build it with item 10's endpoint, or put it off with the
      screen.

---

## 10. Endpoints

All Admin only (D-29, D-37).

- [ ] `/api/v1/news`: newest first, cursor paging like `/api/v1/events`, filters by band, topic and
      source.
- [ ] `/api/v1/news/sentiment`: the hourly index, with Conflicting Signals.
- [ ] `/api/v1/news/sources`: each source with its Trust Score and its failure rate.
- [ ] Controller, handler and validator tests, including a User gets 403.

---

## 11. Deleting old news · §11

- [ ] A daily timer deletes articles older than 60 days (finding 12), and the hourly index rows past
      the same age. The age is a setting.
- [ ] An article an explanation cites: decide whether it's kept until the explanation goes, or the
      link is removed. Explanations are kept 90 days, longer than news.
- [ ] Test against a real database.

---

## 12. Deployment and docs

- [ ] New settings and keys in `appsettings.json`, `.env.example` and `docker-compose.yml`.
- [ ] README setup lists the new API keys and where to get them.
- [ ] `docs/code-overview.md` and `CLAUDE.md` brought up to date.
- [ ] The BRD's §9.3 table updated with the sources actually chosen.
- [ ] Run `dotnet format`.

---

## Done when

- [ ] At least 10 sources collecting, with under 1% of reads failing over a day (1, 3).
- [ ] The duplicate test passes on the 4-site story (4).
- [ ] Every article that passes the keyword filter is scored, and no explanation missed its 5-minute
      target because of scoring (5).
- [ ] `dotnet test` passes, and no test reaches the real Ollama or any real source.
- [ ] Starting from a new, empty database works, the same check as Phase 2.
- [ ] Every decision from this phase written up with the options turned down.

**Deliberately not in this batch:**

- the news screen, and the Active News Feed as something a person sees;
- paid news services and their Trust Scores (finding 9);
- measuring relevance or explanation quality against labelled sets (findings 10, 11);
- re-explaining old moves with the better news.
