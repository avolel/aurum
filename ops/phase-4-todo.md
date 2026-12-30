# Phase 4 — The web app (phones come later)

This is my list of the Phase 4 work. Phases 1 and 2 built prices, moves, explanations, economic
figures and sign-in, with no screen at all. `app/` started as an empty Expo shell. See `ops/decisions/decisions.md` for what's
already decided. Items 0 to 10 are done, except the checks by hand in items 1, 8 and 9. Written 2026-12-21.

**The goal:** a web app for everything the server already does. Sign in, watch the live price and
its moves, read the chart and the explanations, see the economic figures, and, as Admin, manage
users.

**What changed in the plan (D-40).** Phase 4 used to be phone apps and alerts. It's now the user
interface, on the web only. Phones, alerts, push notifications and daily summaries move to a later
phone phase (Phase 4b in `plans/aurum-phased-plan.md`); none of them has a server side yet. Phase 3
(news, server side) keeps its number, but this phase is built first. The news screen waits for
Phase 3.

**How it's built (D-40).**

- **Expo with react-native-web, exported for the web only.** This keeps D-1. Screens are React
  Native components, so the phone app reuses them later. The chart is the exception:
  `lightweight-charts` only runs on the web (D-2), so phones will need their own chart.
- **The built web app has its own container, `web`.** nginx, a small web server, serves the app's
  files and passes `/api` and `/hubs` on to the API. The browser sees one address, so there's no
  CORS (the browser rule that blocks calls to another address) outside development, and the hub's
  token goes to that same address. The API doesn't serve web files at all.

**Who writes what.** Items marked **CORE** are the hard ones: Claude writes a build brief with
failing tests, and I write the code. Items marked **COMMODITY** Claude writes.

**Order.** 0 → 1 → 2 → 3, then 4 and 5 together, then 6, 7, 8, 9, 10. Item 6 needs item 4 for the
live end of the chart.

Decisions get written into `ops/decisions/decisions.md` **as each item is finished**, not at the
end. New numbers start at D-41.

**Every endpoint requires sign-in (D-31).** No exception is needed: the web app's files come from
the `web` container, not the API.

A few terms used below:

- **Expo Router**: the library that turns files in `app/app/` into screens with their own web
  addresses, so the browser's back button and reloads work.
- **Slice**: one piece of the app's shared data in Redux, plus the functions that change it.
- **RTK Query**: the part of Redux Toolkit that fetches server data and keeps a copy of it.
- **Hub**: `PriceHub`, the SignalR connection the server pushes live prices down.
- **Listener**: Redux Toolkit's way to run code when a given action happens, such as stopping the
  hub when the user signs out.

---

## Found while planning

1. **nginx has to get two things right.** Screen addresses such as `/explanations/12` are not
   files, so nginx answers them with `index.html` and Expo Router picks the screen. Requests under
   `/api/*` and `/hubs/*` must **never** get `index.html`: they go to the API, so an unknown API path
   stays a 404 in JSON. And `/hubs` needs the WebSocket upgrade headers passed on, or the live price
   never arrives. SignalR uses WebSockets.
2. **No CORS exists.** The Expo dev server (port 8081) calls the API on another port. Allow
   `http://localhost:8081` **in Development only**, registered in `Program.cs` because it's
   web-only (D-39).
3. **The hub doesn't announce new moves.** `IPriceClient` (`src/Aurum.Api/Hubs/IPriceClient.cs`)
   has `PriceUpdated` and `ExplanationReady` only. The moves list reads `/api/v1/events` again when a
   `PriceUpdated` arrives, or every minute. No server change.
4. **The two front-end guides disagreed on file names.** Settled in item 0: the Redux guide's names
   (`authSlice.ts`), and `docs/best-practices.md` §7 now matches.
5. **The web-address hooks in `docs/best-practices.md` §8 don't exist.** They described another
   project's code. Settled in item 0: screens use Expo Router's own `useLocalSearchParams` and
   `router.setParams` until a third screen needs the same handling.
6. **Where the token lives on the web.** `localStorage`, so a reload keeps you signed in. 8 hours
   with no request still ends the session (D-31). A script injected into the page (XSS, cross-site
   scripting) could read it; accepted for a single-user app. Phones will use `expo-secure-store`.
7. **A 401 at any point means signed out**, whether the session expired, the account was locked, or
   an Admin signed everyone out (D-38). The app clears the token, stops the hub and shows sign-in.
8. **Behind nginx, `app_logs` records nginx's address, not the browser's.**
   `HttpRequestContextAccessor` stores the address the request came from, which is now always the
   `web` container. The address is only used in `app_logs`. Fixing it means `UseForwardedHeaders`,
   trusting the address nginx passes on, but only from the compose network. Recommended: accept it.
   With one user and ports open only on `127.0.0.1`, the address tells me nothing. Decided in item 1.
9. **Ending a session doesn't close an open hub connection.** The server checks the token only when
   a connection starts (`SessionAuthenticationHandler`). After a sign-out elsewhere, a lock or a
   sign-out-everyone (D-38), an open connection keeps sending prices until it drops. Item 5's reload
   of `/api/v1/events` on each `PriceUpdated` (finding 3) gets the 401 and signs out, so the "Done
   when" check still passes. No server change. Accepted in D-42.

---

## New packages

Each with the reason the existing ones don't cover it.

| Package | Why |
|---|---|
| `expo-router` | Screens with real web addresses and a working back button, and the same routes on phones later. React Native has no router of its own. |
| `@reduxjs/toolkit`, `react-redux` | The documented target (`docs/best-practices-redux.md`). RTK Query does the server reads and keeps them. |
| `@microsoft/signalr` | The official client for `PriceHub`. |
| `jest`, `jest-expo`, `@types/jest` | Nothing in `app/` ran tests. Added in item 4. `@testing-library/react-native` waits until a test draws a screen; item 4's tests don't. |

`lightweight-charts`, gesture-handler and reanimated are already installed.

---

## 0. Settle the ground rules · COMMODITY

- [x] File names: `docs/best-practices.md` §7 follows `docs/best-practices-redux.md` §1.2
      (finding 4).
- [x] `docs/best-practices.md` §8's hook table removed; screens use Expo Router's functions for now
      (finding 5).
- [x] This list written.
- [x] Phase 4 rewritten in `plans/aurum-phased-plan.md`, and the phone phase added as Phase 4b:
      alerts, push, summaries, EAS builds, the phone chart from D-2.
- [x] Decision D-40: web first, in its own container, alerts put off. D-1 and D-2 point to it.

---

## 1. The `web` container · COMMODITY

- [x] `app/Dockerfile`: a Node stage runs `npx expo export --platform web`, then an nginx stage
      serves `dist/`. Built with `app/` as its folder, so the API's image and its `.dockerignore`
      don't change. `app/.dockerignore` leaves out `node_modules`.
- [x] `app/nginx.conf`: the app's files, `index.html` for any other address, and `/api` and `/hubs`
      passed on to `http://api:8080`, with the WebSocket headers for `/hubs` (finding 1).
- [x] `docker-compose.yml`: a `web` service on `127.0.0.1:8000`, started once the API is healthy.
      The API keeps its own port for Swagger and `curl`.
- [x] CORS for `http://localhost:8081`, in Development only, in `Program.cs` (finding 2). A test
      that a Production API sends no CORS header to that address.
- [ ] By hand, against `http://localhost:8000`: `/` and `/explanations/12` return `index.html`,
      `/api/v1/nope` returns a 404 in JSON, `/hubs/price/negotiate` without a token returns 401, and
      the browser's network tab shows the hub connected over WebSockets.
- [x] The caller's address in `app_logs`: accept nginx's or add forwarded headers (finding 8). If
      accepted, the comment in `HttpRequestContextAccessor` says so.
- [x] Decision D-41 written up.

---

## 2. App skeleton · COMMODITY

- [x] Expo Router layout: `app/app/_layout.tsx`, and a `(signed-in)` group that sends you to
      `/sign-in` when there's no token.
- [x] Store and typed hooks, per `docs/best-practices-redux.md` §2.
- [x] `services/api.ts`, the RTK Query base: `/api/v1`, adds `Authorization: Bearer`, and passes a
      401 to sign-out (finding 7).
- [x] Types copied by hand from the server's DTOs: `LivePriceDto`, `PriceTickDto`, `PriceEventDto`,
      `ExplanationListItemDto`, `ExplanationDto`, `MacroFigureDto`, `UserDto`, `ApiResponse<T>`,
      `CursorPage<T>`. Each has a comment naming the C# class it copies (`best-practices.md`,
      habit 2).
- [x] The financial disclaimer on every screen, in the layout (BR-12).
- [x] `App.tsx` and `index.ts` replaced with the router entry. `src/fixture/`, the made-up price
      generator, stayed at first and has since been deleted.

---

## 3. Sign in and out · COMMODITY

- [x] Sign-in screen: `POST /api/v1/sessions`, then `GET /api/v1/users/me` for the name and role.
- [x] Sign out: `DELETE /api/v1/sessions/current`.
- [x] The token kept in `localStorage` (finding 6).
- [x] No screen to register the first account: register once with curl, as today.

---

## 4. The live connection · CORE

- [x] One hub connection while signed in. It connects with `?access_token=`, calls
      `Subscribe("XAUUSD")`, and puts each `PriceUpdated` into a `live` slice.
- [x] Reconnects, and subscribes again after a reconnect.
- [x] Treats a 401 or a closed connection after the session ends as signed out (finding 7). A
      connection that stays open doesn't notice (finding 9).
- [x] Stops cleanly on sign-out.
- [x] No second connection when React mounts components twice in development.
- [x] `ExplanationReady` makes the explanation list load again: it marks the `Explanation` tag out of
      date, and item 7's list must use `providesTags: ['Explanation']`.
- [x] ~~Build brief~~: I asked Claude to write the code instead. Slice and listener tests in
      `app/src/features/live/`.
- [x] Decision D-42 written up.
- [x] `docs/react-native-web-tutorial.md` updated: section 20 on the live connection, and the
      sections around it.
- [x] By hand: one WebSocket to `/hubs/price` after sign-in and after a reload; restart `api` and it
      reconnects; sign out and it closes.

---

## 5. Dashboard: price and moves · COMMODITY

- [x] Live price: middle, buy, sell, source and its age. **Fallback and stale prices shown
      clearly** (§14's "delayed data" risk). The price comes from the hub, not `/price/live`. The age
      counts up every second from `observedAt`, because the message's own `age` is frozen until the
      next price. `isStale` is frozen the same way, so the screen also marks a price stale past 30
      minutes, a copy of the server's limit with the shipped settings (twice `PollInterval`).
- [x] The six windows, 1 minute to 1 day. **A window with no answer shows "—", never 0.00%** (D-17).
- [x] Recent moves from `/api/v1/events` (finding 3). The last 20. The live connection marks them out
      of date on every `PriceUpdated` (a `PriceEvent` tag), which also covers finding 9.
- [x] `docs/react-native-web-tutorial.md` updated: section 21 on the dashboard, and the sections
      around it.
- [x] By hand: the price, its source and a counting age show after sign-in; most windows show "—";
      each new price brings a `GET /api/v1/events`.

---

## 6. The chart · CORE

- [x] `lightweight-charts` on the web only, in a `.web.tsx` file, so phones later get their own.
      `features/prices/PriceChart.web.tsx`; `PriceChart.tsx` is the phone stand-in.
- [x] Loads `/api/v1/price/history` page by page, by cursor. An RTK Query infinite query, 500 a page.
- [x] Adds live prices to the end with no duplicates and never going back in time.
- [x] **Shows weekend gaps as gaps, not straight lines** (a line
      across a market close shows price movement that never happened). Any gap over 30 minutes, so
      an outage shows as a gap too (D-43).
- [x] Time range buttons kept in the web address. `?range=1d`, `1w` or `4w`.
- [x] ~~Build brief~~: I asked Claude to write the code. Tests built on Friday and Sunday prices with
      the weekend between them, in `chartPoints.test.ts`.
- [x] D-43 written up.
- [x] `docs/react-native-web-tutorial.md` updated: section 22 on the chart.
- [x] By hand: the chart draws after sign-in; switching ranges changes the address and the line; a
      reload keeps the range; the line breaks over the last weekend.

---

## 7. Explanations · COMMODITY

- [x] List at `/explanations`, with the status filter in the web address and cursor paging.
      **Awaiting Confirmation is shown clearly, not hidden** (BR-13). Failed and pending rows are
      listed too (D-37). `?status=`, 20 a page with "Load more"; Awaiting Confirmation gets a yellow
      box with its reason and a yellow edge on its row.
- [x] The list and detail queries use `providesTags: ['Explanation']`, so a new explanation reloads
      them (item 4, D-42). The list reloads its first page only (`refetchCachedPages: false`); the
      pages after it are dropped and come back with "Load more".
- [x] Detail at `/explanations/[id]`: main cause, other causes with confidence, the text, 3 to 5
      links, model and prompt version. Sources only when the server sends them (Admins, D-37). A
      User sees the count and why the list is empty. A source is a link only if its address starts
      with `http://` or `https://`.
- [x] Loads in stages (FR-6.3): price first, then explanations. The dashboard's "Latest
      explanations" card waits for the first `PriceUpdated` (`skip`). FR-6.3's own text isn't in the
      repo; this is my reading of the line above.
- [x] `docs/react-native-web-tutorial.md` updated: section 23 on the explanations.
- [x] By hand: the filter changes the address and survives a reload; "Load more" adds rows; a User
      sees no source links and an Admin does; a new explanation appears without a reload.
---

## 8. Economic figures · COMMODITY

- [x] `/macro`: `/api/v1/macro/snapshot`, each figure with its age. The age is the server's
      `ageDays` (D-27), not worked out again on screen. One plain query: no paging, no tag, because
      the figures change at most every six hours and the hub doesn't announce them.
- [x] `docs/react-native-web-tutorial.md` updated: section 24, shared with item 9.
- [x] By hand: "Economic figures" in the header opens `/macro`, one row per figure with its value,
      its date and its age.

---

## 9. Admin screens · COMMODITY

- [x] Users: change a password, lock, unlock, deactivate (`PUT /users/{id}/...`), and sign out
      everyone else (`DELETE /sessions`). Hidden for the User role; the server already refuses them.
      The "Users" link shows for Admins only, and `/users` typed in by a User says so and asks the
      server for nothing. Your own row has no buttons: each one would end your own session.
      Deactivate asks first. A status change marks a `User` tag out of date, so the list fetches
      again. The server's refusal messages, such as a short password, are shown as they come.
- [x] **There's no endpoint that lists users.** `UsersController` has only register, `me` and the
      `PUT`s. Recommended: add `GET /api/v1/users` (Admin only) through MediatR, with controller,
      handler and validator tests. Without it, the screen needs user ids typed in.
      Done: `GET /api/v1/users`, Admin only, every user oldest first, not paged. `GetUsersQuery`
      has no input, so no validator (like `GetPriceSourcesQuery`); controller and handler tests
      only.
- [x] Added after item 9: a "New user" form on `/users` (`POST /users`, name, password, role),
      and `/account`, where anyone signed in changes their own password (`PUT /users/me/password`).
      The two new passwords are compared on screen first. No role change: the server has no
      endpoint for it, and that would be CORE (the last-active-Admin guard). No delete: users are
      never deleted.
- [x] `docs/react-native-web-tutorial.md` updated: section 24.
- [x] By hand: "Create" adds a user to the list, and a name already in use is refused. As a User,
      "Account" changes the password; you stay signed in, and another tab of yours is signed out at
      its next request.
- [x] By hand: as an Admin, "Users" lists every account; "Lock" on another user turns them red and
      their next request signs them out; a new password under 12 characters is refused with the
      server's message. As a User, there's no "Users" link.

---

## 10. Docs · COMMODITY

- [x] `app/README.md` rewritten: how to run it in development against the API.
- [x] `docs/code-overview.md`: a front-end section, and how the `web` container serves the app and
      passes `/api` and `/hubs` to the API.
- [x] The root README's start steps, kept short.
- [x] `CLAUDE.md`'s "Work in `app/`" row stays as it is.

---

## Done when

- [x] `dotnet test` passes, including item 1's CORS test.
- [x] `cd app && npx jest` passes: the slice, listener and chart-data tests from items 4 and 6.
- [x] `cd app && npx tsc --noEmit` passes.
- [x] By hand, with `docker compose up --build`, at `http://localhost:8000`: sign in; the price
      updates without a reload; stop the main price source and see the fallback flag; an
      explanation appears in the list when the worker saves one; a reload on `/explanations/12`
      works; sign out everyone as Admin and the other tab drops to sign-in.
- [ ] First content shows in under 1.5 seconds on the web (Lighthouse, production build).
- [ ] The price on screen is never older than twice the check interval.
- [x] Starting from a new, empty database still reaches a working system, now with the web app.

**Deliberately not in this batch:**

- phones and EAS builds, and the phone chart;
- alerts, push notifications, email and summaries;
- the news screen (needs Phase 3);
- registering the first account in the web app;
- working offline.
