# React Native Web, from zero: how the Aurum app skeleton works

This tutorial is for someone who knows some JavaScript but has never used React Native Web, Expo,
Expo Router or Redux. It walks through every file in the app skeleton (item 2 of
`ops/phase-4-todo.md`), one at a time, and explains what each line is for. Sections 16 to 19 then add
signing in and out (item 3) on top of it. Section 20 adds the live connection (item 4), which brings
each new gold price from the server as soon as the server has it. Section 21 draws the dashboard
(item 5): the live price, its six moves, and the recent big moves. Section 22 adds the chart
(item 6), section 23 the explanations (item 7), and section 24 the economic figures, the Admin's
user screen and changing your own password (items 8 and 9).

By the end you should be able to answer three questions:

1. What happens, step by step, when someone opens the Aurum web app in a browser, signs in, gets
   live prices, and signs out?
2. Where does each kind of code live, and why there?
3. Where do you add the next screen, the next piece of saved state, and the next call to the server?

---

## Contents

1. [The tools, in one page](#1-the-tools-in-one-page)
2. [What changed, at a glance](#2-what-changed-at-a-glance)
3. [The packages that were added](#3-the-packages-that-were-added)
4. [`app.json`: telling Expo about the router](#4-appjson-telling-expo-about-the-router)
5. [The front door: `expo-router/entry` replaces `App.tsx` and `index.ts`](#5-the-front-door-expo-routerentry-replaces-apptsx-and-indexts)
6. [Screens are files: how Expo Router turns folders into web addresses](#6-screens-are-files-how-expo-router-turns-folders-into-web-addresses)
7. [The root layout: the frame around every screen](#7-the-root-layout-the-frame-around-every-screen)
8. [The `(signed-in)` group: keeping people out until they sign in](#8-the-signed-in-group-keeping-people-out-until-they-sign-in)
9. [Redux in plain English](#9-redux-in-plain-english)
10. [The auth slice: where the sign-in token lives](#10-the-auth-slice-where-the-sign-in-token-lives)
11. [The store: putting the pieces together](#11-the-store-putting-the-pieces-together)
12. [The typed hooks: `useAppSelector` and `useAppDispatch`](#12-the-typed-hooks-useappselector-and-useappdispatch)
13. [`services/api.ts`: one place that talks to the server](#13-servicesapits-one-place-that-talks-to-the-server)
14. [`.env.development`: where the server lives](#14-envdevelopment-where-the-server-lives)
15. [The models: TypeScript copies of the server's data](#15-the-models-typescript-copies-of-the-servers-data)
16. [`authApi.ts`: the three sign-in calls](#16-authapits-the-three-sign-in-calls)
17. [The sign-in screen](#17-the-sign-in-screen)
18. [Keeping the token between visits: `localStorage` and a listener](#18-keeping-the-token-between-visits-localstorage-and-a-listener)
19. [The header: who's signed in, and signing out](#19-the-header-whos-signed-in-and-signing-out)
20. [The live connection: prices sent by the server](#20-the-live-connection-prices-sent-by-the-server)
21. [The dashboard: the price and its moves on screen](#21-the-dashboard-the-price-and-its-moves-on-screen)
22. [The chart: the price over time](#22-the-chart-the-price-over-time)
23. [Explanations: why the price moved](#23-explanations-why-the-price-moved)
24. [Economic figures, users and your account](#24-economic-figures-users-and-your-account)
25. [The whole journey, start to finish](#25-the-whole-journey-start-to-finish)
26. [Running it](#26-running-it)
27. [What is not built yet](#27-what-is-not-built-yet)
28. [How to add the next thing](#28-how-to-add-the-next-thing)
29. [Words used in this tutorial](#29-words-used-in-this-tutorial)

---

## 1. The tools, in one page

The app is built from five tools stacked on top of each other. Each one solves one problem.

| Tool | The problem it solves |
|---|---|
| **React** | Building a screen out of small reusable pieces, called *components*. A component is a function that returns what should be on the screen. When its data changes, React redraws only what changed. |
| **React Native** | Using React to build real iPhone and Android apps. Instead of HTML tags like `<div>` and `<span>`, you write `<View>` and `<Text>`, and React Native turns them into the phone's own buttons, text and boxes. |
| **React Native Web** | Running that same React Native code in a web browser. It turns `<View>` into a `<div>`, `<Text>` into text in the page, and React Native's styles into ordinary CSS (Cascading Style Sheets). |
| **Expo** | A toolkit around React Native. It builds, bundles and serves the app, so you don't have to set up the build yourself. `expo start --web` runs the app in a browser; `expo export --platform web` builds the files a web server hands out. |
| **Expo Router** | Deciding which screen to show for which web address. Each file in the `app/app/` folder becomes a screen at an address that matches its file name. |

On top of those, two more tools look after the app's data:

| Tool | The problem it solves |
|---|---|
| **Redux Toolkit** | Keeping data that many screens need (like "is someone signed in?") in one shared place, called the *store*, instead of passing it from component to component. |
| **RTK Query** | Part of Redux Toolkit (RTK is short for Redux Toolkit). It fetches data from the server, keeps a copy so the same request isn't sent twice, and tells screens when the data arrives. |

The key idea of React Native Web: **you never write HTML**. You write React Native components, and
React Native Web turns them into HTML when the app runs in a browser. The same code could later run
on a phone with no changes. That is why the files below use `View` and `Text` from `react-native`,
not `div` and `p`.

Here is what that looks like for the disclaimer at the bottom of every screen:

```tsx
// What the code says (app/app/_layout.tsx)
<Text style={styles.disclaimer}>Aurum is an information and analysis product. …</Text>

// Roughly what the browser receives (React Native Web makes up the class names)
<div dir="auto" class="css-text-146c3p1 r-padding-12 r-fontSize-11 …">Aurum is an information …</div>
```

---

## 2. What changed, at a glance

This section shows `app/` before Phase 4's item 2 and as it is today. "Item" numbers refer to
`ops/phase-4-todo.md`. In the tree, NEW, CHANGED and DELETED mean item 2 did it; a later item is
named.

Before item 2, `app/` was an empty shell. `index.ts` started the app, and `App.tsx` drew one
placeholder screen showing a summary of made-up price data. (That data's generator, `src/fixture/`,
has since been deleted.)

Item 2 added the skeleton every later screen hangs off: a router, a sign-in
check, a shared store, a single way to call the server, and TypeScript types that match the
server's data. Items 3 to 9 then added the screens.

```text
app/
├── Dockerfile, nginx.conf                 build the app and serve it in the web container (D-41)
├── .env.development                 NEW   the server's address while developing
├── app.json                         CHANGED  turns on Expo Router
├── package.json                     CHANGED  new packages, new starting point
├── babel.config.js                  ITEM 4   lets the tests read TypeScript
├── jest.setup.js                    ITEM 4   runs before every test file
├── App.tsx                          DELETED  replaced by the router
├── index.ts                         DELETED  replaced by the router
│
├── app/                             NEW   every file here is a screen or a layout
│   ├── _layout.tsx                        the frame around every screen
│   ├── index.tsx                          sends / to /dashboard
│   ├── sign-in.tsx                        the address /sign-in; the screen is in src/screens/
│   └── (signed-in)/                       screens that need a signed-in user
│       ├── _layout.tsx                    sends you to /sign-in if you're not signed in;
│       │                                  since item 3, also the header with Sign out
│       ├── dashboard.tsx                  the address /dashboard; the screen is in src/screens/
│       ├── explanations/                  /explanations and /explanations/<id> (item 7)
│       ├── macro.tsx                      /macro, the economic figures (item 8)
│       ├── users.tsx                      /users, Admins only (item 9)
│       └── account.tsx                    /account, your own profile and password (item 9)
│
└── src/
    ├── screens/                     what each screen draws
    │   ├── SignIn.tsx                     the sign-in form (item 3)
    │   ├── Dashboard.tsx                  the dashboard: price, chart, moves (items 5 to 7)
    │   ├── Explanations.tsx               the explanation list (item 7)
    │   ├── Explanation.tsx                one explanation (item 7)
    │   ├── Macro.tsx                      the economic figures (item 8)
    │   ├── Users.tsx                      the Admin's user screen (item 9)
    │   ├── Account.tsx                    edit your profile, change your own password (item 9)
    │   └── Setup.tsx                      the first-login form, shown by the layout (section 24)
    ├── store/aurumStore.ts          NEW   the Redux store
    ├── features/auth/authSlice.ts   NEW   the sign-in token
    ├── features/auth/authApi.ts     ITEM 3   the sign-in, sign-out and "who am I" calls
    ├── features/live/               ITEM 4   the live connection and the latest price (section 20)
    ├── features/prices/             ITEM 5-6 the moves and history calls, and the chart (sections 21, 22)
    ├── features/explanations/       ITEM 7   the explanation calls (section 23)
    ├── features/macro/              ITEM 8   the economic-figures call (section 24)
    ├── features/users/              ITEM 9   the user list and the Admin's changes (section 24)
    ├── hooks/
    │   ├── useAppSelector.ts        NEW   read from the store, with types
    │   └── useAppDispatch.ts        NEW   send changes to the store, with types
    ├── services/api.ts              NEW   the one place that calls the server
    └── models/                      NEW   TypeScript copies of the server's data
        ├── common/      ApiResponse, CursorPage
        ├── prices/      LivePriceDto, PriceTickDto, PriceEventDto, PriceUpdate (item 4)
        ├── explanations/ ExplanationListItemDto, ExplanationDto, ExplanationReady (item 4)
        ├── macro/       MacroFigureDto
        ├── sessions/    SessionDto (item 3)
        └── users/       UserDto, UserProfileDto
```

One thing that trips people up: there are **two folders called `app`**. The outer `app/` is the
whole front-end project. The inner `app/app/` is the folder Expo Router reads screens from. Expo
Router insists on that name, so it can't be renamed to something clearer.

The rest of the code (screens, state, server calls, types) lives in `app/src/`, outside the router's
folder. That matters: Expo Router treats every file in `app/app/` as a screen, so a helper file put
there by mistake would become a web address.

---

## 3. The packages that were added

`app/package.json` lists the libraries the app depends on. These were added:

```jsonc
// app/package.json, "dependencies"
"@reduxjs/toolkit": "^2.16.0",             // Redux Toolkit, including RTK Query
"react-redux": "^9.3.2",                   // connects Redux to React components
"expo-router": "~57.0.32",                 // the file-based router
"expo-constants": "~57.0.25",              // Expo Router needs it: reads app.json while running
"expo-linking": "~57.0.14",                // Expo Router needs it: turns web addresses into screens
"react-native-safe-area-context": "~5.7.0",// Expo Router needs it: keeps content clear of a phone's notch
"react-native-screens": "~4.26.0",         // Expo Router needs it: native screen containers on phones
```

Of these seven, only the first three are used directly by Aurum's code. The other four are there because Expo
Router needs them to be installed; Aurum's code never imports them.

Item 4 added the live connection's library, and the tools that run the tests:

```jsonc
// app/package.json, "dependencies"
"@microsoft/signalr": "^11.0.0",           // the official browser side of the server's SignalR hub

// app/package.json, "devDependencies" (needed to develop, not shipped in the built app)
"jest": "~29.7.0",                         // runs the tests
"jest-expo": "~57.0.6",                    // Jest settings that match Expo's build
"@types/jest": "29.5.14",                  // tells TypeScript what test, expect and jest are
```

Item 6 added the chart's library:

```jsonc
// app/package.json, "dependencies"
"lightweight-charts": "^5.2.1",            // draws the price chart, web only (section 22)
```

`react-native-gesture-handler` and `react-native-reanimated` are also in the file. No code uses them
yet. They stay for a phone chart you can drag and zoom (`app/README.md`).

**What the version symbols mean:**

- `^2.16.0` (caret) allows any newer `2.x.x` version, but never `3.0.0`.
- `~57.0.32` (tilde) allows only newer `57.0.x` versions. Expo packages use the tilde because each
  Expo release is tested against one exact set of versions. Mixing versions from different Expo
  releases causes hard-to-find errors.

`pnpm-lock.yaml` also changed. It records the exact version of every package that was installed,
including the packages those packages depend on. It is written by `pnpm install`, never by hand.
Because it is committed, `pnpm install --frozen-lockfile` in the `Dockerfile` installs exactly the same
versions every time.

One more line changed in `package.json`, covered in section 5:

```jsonc
// BEFORE
"main": "index.ts",
// AFTER
"main": "expo-router/entry",
```

---

## 4. `app.json`: telling Expo about the router

`app/app.json` holds settings Expo reads when it builds the app. Three settings were added:

```jsonc
// app/app.json
"web": {
  "favicon": "./assets/favicon.png",
  "output": "single"            // NEW
},
"plugins": [
  "expo-router"                 // NEW
],
"scheme": "aurum"               // NEW
```

**`"output": "single"`** tells Expo to build the web app as one `index.html` page plus JavaScript
files. The JavaScript then decides which screen to draw by reading the address in the browser.
This is called a *single-page app*.

The other choice, `"static"`, would build a separate HTML file for every screen ahead of time. I
chose `"single"` because every Aurum screen needs a signed-in user and live data, so there's nothing
useful to prepare ahead of time.

This setting is why `app/nginx.conf` has this rule:

```nginx
# app/nginx.conf
# Screen addresses such as /explanations/12 aren't files: index.html loads, and the router picks the screen.
location / {
    try_files $uri /index.html;
}
```

If someone opens `/explanations/12` directly, there is no file by that name on the server. Without
this rule they would get a "404 not found" page. With it, the server sends `index.html`, the
JavaScript loads, Expo Router reads `/explanations/12` from the address bar, and draws that screen.

**`"plugins": ["expo-router"]`** lets Expo Router change the app's build settings, mainly for the
phone versions. On the web it has little effect, but Expo Router's setup instructions require it.

**`"scheme": "aurum"`** gives the phone app its own kind of link, `aurum://`, the way `mailto:`
opens a mail app. A link like `aurum://explanations/12` would open the phone app on that screen.
The web app doesn't use it, but Expo Router warns when it's missing.

---

## 5. The front door: `expo-router/entry` replaces `App.tsx` and `index.ts`

Every app needs one starting point: the first file that runs. `"main"` in `package.json` names it.

**Before**, the starting point was `index.ts`:

```ts
// app/index.ts (deleted)
import { registerRootComponent } from 'expo';
import App from './App';

registerRootComponent(App);   // "App is the top of the app: draw it first"
```

And `App.tsx` was the only screen there was. Every visitor saw the same thing, whatever the address.

**After**, the starting point is `expo-router/entry`, a file inside the Expo Router package. It does
the same job as the old `index.ts`, but instead of drawing one fixed component it:

1. Reads every file in `app/app/`.
2. Builds a list of screens and the addresses they answer to.
3. Looks at the address the browser is on.
4. Draws the matching screen, inside its layouts (section 7).

So `App.tsx` and `index.ts` were deleted, not moved. Their job is now done by the router.
The made-up price generator that `App.tsx` used, `src/fixture/`, has been deleted too: nothing uses it.

---

## 6. Screens are files: how Expo Router turns folders into web addresses

This is the most important idea in Expo Router: **the folder layout is the list of screens**. There
is no separate file listing the addresses.

| File | Address it answers to | What it is |
|---|---|---|
| `app/app/_layout.tsx` | (none) | The frame around every screen |
| `app/app/index.tsx` | `/` | Sends you on to `/dashboard` |
| `app/app/sign-in.tsx` | `/sign-in` | The sign-in screen |
| `app/app/(signed-in)/_layout.tsx` | (none) | The frame around signed-in screens |
| `app/app/(signed-in)/dashboard.tsx` | `/dashboard` | The dashboard |
| `app/app/(signed-in)/explanations/index.tsx` | `/explanations` | The list of explanations |
| `app/app/(signed-in)/explanations/[id].tsx` | `/explanations/<id>` | One explanation; `[id]` stands for its number (section 28) |
| `app/app/(signed-in)/macro.tsx` | `/macro` | The economic figures |
| `app/app/(signed-in)/users.tsx` | `/users` | The user list, for Admins only |
| `app/app/(signed-in)/account.tsx` | `/account` | Changing your own password |

Three naming rules explain that table:

1. **A normal file name becomes part of the address.** `sign-in.tsx` answers to `/sign-in`.
2. **`index.tsx` answers to its folder's own address.** In the top folder, that's `/`, just like
   `index.html` on a normal website.
3. **A file named `_layout.tsx` is not a screen.** It wraps every screen in its folder and in the
   folders below it. Think of it as a picture frame: the frame stays, the picture inside changes.

And one rule about folders:

4. **A folder name in brackets, like `(signed-in)`, is left out of the address.** It is called a
   *group*. It exists only to give a set of screens a shared layout. That's why
   `(signed-in)/dashboard.tsx` answers to `/dashboard`, not `/signed-in/dashboard`.

**The files in `app/app/` only set the addresses.** What a screen draws lives in `app/src/screens/`,
under a name that says what it is. The route file passes that screen on to the router in one line:

```tsx
// app/app/(signed-in)/dashboard.tsx
export { default } from '../../src/screens/Dashboard';   // hand the router this screen
```

```tsx
// app/src/screens/Dashboard.tsx
import { Text } from 'react-native';

export default function Dashboard() {    // "export default" is how the router finds it
  return <Text>Dashboard</Text>;         // item 2's placeholder; item 5 replaced it (section 21)
}
```

`sign-in.tsx` does the same for `src/screens/SignIn.tsx`. Every route file must have a `default`
export, which is the component the router draws.

The dashboard's address is `/dashboard`, so something must still answer to `/`. That is all
`index.tsx` does:

```tsx
// app/app/index.tsx
import { Redirect } from 'expo-router';

export default function Index() {
  return <Redirect href="/dashboard" />;
}
```

If you're signed out, `/dashboard` then sends you on to `/sign-in` (section 8).

The `_layout.tsx` files stay whole in `app/app/`. They are frames around screens, not screens.

Both screens were placeholders on purpose: item 2 built the skeleton only. Item 3 replaced
the sign-in one with the real form (section 17). Item 5 replaced the dashboard (section 21).

---

## 7. The root layout: the frame around every screen

`app/app/_layout.tsx` sits at the top of the router's folder, so it wraps **every** screen in the
app. It does two jobs: it makes the Redux store available everywhere, and it shows the financial
disclaimer on every screen.

```tsx
// app/app/_layout.tsx
import { Slot } from 'expo-router';
import { StyleSheet, Text, View } from 'react-native';
import { Provider } from 'react-redux';
import { store } from '../src/store/aurumStore';

export default function RootLayout() {
  return (
    <Provider store={store}>                    {/* 1. every component below can reach the store */}
      <View style={styles.root}>                {/* 2. a box filling the whole window */}
        <View style={styles.screen}>            {/* 3. a box taking all the space the disclaimer doesn't */}
          <Slot />                              {/* 4. the current screen is drawn here */}
        </View>
        <Text style={styles.disclaimer}>        {/* 5. the disclaimer, under every screen */}
          Aurum is an information and analysis product. All AI explanations, price analysis, news
          summaries and explanations of causes are for education and information only, and are not
          financial advice.
        </Text>
      </View>
    </Provider>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#fff' },
  screen: { flex: 1 },
  disclaimer: { padding: 12, fontSize: 11, color: '#555', borderTopWidth: 1, borderTopColor: '#ddd' },
});
```

Taking each numbered line in turn:

**1. `<Provider store={store}>`.** `Provider` comes from `react-redux`. It makes the store reachable
by every component inside it, however deep. Because it's in the top layout, that means every screen.
Without it, `useAppSelector` (section 12) would throw an error saying it can't find a store.

**2 and 3. `<View>` with `flex: 1`.** A `View` is React Native's basic box; on the web it becomes a
`<div>`. `flex: 1` means "grow to fill the space your parent has left". React Native lays out
every `View` as a *flexbox* (a CSS layout mode that stacks children in a row or column) going top to
bottom by default. So the outer box fills the window, the inner `screen` box grows to fill
everything except the disclaimer, and the disclaimer sits at the bottom at its natural height.

```text
┌──────────────────────────────┐  ← root      (flex: 1, fills the window)
│ ┌──────────────────────────┐ │
│ │                          │ │  ← screen    (flex: 1, takes the spare space)
│ │      <Slot />            │ │
│ │  (sign-in or dashboard)  │ │
│ │                          │ │
│ └──────────────────────────┘ │
│ ──────────────────────────── │  ← borderTop on the disclaimer
│ Aurum is an information …    │  ← disclaimer (its natural height)
└──────────────────────────────┘
```

**4. `<Slot />`.** `Slot` comes from Expo Router. It marks the spot where the current screen (or the
next layout down) is drawn. When the address changes from `/sign-in` to `/dashboard`, only what's inside the
`Slot` changes; the disclaimer stays put.

Expo Router also offers `Stack` and `Tabs` in place of `Slot`. They add a header bar with a back
button, or a row of tabs. `Slot` adds nothing at all, which suits a web app, where the browser
already has a back button.

**5. The disclaimer.** Business rule BR-12 says the financial disclaimer must appear on every
screen. Putting it in the top layout means no screen can forget it, and no future screen has to do
anything to get it.

**`StyleSheet.create`.** React Native has no CSS files. Styles are JavaScript objects, written in
camelCase (`backgroundColor`, not `background-color`), with numbers meaning pixels.
`StyleSheet.create` checks them and, on the web, React Native Web turns them into real CSS classes.

---

## 8. The `(signed-in)` group: keeping people out until they sign in

Every Aurum screen except sign-in needs a signed-in user (decision D-31). Rather than check in every
screen, the check lives once, in the layout of the `(signed-in)` group. This is the version item 2
wrote; item 3 added a header to it (section 19), and the check works the same way:

```tsx
// app/app/(signed-in)/_layout.tsx
import { Redirect, Slot } from 'expo-router';
import { useAppSelector } from '../../src/hooks/useAppSelector';

export default function SignedInLayout() {
  const token = useAppSelector((state) => state.auth.token);   // read the token from the store
  if (!token) return <Redirect href="/sign-in" />;              // none? go to the sign-in screen
  return <Slot />;                                              // otherwise draw the screen
}
```

**How it works:**

- `useAppSelector` reads the sign-in token from the Redux store (sections 10 and 12).
- If there is no token, the layout returns `<Redirect href="/sign-in" />`. `Redirect` is a component
  from Expo Router. When it's drawn, it changes the address to `/sign-in`, and the router draws that
  screen instead.
- If there is a token, the layout returns `<Slot />`, and the requested screen is drawn.

Because every screen in `(signed-in)/` is wrapped by this layout, **any screen added to that folder
is protected automatically**.

**Why `sign-in.tsx` is outside the group.** If the sign-in screen were inside `(signed-in)/`, the
layout would send a signed-out user to `/sign-in`, which is inside the group, so the layout would
send them to `/sign-in` again, forever. Keeping it outside breaks that loop.

**It also reacts to signing out.** `useAppSelector` makes the layout redraw whenever the token
changes. So if the token is cleared while someone is on the dashboard (for example because the
server answered "401 Unauthorized", see section 13), the layout redraws, finds no token, and sends
them to `/sign-in`. No screen has to handle that itself.

**This is not security.** Hiding a screen in the browser only stops honest users from seeing an
empty page. The real protection is on the server: every endpoint refuses a request without a valid
token (D-31). The browser check is there so the user sees a sign-in screen instead of a page of
errors.

---

## 9. Redux in plain English

Sections 10 to 13 use Redux, so here is the whole idea in one place.

**The problem.** Some data is needed by many screens: is someone signed in, and with which token?
React's own way to share data is to pass it down from parent to child, which gets messy when ten
screens need it.

**The fix.** Keep shared data in one object, the *store*, outside every component. Any component
can read from it. Nothing changes it directly. To change it, you send it an *action*: a small
object describing what happened, like `{ type: 'auth/signedOut' }`. A *reducer*, a function you
write, takes the current data and the action and returns the new data.

```text
    component                     store                         component
 ┌────────────┐  dispatch    ┌─────────────────┐   select    ┌────────────┐
 │ sign-out   │ ───────────▶ │ reducer:        │ ──────────▶ │ (signed-in)│
 │ button     │  action:     │ token = null    │  token is   │ layout     │
 │            │  signedOut   │                 │  now null   │ → redirect │
 └────────────┘              └─────────────────┘             └────────────┘
```

The vocabulary:

| Word | Meaning |
|---|---|
| **store** | The one object holding the app's shared data. |
| **state** | The data inside the store at this moment. |
| **action** | A small object saying what happened, e.g. "the user signed out". |
| **dispatch** | Send an action to the store. |
| **reducer** | A function that takes the current state and an action, and returns the new state. |
| **slice** | One area of the state (here, `auth`), with its reducers and actions defined together. |
| **selector** | A function that picks one value out of the state, e.g. `(state) => state.auth.token`. |

Why bother, instead of a plain global variable? Because the store tells React when data changes.
Every component that selected `state.auth.token` is redrawn when the token changes, and no others.
A plain variable would change silently and the screen would show old data.

---

## 10. The auth slice: where the sign-in token lives

```ts
// app/src/features/auth/authSlice.ts
import { createSlice } from '@reduxjs/toolkit';

interface AuthState {
  token: string | null;            // the sign-in token, or null when signed out
}

const initialState: AuthState = { token: null };   // the app starts signed out

const authSlice = createSlice({
  name: 'auth',                    // action names start with "auth/"
  initialState,
  reducers: {
    signedOut: (state) => {
      state.token = null;          // looks like a change in place; see below
    },
  },
});

export const { signedOut } = authSlice.actions;   // the action, for others to dispatch
export default authSlice.reducer;                 // the reducer, for the store
```

**`createSlice`** is the Redux Toolkit function that builds a slice. From one object it produces:

- `authSlice.reducer`, the function the store calls to update the `auth` part of the state.
- `authSlice.actions.signedOut`, a function that builds the action `{ type: 'auth/signedOut' }`.
  Calling `dispatch(signedOut())` sends it.

**`state.token = null` looks like it changes the data in place, which Redux normally forbids.**
Redux needs a new object each time, so it can tell something changed. Redux Toolkit uses a library
called Immer behind the scenes: you write code that looks like it changes `state`, and Immer
records those changes and builds a new object from them. Outside a `createSlice` reducer, this
doesn't work; elsewhere, never change state directly.

**The action is named `signedOut`, in the past tense.** It describes something that happened ("the
user signed out"), not an order ("clear the token"). That's the habit `docs/best-practices-redux.md`
recommends: several slices may want to react to the same event, and a past-tense name reads right
for all of them.

**The `signedIn` action came with item 3.** Item 2 had only `signedOut`, so the token was always
`null`. Item 3 added the action that stores the token after a successful sign-in:

```ts
// app/src/features/auth/authSlice.ts (item 3)
import { createSlice, type PayloadAction } from '@reduxjs/toolkit';

reducers: {
  signedIn: (state, action: PayloadAction<string>) => {
    state.token = action.payload;      // the token the server sent back
  },
  signedOut: (state) => {
    state.token = null;
  },
},

export const { signedIn, signedOut } = authSlice.actions;
```

`PayloadAction<string>` is the type of an action that carries a value, here the token.
`signedIn('abc')` builds `{ type: 'auth/signedIn', payload: 'abc' }`, and the reducer reads
`action.payload`.

The slice still only changes the state. Saving the token in the browser happens elsewhere (section
18), because a reducer must not do anything but work out the new state.

---

## 11. The store: putting the pieces together

```ts
// app/src/store/aurumStore.ts
import { configureStore } from '@reduxjs/toolkit';
import authReducer from '../features/auth/authSlice';
import { apiSlice } from '../services/api';

export const store = configureStore({
  reducer: {
    auth: authReducer,                          // state.auth  → the sign-in token
    [apiSlice.reducerPath]: apiSlice.reducer,   // state.api   → RTK Query's saved server answers
  },
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware().concat(apiSlice.middleware),  // lets RTK Query do its work
});

export type RootState = ReturnType<typeof store.getState>;  // the shape of the whole state
export type AppDispatch = typeof store.dispatch;            // the type of dispatch
```

This is item 2's version. Item 3 added two things to this file: reading the saved token when the app
starts, and a listener that saves and removes it (section 18). Item 4 wrapped it all in a
`makeStore` function and added the live connection. Section 20 shows the file as it is now.

**`configureStore`** builds the store. Each key in `reducer` becomes one area of the state, handled
by its reducer. So the state looks like this:

```ts
{
  auth: { token: null },
  api:  { queries: {}, mutations: {}, … },   // managed by RTK Query; never edit by hand
}
```

**`[apiSlice.reducerPath]`** uses square brackets to take the key from a variable. `reducerPath` is
`'api'` (set in `services/api.ts`), so this is the same as writing `api: apiSlice.reducer`. Using
the variable means the name is written in one place only.

**`middleware`** is code that sees every action before it reaches the reducers. Redux Toolkit adds
some useful checks by default (for example, a warning if state is changed outside a reducer).
`.concat(apiSlice.middleware)` adds RTK Query's own: it starts fetches, re-fetches when needed, and
throws away saved answers nobody is using any more. Without it, RTK Query would never send a
request.

**The two `export type` lines** work out TypeScript types from the store itself, instead of writing
them out by hand:

- `RootState` is "whatever `store.getState()` returns". Add a new slice, and `RootState` picks it up
  with no extra work.
- `AppDispatch` is the exact type of `store.dispatch`, which knows about RTK Query's extra abilities.

`ReturnType<…>` and `typeof …` are TypeScript features. `typeof store.getState` means "the type of
that function", and `ReturnType` takes a function type and gives back the type of what it returns.

---

## 12. The typed hooks: `useAppSelector` and `useAppDispatch`

`react-redux` provides `useSelector` (read from the store) and `useDispatch` (send an action). On
their own they don't know the shape of Aurum's state, so TypeScript can't check what you write.

The two hook files fix that once:

```ts
// app/src/hooks/useAppSelector.ts
import { useSelector } from 'react-redux';
import type { RootState } from '../store/aurumStore';

export const useAppSelector = useSelector.withTypes<RootState>();
```

```ts
// app/src/hooks/useAppDispatch.ts
import { useDispatch } from 'react-redux';
import type { AppDispatch } from '../store/aurumStore';

export const useAppDispatch = useDispatch.withTypes<AppDispatch>();
```

A *hook* is a React function whose name starts with `use`. Hooks can only be called inside a
component, and they let the component use React features, here, the store.

**`.withTypes<…>()`** returns a copy of the hook that already knows the type. Compare:

```tsx
// Without the typed hook: TypeScript doesn't know what "state" holds
const token = useSelector((state) => state.auth.token);         // error: state is 'unknown'

// With it: TypeScript knows state.auth.token is string | null, and catches typos
const token = useAppSelector((state) => state.auth.token);      // OK
const token = useAppSelector((state) => state.auth.tokn);       // error: no 'tokn' on AuthState
```

**The rule:** in Aurum's code, always use `useAppSelector` and `useAppDispatch`, never the plain
`useSelector` and `useDispatch` (`docs/best-practices-redux.md`, section 2.2).

**`import type`** imports only the type, not any code. TypeScript removes the line entirely when it
builds the JavaScript. That matters here: `services/api.ts` needs the `RootState` type from the
store, and the store imports `services/api.ts`. If both imported real code from each other, one
of them would load before the other was ready. Because one side imports only a type, there's no
loop at run time.

---

## 13. `services/api.ts`: one place that talks to the server

Every request from the app to the Aurum server goes through this file. It does three things:

1. Puts `/api/v1` in front of every address, so the code asks for `/events`, not the full address.
2. Adds the sign-in token to every request.
3. Signs the user out when the server answers "401 Unauthorized" to someone who was signed in.

```ts
// app/src/services/api.ts
import { createApi, fetchBaseQuery } from '@reduxjs/toolkit/query/react';
import type { BaseQueryFn, FetchArgs, FetchBaseQueryError } from '@reduxjs/toolkit/query';
import { signedOut } from '../features/auth/authSlice';
import type { RootState } from '../store/aurumStore';

// Step 1: the basic request sender.
const rawBaseQuery = fetchBaseQuery({
  baseUrl: `${process.env.EXPO_PUBLIC_API_URL ?? ''}/api/v1`,
  prepareHeaders: (headers, { getState }) => {
    const token = (getState() as RootState).auth.token;
    if (token) headers.set('Authorization', `Bearer ${token}`);
    return headers;
  },
});

// Step 2: wrap it, so a 401 signs out a signed-in user.
const baseQuery: BaseQueryFn<string | FetchArgs, unknown, FetchBaseQueryError> = async (
  args,
  api,
  extraOptions,
) => {
  const result = await rawBaseQuery(args, api, extraOptions);
  const wasSignedIn = (api.getState() as RootState).auth.token !== null;
  if (result.error?.status === 401 && wasSignedIn) api.dispatch(signedOut());
  return result;
};

// Step 3: the API object that endpoints will be added to.
export const apiSlice = createApi({
  reducerPath: 'api',
  baseQuery,
  tagTypes: ['Explanation', 'PriceEvent', 'User'],   // added by items 4, 5 and 9
  endpoints: () => ({}),
});
```

### Step 1: `fetchBaseQuery`, the basic request sender

`fetchBaseQuery` is a small wrapper around the browser's built-in `fetch` function. You give it
settings once, and it uses them for every request.

**`baseUrl`** is put in front of every address. It's built from two parts:

- `process.env.EXPO_PUBLIC_API_URL` is the server's address, read from an environment file
  (section 14). While developing it's `http://localhost:8080`.
- `?? ''` means "if that's missing, use an empty string instead". `??` is JavaScript's
  "use the right side if the left side is `null` or `undefined`".

So the base is either `http://localhost:8080/api/v1` (while developing) or `/api/v1` (in the built
app). An address starting with `/` and no server name means "the same server this page came from".
Section 25 shows why both are right.

**`prepareHeaders`** runs just before each request is sent. It gets the request's headers and a
`getState` function that reads the Redux store.

- `getState() as RootState` reads the store. The `as RootState` tells TypeScript the shape, because
  RTK Query can't know it at this point.
- If there's a token, it adds the header `Authorization: Bearer <token>`. That's the standard way to
  send a sign-in token over HTTP. "Bearer" means "whoever holds this token is allowed in".
- If there's no token, no header is added. The server will answer 401 to anything except sign-in.

### Step 2: the wrapper that signs out on a 401

The server answers **401 Unauthorized** when the token is missing, expired, or belongs to a session
that has been ended, for example because an admin locked the account. Phase 4's security finding 7
says: "A 401 at any point means signed out." The app must not keep showing screens as if nothing
happened.

The wrapper is a function with the same shape as `rawBaseQuery`. It:

1. Sends the request using `rawBaseQuery`, and waits for the answer (`await`).
2. If the answer is an error with status 401, and the store holds a token, it dispatches
   `signedOut()`. That clears the token in the store, and the `(signed-in)` layout redirects to
   `/sign-in` (section 8).
3. Returns the answer.

`result.error?.status` uses `?.`, which means "if `result.error` is missing, stop and give
`undefined` instead of crashing". A successful answer has no `error`, so the check is false.

The long type, `BaseQueryFn<string | FetchArgs, unknown, FetchBaseQueryError>`, tells TypeScript
the wrapper takes the same input as `fetchBaseQuery` (an address, or an object with the address,
method and body), returns data of any shape, and returns errors in `fetchBaseQuery`'s format.

Doing this in one place means no screen ever needs its own "what if I'm signed out" code.

**A wrong password goes through here too, and must not sign anyone out.** The sign-in call answers
401 when it refuses, but nobody is signed in yet. That's what `wasSignedIn` checks. Without it,
`signedOut()` would run the listener that throws away every saved answer (section 18). That also
cancels any request still finishing, including the sign-in itself. The screen would get "Aborted"
instead of the 401, and say "Couldn't sign in. Check the server is running" to someone who mistyped
their password. `authApi.test.ts` checks that the 401 gets through.

### Step 3: `createApi`, the object endpoints hang off

`createApi` builds the RTK Query object that the store connected in section 11:

- `reducerPath: 'api'` is the key its data lives under in the store (`state.api`).
- `baseQuery` is the wrapper from step 2, so every endpoint gets the base address, the token and
  the 401 handling.
- `tagTypes` lists the labels a saved answer can carry. Marking a label out of date makes the answers
  that carry it load again. Section 20 shows the first use.
- `endpoints: () => ({})` is empty on purpose. Each later feature adds its own endpoints with
  `apiSlice.injectEndpoints(…)`, in its own file. Section 16 shows the first real one, and section
  28 shows how to add another.

---

## 14. `.env.development`: where the server lives

```bash
# app/.env.development
EXPO_PUBLIC_API_URL=http://localhost:8080
```

Expo reads `.env` files when it builds the app, and copies the values into the JavaScript.

- **The `EXPO_PUBLIC_` prefix is required.** Expo only copies variables with this prefix into the
  app. It's a safety catch: anything copied into the app can be read by anyone who opens the
  browser's developer tools, so you have to opt in. **Never put a secret in a variable with this
  prefix.** A server address is fine; a password or key is not.
- **`.development` in the name** means Expo loads this file only in development mode, which is what
  `pnpm web` (`expo start --web`) uses. `expo export`, which builds the files for the web
  container, runs in production mode and does not load it.
- **The value is fixed when the app is built**, not read when it runs. Changing the file means
  restarting `pnpm web`.

`http://localhost:8080` is where `docker compose up` makes the API available on your own machine
(`docker-compose.yml` maps port 8080 to `127.0.0.1:8080`).

---

## 15. The models: TypeScript copies of the server's data

The server sends JSON. The browser receives it as plain JavaScript objects with no type
information. The files in `app/src/models/` describe the shape of that JSON, so TypeScript can
check that screens use the fields correctly.

Each one is copied by hand from a C# class in the server, and each has a comment naming that class.
For example:

```ts
// app/src/models/prices/LivePriceDto.model.ts
/** Matches Aurum.App.DTOs.Prices.LivePriceDto */
export interface LivePriceDto {
  symbol: string;
  mid: number;
  bid: number | null;          // null when the price source didn't send one
  ask: number | null;
  observedAt: string;          // a date and time, sent as text
  receivedAt: string;
  sourceCode: string;
  isFallback: boolean;
  attemptedSources: string[];
  ageSeconds: number;
  isStale: boolean;
}
```

"DTO" stands for *data transfer object*: a class whose only job is to carry data between the server
and its callers. This one matches the answer of `/api/v1/price/live`. No screen uses it today, because
the live price arrives through the hub instead (section 20).

### How the C# names and types turn into TypeScript

| C# on the server | JSON on the wire | TypeScript here | Why |
|---|---|---|---|
| `public decimal Mid` | `"mid": 3320.5` | `mid: number` | ASP.NET Core writes property names in camelCase by default, and Aurum keeps that default. |
| `decimal? Bid` (can be missing) | `"bid": null` | `bid: number \| null` | A C# `?` type can be `null`. The `\|` means "either". |
| `DateTimeOffset ObservedAt` | `"observedAt": "2026-12-21T10:00:00+00:00"` | `observedAt: string` | JSON has no date type. Dates arrive as text; turn them into `Date` objects only where you need to. |
| `IReadOnlyList<string>` | `["GoldApi", "Fallback"]` | `string[]` | A list becomes an array. |
| `const string Up = "Up"` | `"Up"` | `'Up' \| 'Down'` | See below. |

### The status and role types

On the server, values like a move's direction or a user's role are plain text constants, not C#
enums:

```csharp
// src/Aurum.App.SharedKernel/Constants/PriceEventDirection.cs
public static class PriceEventDirection
{
    public const string Up = "Up";
    public const string Down = "Down";
}
```

So the JSON carries the text `"Up"` or `"Down"`. The TypeScript copy lists exactly those values:

```ts
// app/src/models/prices/PriceEventDto.model.ts
/** Matches Aurum.App.SharedKernel.Constants.PriceEventDirection */
export type PriceEventDirection = 'Up' | 'Down';
```

That's a *union of string literals*: a type that only accepts those exact strings. If a screen
writes `direction === 'up'` (lower case), TypeScript reports an error, because `'up'` can never
match. The same pattern is used for `ExplanationStatus`, `UserRole` and `UserStatus`.

### Reusing types

`ExplanationDto` is the full explanation; `ExplanationListItemDto` is the shorter version for lists.
The full one has every field of the short one, plus more. Instead of repeating them, the TypeScript
copy says so with `extends`:

```ts
// app/src/models/explanations/ExplanationDto.model.ts
export interface ExplanationDto extends ExplanationListItemDto {
  attempts: number;
  model: string | null;
  // … the extra fields only the full version has
  factors: ExplanationFactorDto[];
  sources: ExplanationSourceDto[];
}
```

### The two wrappers

`common/` holds two generic types. *Generic* means they hold "some other type", written `<T>`, that
is filled in where they're used.

```ts
// app/src/models/common/ApiResponse.model.ts
/** Matches Aurum.App.SharedKernel.Common.ApiResponse<T> */
export interface ApiResponse<T> {
  success: boolean;
  data: T | null;                               // the actual answer, e.g. a LivePriceDto
  message: string | null;
  statusCode: number;
  errors: Record<string, string[]> | null;      // field name → list of problems, for bad input
}
```

```ts
// app/src/models/common/CursorPage.model.ts
/** Matches Aurum.App.SharedKernel.Common.CursorPage<T> */
export interface CursorPage<T> {
  items: T[];                    // one page of results
  nextCursor: string | null;     // pass this back to get the next page; null on the last page
}
```

`ApiResponse<LivePriceDto>` means "a response whose `data` is a `LivePriceDto`".
`ApiResponse<CursorPage<PriceEventDto>>` means "a response whose `data` is one page of moves".

`Record<string, string[]>` is TypeScript for "an object whose keys are strings and whose values are
arrays of strings", for example `{ "userName": ["Required"] }`.

A *cursor* is a bookmark. The server returns a page of results and a `nextCursor`. To get the next
page, the app sends that cursor back. The app must treat it as a sealed value and never build one
itself: the server's comment says it's encoded so nobody depends on what's inside.

### Why copy by hand?

Tools exist that generate these types from the server automatically. I chose to copy them by hand:
there are twelve files, they change rarely, and the comment on each one makes it easy to check
against the C# class. **When a C# DTO changes, its TypeScript copy must be updated by hand too.**
Nothing checks this automatically. A field the server renamed will quietly arrive as `undefined`.

---

## 16. `authApi.ts`: the three sign-in calls

Item 3 added the app's first endpoints. They live in the auth feature's own file, as section 13
said they would:

```ts
// app/src/features/auth/authApi.ts
import { apiSlice } from '../../services/api';
import type { ApiResponse } from '../../models/common/ApiResponse.model';
import type { SessionDto } from '../../models/sessions/SessionDto.model';
import type { UserDto } from '../../models/users/UserDto.model';

export const authApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    signIn: build.mutation<ApiResponse<SessionDto>, { userName: string; password: string }>({
      query: (body) => ({ url: '/sessions', method: 'POST', body }),      // POST /api/v1/sessions
    }),
    signOut: build.mutation<ApiResponse<boolean>, void>({
      query: () => ({ url: '/sessions/current', method: 'DELETE' }),       // DELETE /api/v1/sessions/current
    }),
    getCurrentUser: build.query<ApiResponse<UserDto>, void>({
      query: () => '/users/me',                                            // GET /api/v1/users/me
      providesTags: ['User'],                                              // reloaded after setup or a profile change
    }),
  }),
});

export const { useSignInMutation, useSignOutMutation, useGetCurrentUserQuery } = authApi;
```

**Queries and mutations.** RTK Query has two kinds of endpoint:

| Kind | Used for | When it runs | Hook it makes |
|---|---|---|---|
| `build.query` | Reading data | As soon as a component uses the hook, and the answer is saved for others | `useGetCurrentUserQuery()` returns `{ data, isLoading, error }` |
| `build.mutation` | Changing something on the server | Only when you call the function the hook gives you | `useSignInMutation()` returns `[signIn, { isLoading }]` |

Signing in and out change the server's list of sessions, so they're mutations. "Who am I" only reads,
so it's a query.

**The two types in angle brackets** are what the server sends back, and what you pass in. For
`signIn`, the answer is an `ApiResponse<SessionDto>` and the input is a user name and a password.
`void` means "no input".

**`body`** is sent as JSON. RTK Query turns `{ userName: 'admin', password: '…' }` into the request
body and sets the `Content-Type: application/json` header itself.

**What the server sends back.** These come from `SessionsController` and `UsersController`:

| Call | Success | Refused |
|---|---|---|
| `POST /sessions` | 201, `data` is `{ token, expiresAt }` | 401 for every refusal (wrong name, wrong password, locked account), so the reply never says which. 400 if a field is empty. |
| `DELETE /sessions/current` | 200, `data` is `true` | 401 if the session has already ended |
| `GET /users/me` | 200, `data` is the `UserDto`: id, name, role, status, creation time, `mustChangePassword` and `profile` | 401 if the session has ended |

Item 3 also added a model file for the sign-in answer, `SessionDto`:

```ts
// app/src/models/sessions/SessionDto.model.ts
/** Matches Aurum.App.DTOs.Sessions.SessionDto */
export interface SessionDto {
  token: string;        // the secret that proves you're signed in
  expiresAt: string;    // when the session ends if no request arrives; each request moves it later
}
```

The app doesn't use `expiresAt`. The server decides when a session has ended, and says so with a 401.

---

## 17. The sign-in screen

The sign-in screen, `app/src/screens/SignIn.tsx`, is now a real form. The route file
`app/app/sign-in.tsx` only points to it (section 6). In full:

```tsx
// app/src/screens/SignIn.tsx
import { useState } from 'react';
import { Redirect } from 'expo-router';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSignInMutation } from '../features/auth/authApi';
import { signedIn } from '../features/auth/authSlice';
import { useAppDispatch } from '../hooks/useAppDispatch';
import { useAppSelector } from '../hooks/useAppSelector';

export default function SignIn() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const [signIn, { isLoading }] = useSignInMutation();
  const [userName, setUserName] = useState('');                 // what's typed in each box
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);      // the message under the boxes

  if (token) return <Redirect href="/dashboard" />;             // signed in? go to the dashboard

  const submit = async () => {
    setError(null);
    const result = await signIn({ userName, password });        // POST /api/v1/sessions
    if (result.data?.data) {
      dispatch(signedIn(result.data.data.token));               // store the token
      return;
    }
    const status = result.error && 'status' in result.error ? result.error.status : null;
    if (status === 401) setError('Wrong user name or password, or the account is locked.');
    else if (status === 400) setError('Enter a user name and a password.');
    else setError("Couldn't sign in. Check the server is running, then try again.");
  };

  return (
    <View style={styles.root}>
      <Text style={styles.title}>Sign in to Aurum</Text>
      <TextInput
        style={styles.input}
        placeholder="User name"
        value={userName}
        onChangeText={setUserName}
        autoCapitalize="none"
        autoComplete="username"
      />
      <TextInput
        style={styles.input}
        placeholder="Password"
        value={password}
        onChangeText={setPassword}
        secureTextEntry
        autoComplete="current-password"
        onSubmitEditing={submit}
      />
      {error && <Text style={styles.error}>{error}</Text>}
      <Pressable style={styles.button} onPress={submit} disabled={isLoading}>
        <Text style={styles.buttonText}>{isLoading ? 'Signing in…' : 'Sign in'}</Text>
      </Pressable>
    </View>
  );
}
```

(The styles at the bottom of the file are left out here.)

**`useState`** is React's own way for one component to remember a value between redraws. The form's
text and its error message are only needed on this screen, so they stay here and not in Redux
(`docs/best-practices-redux.md`, section 3.3). Calling a setter, such as `setUserName`, stores the
new value and redraws the screen.

**The inputs.** React Native has no `<input>` tag. `TextInput` is its text box, and on the web
React Native Web turns it into an `<input>`.

- `value` and `onChangeText` together make a *controlled input*: the box always shows what's in
  state, and every keystroke updates state.
- `secureTextEntry` hides the password as dots. On the web it becomes `type="password"`.
- `autoComplete` tells the browser which saved login to offer.
- `autoCapitalize="none"` stops phones capitalising the first letter of the user name.
- `onSubmitEditing` runs when Enter is pressed in the password box, so you don't have to click.

**`Pressable`** is React Native's clickable box; `onPress` runs on a click or a tap. `disabled`
stops a second click while the first sign-in is still being checked.

**`{error && <Text>…</Text>}`** draws the message only when `error` isn't `null`. It's the usual
React way to show something only sometimes.

**What `submit` does, step by step:**

1. Clears any old message.
2. Calls `signIn(…)`, the function `useSignInMutation` gave it, and waits for the answer. The result
   has either `data` (it worked) or `error` (it didn't). It never throws.
3. If it worked, `result.data.data` is the `SessionDto` (the first `data` is RTK Query's, the second
   is the one inside `ApiResponse`). It dispatches `signedIn(token)`.
4. If not, it picks a message from the status code. `'status' in result.error` is there because
   RTK Query has two kinds of error: an answer from the server (which has a `status`), and a crash
   in the app's own code (which doesn't).

**There's no "go to the dashboard" call.** After `signedIn`, the token is in the store. The screen
redraws, reaches `if (token) return <Redirect href="/dashboard" />`, and the router moves to `/dashboard`. The same
line sends someone who opens `/sign-in` while already signed in straight to the dashboard.

**The `if (token)` line comes after every hook.** React needs a component to call the same hooks,
in the same order, every time it draws. An early `return` above a `useState` would skip it on some
draws, and React would stop with an error.

**The first account is made with curl.** No screen can make it, because creating accounts on
`/users` (section 24) needs a signed-in Admin. So the first one is made once with curl, as before:

```bash
curl -X POST http://localhost:8080/api/v1/users \
  -H 'Content-Type: application/json' \
  -d '{"userName":"admin","password":"<a long password>"}'
```

The password needs at least 12 characters. The first account becomes the Admin. The root README has
the same command.

---

## 18. Keeping the token between visits: `localStorage` and a listener

Item 2 kept the token only in the store, so a page reload signed you out. Item 3 keeps it in the
browser's `localStorage`: a small store of text the browser keeps for each website, which survives
reloads and closing the tab. All of that code is in `store/aurumStore.ts`. This is item 3's version;
section 20 shows how item 4 changed it.

```ts
// app/src/store/aurumStore.ts
import { configureStore, createListenerMiddleware } from '@reduxjs/toolkit';
import authReducer, { signedIn, signedOut } from '../features/auth/authSlice';
import { apiSlice } from '../services/api';

const TOKEN_KEY = 'aurum.token';                                  // the name it's saved under

const listenerMiddleware = createListenerMiddleware();

listenerMiddleware.startListening({
  actionCreator: signedIn,                                        // after every signedIn…
  effect: (action) => localStorage.setItem(TOKEN_KEY, action.payload),   // …save the token
});

listenerMiddleware.startListening({
  actionCreator: signedOut,                                       // after every signedOut…
  effect: (_action, listenerApi) => {
    localStorage.removeItem(TOKEN_KEY);                           // …forget the token
    listenerApi.dispatch(apiSlice.util.resetApiState());          // …and every saved server answer
  },
});

export const store = configureStore({
  reducer: {
    auth: authReducer,
    [apiSlice.reducerPath]: apiSlice.reducer,
  },
  preloadedState: { auth: { token: localStorage.getItem(TOKEN_KEY) } },  // start with the saved token
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware().prepend(listenerMiddleware.middleware).concat(apiSlice.middleware),
});
```

**`localStorage`** has three calls used here: `setItem(name, text)`, `getItem(name)` (which gives
`null` if nothing is saved) and `removeItem(name)`. It only exists in browsers. That's fine while
the app is web-only; phones will use `expo-secure-store` instead (decision D-40).

**`preloadedState`** is the state the store starts with. Reading the saved token here means the very
first draw already knows whether someone is signed in. So a reload on the dashboard stays on the
dashboard, and doesn't flash the sign-in screen first. Item 4 replaced it with a `signedIn` sent as
the store is made, which does the same and also opens the live connection (section 20).

**A listener** is code that runs after a given action has gone through the reducers.
`createListenerMiddleware` makes the middleware, `startListening` adds a listener, and
`.prepend(…)` puts it into the store. This is the place for *side effects*: things an action
should cause beyond changing the state, like writing to `localStorage`. They don't belong in a
reducer, because a reducer must only work out the new state (section 10).

Doing it in a listener also means it happens however the action was sent. `signedOut` comes from
two places: the Sign out button (section 19) and the 401 wrapper (section 13). Each one only
dispatches `signedOut()`, and the listener does the rest. The live connection (section 20) never
dispatches it itself: when it loses the server, it asks `/users/me`, and a 401 there goes through
the same wrapper.

**`resetApiState()`** throws away every answer RTK Query has saved. Without it, the next person to
sign in on the same browser would briefly see the previous person's name, because RTK Query would
hand out its saved `/users/me` answer instead of asking again.

**The risk, written down in D-40.** Any script running in the page can read `localStorage`. If
someone managed to inject a script (an attack called *cross-site scripting*, or XSS), they could
copy the token. That's accepted for a single-user app. Eight hours with no request still ends the
session on the server (D-31), so a stolen token doesn't last forever.

---

## 19. The header: who's signed in, and signing out

The `(signed-in)` layout from section 8 now draws a header above every signed-in screen. It has links
to the screens, the user's name and role, and a Sign out link. Item 3 added the name and Sign out;
items 7 to 9 added the links:

```tsx
// app/app/(signed-in)/_layout.tsx
import { Link, Redirect, Slot } from 'expo-router';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useGetCurrentUserQuery, useSignOutMutation } from '../../src/features/auth/authApi';
import { signedOut } from '../../src/features/auth/authSlice';
import { useAppDispatch } from '../../src/hooks/useAppDispatch';
import { useAppSelector } from '../../src/hooks/useAppSelector';
import Setup from '../../src/screens/Setup';

export default function SignedInLayout() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const { data, isError, refetch } = useGetCurrentUserQuery(undefined, { skip: !token });   // GET /users/me
  const [signOut] = useSignOutMutation();

  if (!token) return <Redirect href="/sign-in" />;      // the same check as before

  const user = data?.data;                              // undefined until the answer arrives
  const profile = user?.profile;
  const name = profile ? profile.displayName || `${profile.firstName} ${profile.lastName}` : user?.userName;
  const ready = user && !user.mustChangePassword;       // false during first-login setup

  const onSignOut = async () => {
    await signOut();                                    // DELETE /sessions/current
    dispatch(signedOut());                              // then forget the token here
  };

  return (
    <View style={styles.root}>
      <View style={styles.header}>
        <View style={styles.nav}>
          {ready && (
            <>
              <Link href="/dashboard" style={styles.navLink}>Dashboard</Link>
              <Link href="/explanations" style={styles.navLink}>Explanations</Link>
              <Link href="/macro" style={styles.navLink}>Economic figures</Link>
              <Link href="/account" style={styles.navLink}>Account</Link>
              {user?.role === 'Admin' && (              // Admins only
                <Link href="/users" style={styles.navLink}>Users</Link>
              )}
            </>
          )}
        </View>
        <Text>{user ? `${name} · ${user.role}` : ''}</Text>
        <Pressable onPress={onSignOut}>
          <Text style={styles.signOut}>Sign out</Text>
        </Pressable>
      </View>
      {ready && <Slot />}
      {user?.mustChangePassword && <Setup profile={user.profile} />}
      {!user && !isError && <Text style={styles.message}>Loading your account…</Text>}
      {!user && isError && (
        <View style={styles.message}>
          <Text>Couldn't load your account.</Text>
          <Pressable onPress={refetch}>
            <Text style={styles.signOut}>Try again</Text>
          </Pressable>
        </View>
      )}
    </View>
  );
}
```

**No screen shows until `/users/me` answers.** `ready` is true only when the user is known and has
finished first-login setup (section 24). Until then there are no links and no `<Slot />`, so the
dashboard doesn't flash up first. "Sign out" is always there.

**Where `/users/me` is called.** The todo list says "sign in, then get `/users/me` for the name and
role". It's called here, not on the sign-in screen, because this layout draws after a sign-in *and*
after a reload. A reload starts with a saved token but no name, and this way both cases fetch it the
same way. The answer is saved by RTK Query, so a screen that needs the role, such as
`Users.tsx`, calls `useGetCurrentUserQuery()` and gets it without a second request.

**The "Users" link shows for Admins only.** `user?.role === 'Admin' && …` draws the link when the
check is true and nothing when it isn't. Hiding the link protects nothing by itself: the server
refuses these calls from a User (section 24).

**`skip: !token`** tells RTK Query not to send the request when there's no token. The hook still has
to be called on every draw (hooks can't sit behind an `if`), so `skip` is how it's turned off.
Without it, a signed-out draw would ask for `/users/me` with no token and get a 401 for nothing.

**`user ? … : ''`** shows nothing while the answer is on its way, then the name and role, for example
`admin · Admin`. The name is the display name, then the first and last name, then the user name,
whichever comes first. An account with no profile shows the user name.

**Signing out is two steps.**

1. `await signOut()` asks the server to end this session. Other sessions of the same user, on other
   devices, carry on.
2. `dispatch(signedOut())` clears the token. The listener (section 18) removes it from
   `localStorage` and clears the saved answers, and this layout redraws and redirects to
   `/sign-in`.

Step 2 runs even if step 1 fails, because `signOut()` never throws. If the server can't be reached,
you're still signed out in this browser, and the session ends on the server by itself after 8 hours
with no requests.

The flexbox from section 7 lays out the header: `flexDirection: 'row'` puts the links, the
name and Sign out side by side, and `justifyContent: 'space-between'` spreads them out: links at the
left end, the name in the middle, Sign out at the right end.

---

## 20. The live connection: prices sent by the server

Everything so far *asks* the server for data. The live price works the other way round: the server
sends each new price the moment it has one. That uses **SignalR**, a library that keeps a connection
open between the browser and the server. It normally runs over a **WebSocket**, a connection that
stays open so either side can send at any time. On the server, the place apps connect to is
`PriceHub`, at `/hubs/price` (decision D-19). It's called a *hub*. Item 4 adds the browser's side, in
`app/src/features/live/` (decision D-42):

```text
app/src/features/live/
├── liveSlice.ts            the latest price for each symbol, and how the connection is doing
├── priceHub.ts             builds the SignalR connection
├── liveConnection.ts       opens it on sign-in, keeps it going, closes it on sign-out
├── liveSlice.test.ts       tests for the slice
└── liveConnection.test.ts  tests for the connection, with a pretend hub
```

### What the server sends

The hub sends two messages. Their TypeScript copies sit with the other models (section 15):

| Message | When | What's in it | Copy |
|---|---|---|---|
| `PriceUpdated` | Straight after you subscribe, then on every new price | The price, its source, and the six moves from 1 minute to 1 day | `models/prices/PriceUpdate.model.ts` |
| `ExplanationReady` | When the AI model has saved an explanation for a move | Only the explanation's id and status; the text is fetched over HTTP | `models/explanations/ExplanationReady.model.ts` |

Two details in `PriceUpdate` catch people out:

```ts
// app/src/models/prices/PriceUpdate.model.ts (parts)
export interface QuoteMessage {
  …
  age: string;                       // a C# TimeSpan, sent as text: "00:00:04.1234567", not seconds
  …
}

export interface PriceUpdate {
  symbol: string;
  quote: QuoteMessage | null;        // null: connected, but the server holds no price yet
  windows: Record<WindowCode, WindowMessage | null>;   // null: no answer for that window, never 0 (D-17)
}
```

### The live slice

```ts
// app/src/features/live/liveSlice.ts
export type HubStatus = 'idle' | 'connecting' | 'connected' | 'reconnecting';

interface LiveState {
  status: HubStatus;                             // so a screen can say "reconnecting…"
  bySymbol: Record<string, PriceUpdate>;         // state.live.bySymbol.XAUUSD is the gold price
}

const initialState: LiveState = { status: 'idle', bySymbol: {} };

const liveSlice = createSlice({
  name: 'live',
  initialState,
  reducers: {
    priceReceived: (state, action: PayloadAction<PriceUpdate>) => {
      state.bySymbol[action.payload.symbol] = action.payload;   // the newest one replaces the last
    },
    hubStatusChanged: (state, action: PayloadAction<HubStatus>) => {
      state.status = action.payload;
    },
  },
  extraReducers: (builder) => {
    builder.addCase(signedOut, () => initialState);   // signing out forgets the price too
  },
});
```

It has the same shape as the auth slice (section 10), plus one new part. **`extraReducers`** lets a
slice react to an action that belongs to *another* slice. Here, `signedOut` from the auth slice puts
the live slice back to how it started, so the next person to sign in doesn't see an old price.

The prices are kept by symbol, not as one value. The server only supports gold (`XAUUSD`) today, but
the hub's messages always say which symbol they're for, and this way the slice stores what it's told.

### Building the connection: `priceHub.ts`

```ts
// app/src/features/live/priceHub.ts
import { HubConnectionBuilder, type HubConnection } from '@microsoft/signalr';

export type PriceHub = Pick<
  HubConnection,
  'state' | 'start' | 'stop' | 'invoke' | 'on' | 'onreconnecting' | 'onreconnected' | 'onclose'
>;

export type CreatePriceHub = (getToken: () => string) => PriceHub;

export const createPriceHub: CreatePriceHub = (getToken) =>
  new HubConnectionBuilder()
    .withUrl(`${process.env.EXPO_PUBLIC_API_URL ?? ''}/hubs/price`, { accessTokenFactory: getToken })
    .withAutomaticReconnect()
    .build();
```

**The address** is built the same way as the API's (section 13). While developing it's
`http://localhost:8080/hubs/price`. In the built app it's `/hubs/price` on the page's own address,
and nginx passes it to the API with the headers a WebSocket needs (D-41).

**`accessTokenFactory`** is how the token gets there. A browser can't add an `Authorization` header
to a WebSocket. So SignalR puts the token in the address as `?access_token=…`, and the server
accepts it there, on `/hubs/*` addresses only (D-31). It's a function rather than the token itself,
so every new connection reads the token the store holds at that moment.

**`withAutomaticReconnect()`** makes SignalR try again by itself when the connection drops. It waits
0, 2, 10 and 30 seconds between tries, then gives up and reports the connection closed.
`liveConnection.ts` takes over from there.

**`PriceHub`** uses TypeScript's `Pick` to name only the parts of SignalR's connection the app uses.
The tests hand in a pretend connection with just those parts, instead of a real one.

### Keeping it going: `liveConnection.ts`

This is the function the store runs on every `signedIn`. It lives for as long as you're signed in.

```ts
// app/src/features/live/liveConnection.ts
const SYMBOL = 'XAUUSD';
const RETRY_MS = 10_000;

export async function runLiveConnection(
  createPriceHub: CreatePriceHub,
  api: ListenerEffectAPI<RootState, AppDispatch>,
) {
  api.cancelActiveListeners();                       // (1) only the newest sign-in keeps a connection

  let stopping = false;
  const hub = createPriceHub(() => api.getState().auth.token ?? '');

  const connect = async () => {                      // (2) keep trying until connected or signed out
    while (!stopping) {
      try {
        api.dispatch(hubStatusChanged('connecting'));
        await hub.start();
        await hub.invoke('Subscribe', SYMBOL);       // join gold's group; the server sends its price
        api.dispatch(hubStatusChanged('connected'));
        return;
      } catch {
        if (stopping || hub.state !== HubConnectionState.Disconnected) return;
        await api.dispatch(                          // (3) signed out, or only offline?
          authApi.endpoints.getCurrentUser.initiate(undefined, { subscribe: false, forceRefetch: true }),
        );
        await api.delay(RETRY_MS).catch(() => undefined);
      }
    }
  };

  hub.on('PriceUpdated', (update: PriceUpdate) => {
    api.dispatch(priceReceived(update));
    api.dispatch(apiSlice.util.invalidateTags(['PriceEvent']));   // item 5 (section 21)
  });
  hub.on('ExplanationReady', () => api.dispatch(apiSlice.util.invalidateTags(['Explanation'])));  // (4)
  hub.onreconnecting(() => api.dispatch(hubStatusChanged('reconnecting')));
  hub.onreconnected(() => {                          // (5) a new connection has joined no group yet
    hub.invoke('Subscribe', SYMBOL).then(
      () => api.dispatch(hubStatusChanged('connected')),
      () => undefined,
    );
  });
  hub.onclose(() => {                                // (6) SignalR gave up; start trying again
    if (!stopping) void connect();
  });

  void connect();
  try {
    await api.take(signedOut.match);                 // (7) wait here until sign-out
  } finally {
    stopping = true;
    await hub.stop();
  }
}
```

The numbered parts:

1. **`cancelActiveListeners()`** stops any earlier run of this same function. If `signedIn`
   arrives twice, for example someone signs in again in the same tab, the first run is cancelled. Its
   `take` in step 7 throws, its `finally` closes its connection, and only the new one stays open.
2. **`connect`** starts the connection and subscribes to gold. If that fails, it works out why, waits
   10 seconds, and tries again. `stopping` ends the loop once you sign out. A failure while SignalR is
   still reconnecting by itself (the `hub.state` check) is left to SignalR.
3. **Signed out, or only offline?** A failed start doesn't clearly say why, so the app asks
   `GET /users/me`. If the session has ended, that's a 401, and the 401 wrapper (section 13) signs
   you out, as it does for every other request (finding 7). If the network is down or the session is
   fine, nothing changes and the loop tries again. `subscribe: false` asks once without keeping the
   answer around, and `forceRefetch: true` makes sure it really asks the server, not RTK Query's saved
   copy.
4. **`invalidateTags(['Explanation'])`** tells RTK Query that every saved answer marked
   `Explanation` is out of date, so any screen showing one fetches it again. The explanation list
   and detail (item 7, section 23) mark their answers with that tag. `tagTypes` in
   `services/api.ts` lists the tag names RTK Query accepts (section 13).
5. **Subscribe again after a reconnect.** The server keeps its groups per connection. A reconnect is
   a new connection, so without this the price would stop arriving after the first network blip.
6. **`onclose`** fires when SignalR stops trying, or when the app closes the connection itself on
   sign-out. `stopping` tells the two apart, so signing out doesn't start the loop again.
7. **`take(signedOut.match)`** pauses the function until a `signedOut` action goes past. `.match` is
   a small check every Redux Toolkit action creator has: "is this action a `signedOut`?" Then the
   `finally` closes the connection, and the live slice is already back to `idle`.

**What it can't notice.** The server checks the token only when a connection starts. Ending a session
(sign-out on another device, a lock, or an Admin signing everyone out, D-38) doesn't close an open
connection, so prices keep arriving until it next drops. The dashboard (item 5) catches it
sooner: it reloads the moves list on every new price, and that request gets the 401 (section 21). This is
finding 9 in `ops/phase-4-todo.md`.

### The store, as it is now

```ts
// app/src/store/aurumStore.ts
const TOKEN_KEY = 'aurum.token';

const rootReducer = combineReducers({
  auth: authReducer,
  live: liveReducer,                                 // state.live  → the latest price
  [apiSlice.reducerPath]: apiSlice.reducer,
});

export function makeStore(createHub: CreatePriceHub) {
  const listenerMiddleware = createListenerMiddleware();
  const startAppListening = listenerMiddleware.startListening.withTypes<RootState, AppDispatch>();

  startAppListening({ actionCreator: signedIn, effect: … });    // save the token (section 18)
  startAppListening({ actionCreator: signedOut, effect: … });   // forget it (section 18)

  startAppListening({
    actionCreator: signedIn,
    effect: (_action, listenerApi) => runLiveConnection(createHub, listenerApi),   // new
  });

  const store = configureStore({
    reducer: rootReducer,
    middleware: (getDefaultMiddleware) =>
      getDefaultMiddleware().prepend(listenerMiddleware.middleware).concat(apiSlice.middleware),
  });

  const savedToken = localStorage.getItem(TOKEN_KEY);
  if (savedToken) store.dispatch(signedIn(savedToken));   // replaces preloadedState

  return store;
}

export const store = makeStore(createPriceHub);

export type RootState = ReturnType<typeof rootReducer>;
export type AppDispatch = ReturnType<typeof makeStore>['dispatch'];
```

Four changes since section 18:

- **`makeStore`** takes the function that builds the connection. The app passes the real one; the
  tests pass a pretend one. Each test gets a fresh store too.
- **`combineReducers`** joins the slices' reducers into one, before the store exists. That lets
  `RootState` come from the reducer instead of the store. The listener types (`withTypes`) need
  `RootState` *inside* `makeStore`, and TypeScript can't work out a type from a function while it's
  still checking that same function.
- **A saved token is sent as `signedIn`** when the store is made. A reload then goes down the same
  path as signing in, so the live connection opens. It still happens before React draws anything, so
  the first draw already has the token, as `preloadedState` did. The save listener writes the same
  token back to `localStorage`, which does no harm.
- **The third listener** runs `runLiveConnection` on every `signedIn`.

### Why React mounting twice can't open two connections

While developing, React can draw each component, remove it, and draw it again straight away (its
*Strict Mode*), to catch code that doesn't clean up after itself. A connection opened inside a
component, in a `useEffect`, would open twice. Here no component opens it: the store does, once per
`signedIn`. And step 1 means even a repeated `signedIn` leaves one connection.

### The tests

```bash
cd app
pnpm test            # runs: jest
```

`liveSlice.test.ts` sends actions to the slice's reducer and checks the state that comes back.
`liveConnection.test.ts` makes a store with a pretend hub, sends `signedIn` and `signedOut`, makes the
pretend hub deliver messages or drop the connection, and checks what the store does. It replaces
`fetch` so `/users/me` answers 401 or 200 without a server.

Four small files make the tests run:

| File | Why |
|---|---|
| `package.json`, the `"jest"` part | Uses `jest-expo/web`, Expo's ready-made Jest settings for a browser app. |
| `babel.config.js` | Expo's own build reads TypeScript without one, but Jest needs it to. |
| `jest.setup.js` | Gives the server a full address (Node's `fetch` refuses `/api/v1/…`), and a `localStorage` where there's none. |
| `tsconfig.json`, `"types": ["jest"]` | TypeScript 6 no longer picks up every installed type package, so `test` and `expect` have to be named. |

`liveConnection.test.ts` starts with `/** @jest-environment node */`. The default browser imitation
(jsdom) has `localStorage` but no `fetch`, and RTK Query needs `fetch`. Node has `fetch` but no
`localStorage`, which `jest.setup.js` fills in.

---

## 21. The dashboard: the price and its moves on screen

Item 5 replaced the one-word placeholder with the real dashboard. This section covers the three parts
it added:

1. **The live price**: the middle price, the buy and sell prices, which service it came from, and
   how old it is. A warning shows when the price came from a backup service or is too old to trust.
2. **The six moves**: how much the price moved over 1 minute, 5 minutes, 15 minutes, 1 hour,
   4 hours and 1 day.
3. **Recent moves**: the last 20 big moves the server saved.

Two parts came later: the chart (item 6, section 22) and the latest explanations (item 7, section
23). From top to bottom the screen now shows the live price, the chart, the six moves, the latest
explanations and the recent moves.

### Where each part gets its data

| Part | From | Request? |
|---|---|---|
| Live price and the six moves | `state.live.bySymbol.XAUUSD`, filled by the live connection (section 20) | None. The hub sends it. |
| Recent moves | `GET /api/v1/events?symbol=XAUUSD&limit=20`, through `features/prices/pricesApi.ts` | One when the screen opens, then one after each new price |
| Chart | `GET /api/v1/price/history`, page by page, plus the live price | See section 22 |
| Latest explanations | `GET /api/v1/explanations`, the newest 5 | See section 23 |

The dashboard never asks for `/api/v1/price/live`. Subscribing to the hub already sends the price
the server holds, straight away (section 20), so a second request would only fetch the same thing.

### `pricesApi.ts`: the moves call

```ts
// app/src/features/prices/pricesApi.ts
export const pricesApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getEvents: build.query<ApiResponse<CursorPage<PriceEventDto>>, void>({
      query: () => '/events?symbol=XAUUSD&limit=20',   // newest first (PriceEventsController)
      providesTags: ['PriceEvent'],                     // marks the answer, so it can be reloaded
    }),
  }),
});

export const { useGetEventsQuery } = pricesApi;
```

This is item 5's version. The file now also has `getHistory`, for the chart (section 22).

It follows the same pattern as `authApi.ts` (section 16). The answer is a `CursorPage`, a page of
results plus a bookmark for the next page (`nextCursor`). The dashboard shows the first page only.
Item 5 added `'PriceEvent'` to `tagTypes` in `services/api.ts` (section 13).

### Why the moves reload on every new price

The hub has no "new move saved" message (finding 3 in `ops/phase-4-todo.md`). But the server saves a
move only while handling a new price, and it sends `PriceUpdated` for that same price. So a new price
is the moment a new move can appear. The live connection marks the moves out of date each time:

```ts
// app/src/features/live/liveConnection.ts
// BEFORE (item 4)
hub.on('PriceUpdated', (update: PriceUpdate) => api.dispatch(priceReceived(update)));
// AFTER (item 5)
hub.on('PriceUpdated', (update: PriceUpdate) => {
  api.dispatch(priceReceived(update));
  api.dispatch(apiSlice.util.invalidateTags(['PriceEvent']));   // the moves list fetches again
});
```

This works the same way as `ExplanationReady` (section 20, part 4). Marking a tag out of date only
reloads answers that a screen is showing. When the dashboard isn't open, nothing is fetched.

The reload also covers finding 9. When a session ends elsewhere, the open connection keeps sending
prices. The next moves request gets a 401, and the 401 wrapper (section 13) signs you out.

### The screen, part by part

```tsx
// app/src/screens/Dashboard.tsx (parts)
const status = useAppSelector((state) => state.live.status);           // connecting, connected, …
const update = useAppSelector((state) => state.live.bySymbol.XAUUSD);  // undefined until the first message
const { data, isLoading, isError } = useGetEventsQuery();
const [now, setNow] = useState(Date.now());

useEffect(() => {
  const timer = setInterval(() => setNow(Date.now()), 1000);   // redraw every second
  return () => clearInterval(timer);                            // stop when the screen closes
}, []);

const quote = update?.quote ?? null;
const ageSeconds = quote ? Math.max(0, Math.floor((now - Date.parse(quote.observedAt)) / 1000)) : 0;
```

**The age counts up from `observedAt`, not from the message's `age`.** `age` is how old the price was
when the server sent it. With a 15-minute poll, the next message can be 15 minutes away. Showing the
sent `age` would show "4 s old" for all of those 15 minutes. Counting from `observedAt`, the time the
price service gave the price, shows the real age every second. `useEffect` with an empty list runs
once, when the screen first appears, and the function it returns runs when the screen goes away.

**What the price card shows, case by case:**

| State | Shown |
|---|---|
| No message yet | "Waiting for the first price…" |
| A message with `quote: null` | "The server has no price yet." |
| `quote.isStale`, or older than 30 minutes | A red "Stale: this price is too old to trust" banner, and the price in grey |
| `quote.isFallback` | A yellow "From a backup source" line |
| `status === 'reconnecting'` | A yellow "Connection lost, reconnecting" line above the card |
| `bid` or `ask` is null | "—" in its place |

Buy is the `ask` price and sell is the `bid` price. You buy at the price a seller asks, and sell at
the price a buyer bids.

**The six moves show "—" when there's no answer, never 0.00%.**

```tsx
const window = update?.windows[code] ?? null;   // null: the server has no answer for this window
…
{window === null
  ? '—'
  : `${window.deltaPercent > 0 ? '+' : ''}${window.deltaPercent.toFixed(2)}%`}
```

A window has no answer when the server doesn't hold two real prices far enough apart (D-17). With a
15-minute poll, the 1-minute and 5-minute windows almost always show "—", and that is correct. 0.00%
would claim the price stood still. `deltaPercent` is already a percentage (0.42 means 0.42%), so it
isn't multiplied by 100.

**Recent moves** shows each move's time in your browser's time zone, its window, its size and the
start and end prices. While loading, on an error, and when there are none, it says so in words.

**The screen also decides "stale" itself.** The server sets `isStale` when it sends the message. If
no new message comes, it would stay `false` while the price gets older. So the screen also counts a
price as stale once it's more than 30 minutes old:

```tsx
const STALE_AFTER_SECONDS = 30 * 60;   // the server's limit with the shipped settings
…
const isStale = quote !== null && (quote.isStale || ageSeconds > STALE_AFTER_SECONDS);
```

30 minutes is the server's own limit as shipped: `PricePolling:StaleAfter` isn't set, so the server
uses twice `PricePolling:PollInterval`, which is 15 minutes (`LatestQuoteCache.cs`). Both measure
the age from `observedAt`.

### What the dashboard doesn't do

- **The 30 minutes is a copy.** Changing `PricePolling__PollInterval` in `.env`, or setting
  `PricePolling:StaleAfter` in `appsettings.json`, changes the server's limit but not the screen's.
  Change `STALE_AFTER_SECONDS` in `Dashboard.tsx` to match.
- **Only the first 20 moves.** No "load more" yet.
- **No tests for the screen.** Jest runs, but there's no tool for drawing a screen in a test yet.
  The reload on every price is tested in `liveConnection.test.ts`.

---

## 22. The chart: the price over time

Item 6 added a line chart of the gold price between the price card and the six moves. It has three
buttons, 1 day, 1 week and 4 weeks, and it keeps moving forward as live prices arrive. It's drawn by
`lightweight-charts`, a chart library for prices that draws on an HTML canvas, so it works only in a
browser.

### The files

```text
app/src/features/prices/
├── chartPoints.ts         turns prices into chart points; the rules live here
├── chartPoints.test.ts    the rules, tested on a weekend
├── pricesApi.ts           getHistory, page by page
├── pricesApi.test.ts      the second page is asked for with the first page's cursor
├── PriceChart.web.tsx     the chart itself, web only
└── PriceChart.tsx         what a phone would show instead
```

**`.web.tsx` is how one import gives different files.** The Dashboard writes
`import PriceChart from '../features/prices/PriceChart'`. When Expo builds for the web, it looks for
`PriceChart.web.tsx` first and uses it. A phone build would skip it and use `PriceChart.tsx`, which
only says "The chart is on the web only for now." TypeScript always reads `PriceChart.tsx`, so both
files take the same props.

### `chartPoints.ts`: which prices get drawn, and where the line breaks

```ts
// app/src/features/prices/chartPoints.ts
export type ChartPoint = { time: UTCTimestamp; value: number } | { time: UTCTimestamp };

const GAP_SECONDS = 30 * 60;

export function chartPoints(ticks, live): ChartPoint[] {
  const points: ChartPoint[] = [];
  let last: number | null = null;

  for (const tick of live ? [...ticks, live] : ticks) {            // the live price goes last
    const time = Math.floor(Date.parse(tick.observedAt) / 1000);   // whole seconds, what the chart takes
    if (last !== null && time <= last) continue;                   // same second or older: drop it
    if (last !== null && time - last > GAP_SECONDS) points.push({ time: (last + 1) as UTCTimestamp });  // a hole
    points.push({ time: time as UTCTimestamp, value: tick.mid });
    last = time;
  }

  return points;
}
```

**The hole.** A point with a `time` and no `value` is what `lightweight-charts` calls whitespace: a
slot on the time line with nothing drawn. A line reaching one stops, and starts again at the next
real price. The library spaces points evenly, one slot each, not by real time. Without the hole, Friday
evening's last price and Sunday evening's first one would sit next to each other, joined by a short,
steep line: a move that never happened. With it, there's a visible break.

**Why 30 minutes.** The server polls every 15 minutes. One missed poll leaves a 30-minute gap, which
stays joined. Two missed polls leave 45 minutes, which breaks. That's the same rule the server uses
to call a price stale (section 21). It has nothing to do with the calendar, so a server outage shows
as a break too. There were no prices then either (decision D-43).

**Why times only go forward.** `lightweight-charts` refuses data whose times don't go up, and stops
drawing. The hub also sends the price it holds again after every reconnect, and the newest stored
price is often that same price. So a price in the same second as the last one, or older, is dropped.

### `getHistory`: page by page

```ts
// app/src/features/prices/pricesApi.ts (part)
getHistory: build.infiniteQuery<ApiResponse<CursorPage<PriceTickDto>>, { from: string }, string | null>({
  infiniteQueryOptions: {
    initialPageParam: null,                                               // the first page has no cursor
    getNextPageParam: (lastPage) => lastPage.data?.nextCursor ?? undefined,  // undefined: no more pages
  },
  query: ({ queryArg, pageParam }) => ({
    url: '/price/history',
    params: { symbol: 'XAUUSD', from: queryArg.from, limit: 500, cursor: pageParam ?? undefined },
  }),
}),
```

An **infinite query** is RTK Query's name for a list that's loaded one page at a time and kept as
one entry: `data.pages` holds every page loaded so far. Its three type arguments are what one page
looks like, what the screen passes in (`{ from }`), and what tells pages apart (here, the cursor).
`getNextPageParam` reads the cursor out of the page that just arrived. RTK Query sends it with the
next request. A `cursor` set to `undefined` is left out of the address.

The hook it makes is `useGetHistoryInfiniteQuery`. The Dashboard asks for the next page until there
isn't one:

```tsx
// app/src/screens/Dashboard.tsx (part)
const { range } = useLocalSearchParams<{ range?: string }>();           // ?range=1w in the address
const selected = RANGES.find((r) => r.code === range) ?? RANGES[0];     // anything else: 1 day
const from = new Date(Math.floor((now - selected.hours * HOUR_MS) / HOUR_MS) * HOUR_MS).toISOString();
const history = useGetHistoryInfiniteQuery({ from });
const { hasNextPage, isFetching, isError: historyFailed, fetchNextPage, currentData } = history;

useEffect(() => {
  if (hasNextPage && !isFetching && !historyFailed) fetchNextPage();   // one page after another
}, [hasNextPage, isFetching, historyFailed, fetchNextPage]);
```

Three details:

1. **`from` is rounded down to the hour.** The screen redraws every second for the price's age
   (section 21). A `from` worked out to the second would be a new request every second. Rounded, it
   changes once an hour, and the chart reloads then. A new `from` is a new entry, which starts
   empty, so the chart keeps the old pages until the new entry has its last page:

   ```tsx
   const [loadedPages, setLoadedPages] = useState(currentData?.pages);

   useEffect(() => {
     if (currentData && !hasNextPage && !isFetching) setLoadedPages(currentData.pages);  // all pages in
   }, [currentData, hasNextPage, isFetching]);
   …
   <PriceChart pages={loadedPages ?? currentData?.pages} live={quote} />   // first load: pages as they come
   ```

   `currentData` is the answer for the current `from` only. `data` would also hand back the old
   entry, but switch to the new one after its first page, and the chart would shrink, then grow.
   Switching range works the same way: the old range stays drawn until the new one has loaded.
2. **`!historyFailed` stops a loop.** After a failed page, `hasNextPage` is still true and
   `isFetching` is false. Without the check, the effect would ask again at once, for ever.
3. **4 weeks, not a month.** The database keeps 30 days of prices, and the server refuses a `from`
   older than that with a 400. 28 days, plus up to an hour from rounding, stays inside it.

The range buttons change only the address: `router.setParams({ range: '1w' })`. The address is the
only copy of the range, so a reload or a shared link opens the same range (`docs/best-practices.md`
§8).

### `PriceChart.web.tsx`: drawing it

```tsx
// app/src/features/prices/PriceChart.web.tsx (part)
const container = useRef<HTMLDivElement>(null);
const series = useRef<ISeriesApi<'Line'> | null>(null);

useEffect(() => {
  const chart = createChart(container.current!, { autoSize: true, timeScale: { timeVisible: true } });
  series.current = chart.addSeries(LineSeries, { color: '#b8860b', lineWidth: 2 });
  return () => {
    chart.remove();                    // the screen went away: free the canvas
    series.current = null;
  };
}, []);

useEffect(() => {
  const ticks = (pages ?? []).flatMap((page) => page.data?.items ?? []);
  series.current?.setData(chartPoints(ticks, live));
}, [pages, live]);

return <div ref={container} style={{ width: '100%', height: 320 }} />;
```

- **A `<div>`, not a `<View>`.** `lightweight-charts` needs a real browser element to draw into, and
  only a `.web.tsx` file can count on one. `useRef` holds on to it between redraws.
- **The first effect runs once and builds the chart.** In development React mounts a component, takes
  it down and mounts it again, to catch missing clean-up. `chart.remove()` is that clean-up, so only
  one chart is left.
- **The second effect redraws the line when the pages or the live price change.** It depends on
  `pages` and `live`, not on a list worked out in the Dashboard. Both come from the store and keep
  the same identity until they really change. So the line isn't rebuilt every second when the
  Dashboard redraws for the age.

### What the chart doesn't do

- **The 30 minutes is a copy** of the server's limit, like the dashboard's stale check. A longer
  poll interval would break the line between every two prices. Change `GAP_SECONDS` with it.
- **Times on the chart are in UTC** (Coordinated Universal Time), the library's default. The moves list shows your local time.
- **No tests for the chart itself.** The rules in `chartPoints.ts` and the paging are tested; the
  drawing isn't.

---

## 23. Explanations: why the price moved

Item 7 added two screens and a short list on the dashboard. The AI model writes an explanation for
each big move. These screens show them.

| Address | Screen | Shows |
|---|---|---|
| `/explanations` | `src/screens/Explanations.tsx` | Every explanation, newest first, 20 at a time, with a status filter |
| `/explanations?status=AwaitingConfirmation` | the same | Only that status |
| `/explanations/12` | `src/screens/Explanation.tsx` | One explanation in full |

Item 7 also put the first links in the header, to the dashboard and to the explanations, using Expo
Router's `Link` (section 19 shows the header as it is now). A `Link` is a web link (`<a>`) on the web, so
it opens in a new tab with a middle click like any other.

### The four statuses, and why none is hidden

| Status | Shown as | Why |
|---|---|---|
| `Published` | The cause and the text | The normal case |
| `AwaitingConfirmation` | A yellow "Needs confirmation" box with the reason, and a yellow edge on its row | A second check of the explanation didn't pass. It's still shown, with a warning, never hidden (BR-13). |
| `Waiting` | "Being written by the AI model…" | The move is queued. Writing one can take minutes. |
| `Failed` | "Failed:" and the reason, in red | The model couldn't write one. Listed so a missing explanation isn't a mystery (D-37). |

### `explanationsApi.ts`: the two calls

```ts
// app/src/features/explanations/explanationsApi.ts (parts)
getExplanations: build.infiniteQuery<
  ApiResponse<CursorPage<ExplanationListItemDto>>,
  { status: ExplanationStatus | null; limit: number },   // null: every status
  string | null                                          // the cursor
>({
  infiniteQueryOptions: {
    initialPageParam: null,
    getNextPageParam: (lastPage) => lastPage.data?.nextCursor ?? undefined,
    refetchCachedPages: false,                           // a reload fetches the first page only
  },
  query: ({ queryArg, pageParam }) => ({
    url: '/explanations',
    params: { symbol: 'XAUUSD', status: queryArg.status ?? undefined, limit: queryArg.limit, cursor: pageParam ?? undefined },
  }),
  providesTags: ['Explanation'],
}),
getExplanation: build.query<ApiResponse<ExplanationDto>, number>({
  query: (id) => `/explanations/${id}`,
  providesTags: ['Explanation'],
}),
```

The list is an infinite query, like the chart's history (section 22). The difference: the chart loads
every page by itself, while the list loads the next one only when you press "Load more".

**`providesTags: ['Explanation']` is the other half of section 20's part 4.** When the server
finishes an explanation, the hub sends `ExplanationReady`, and the live connection marks the
`Explanation` tag out of date. Every list page and detail on screen with that tag then fetches
again, so a new explanation, or a `Waiting` row turning `Published`, appears without a reload.

**A reload fetches only the first page.** By default, RTK Query fetches every page already loaded
again, one after another, so three pages loaded with "Load more" would mean three requests for each
new explanation. `refetchCachedPages: false` makes it fetch the first page only, where a new
explanation appears, and drop the rest. The list goes back to 20 rows, and "Load more" brings the
rest back.

### The list: the filter lives in the address

```tsx
// app/src/screens/Explanations.tsx (parts)
const { status } = useLocalSearchParams<{ status?: string }>();
const selected = FILTERS.find((f) => f.code === status) ?? FILTERS[0];   // unknown or missing: All
…
onPress={() => router.setParams({ status: f.code === 'all' ? undefined : f.code })}   // All: no ?status=
```

This is the same pattern as the chart's range (section 22). Each filter is its own cache entry, so
going back to one you've already opened shows it straight away.

### The detail: what it shows

1. **The move**: rise or fall, its size, and when it started and last moved.
2. **The status box**, for anything but `Published`.
3. **Causes**: every factor with its confidence, the main one first and marked "(main cause)".
   Cause names arrive as code names, like `FedAndRates`, and are shown as "Fed and rates".
4. **The text** the model wrote (`summary`).
5. **Sources**: 3 to 5 news articles, each a link that opens in a new tab. **Only an Admin gets
   them.** The news feeds' terms forbid showing their articles to anyone else (D-29), so the server
   sends a User an empty list and only the count. The screen then says why the list is empty.
6. **The run**: the model, both prompt versions, and the check's score.

A source's address comes from a news feed, which the app doesn't control. It's a link only if it
starts with `http://` or `https://`. Otherwise the title is plain text, so a `javascript:` address
can never run when clicked.

`[id].tsx` gets the id as text (section 28). The screen turns it into a number and doesn't call the
server at all when it isn't a whole number above 0 (`skip`). That case and the server's 404 both say
"There's no explanation with this number."

### Loading in stages: price first, then explanations

The dashboard's "Latest explanations" card shows the newest 5. It waits for the price:

```tsx
// app/src/screens/Dashboard.tsx (part)
const explanations = useGetExplanationsInfiniteQuery({ status: null, limit: 5 }, { skip: !update });
```

`skip` holds a query back until its condition turns false. `update` is the first `PriceUpdated`
from the hub (section 20). So the price, which matters most, isn't held up by a second request, and
the card says "These load once the price is in" until then. `{ status: null, limit: 5 }` is a
different cache entry from the list screen's `limit: 20`, so the two don't share pages.

### What the explanations don't do

- **No filter by date or cause.** The server doesn't offer one (D-37).
- **If the hub never connects, the dashboard's card never loads.** The `/explanations` screen
  doesn't wait for the price, so it still works.
- **A change on a later page doesn't show after a reload.** Only the first page is fetched again, so
  a `Waiting` row further down keeps its old status until you load that page again.
- **No tests for the screens.** The calls are tested in `explanationsApi.test.ts`: the filter, the
  cursor, both queries loading again when the tag is marked out of date, and that reload fetching
  only the first page.

---

## 24. Economic figures, users and your account

Items 8 and 9 added three screens.

| Address | Screen | Shows | Who sees it |
|---|---|---|---|
| `/macro` | `src/screens/Macro.tsx` | The newest value of each economic figure, such as inflation, and how old it is | Everyone signed in |
| `/users` | `src/screens/Users.tsx` | Every account, with buttons to lock, unlock, deactivate, reactivate or change a password, a "New user" form, and "Sign out everyone else" | Admins only |
| `/account` | `src/screens/Account.tsx` | A form for your profile, and one to change your own password | Everyone signed in |

A fourth screen, `src/screens/Setup.tsx`, came later and has no address ("First-login setup" below).

The header links to all three. The "Users" link only shows for an Admin:

```tsx
// app/app/(signed-in)/_layout.tsx (part)
{user?.role === 'Admin' && (
  <Link href="/users" style={styles.navLink}>
    Users
  </Link>
)}
```

Hiding the link doesn't protect anything. The server refuses every one of these calls from a User
with a 403 ("forbidden"). The link is hidden so a User doesn't see buttons that can only fail. A User
who types `/users` into the address bar gets "Only an Admin can manage users", and the screen never
asks the server for the list (`skip`, section 23).

### `/macro`: one call, no paging

```ts
// app/src/features/macro/macroApi.ts (part)
getMacroSnapshot: build.query<ApiResponse<MacroFigureDto[]>, void>({
  query: () => '/macro/snapshot',
}),
```

The server sends every figure in one answer, so this is a plain query, not an infinite one. It has no
tag: the figures change at most every six hours, when the server fetches them, and the hub doesn't
announce them. RTK Query drops a saved answer 60 seconds after the last screen using it closes, so
opening `/macro` again after that fetches the figures again.

Each row shows the figure's name, its value and units, the period it describes (`observedOn`, such as
2026-10-01 for October's inflation), when it was released, and its age. **The age comes from the
server** (`ageDays`). It counts from the release date, or, for market figures that have none, from
the day the value describes (D-27). The screen doesn't work it out again, so it always matches what
the AI model is told when it writes an explanation.

### `/users`: the server change it needed

There was no way to list users, only to change one by its id. Item 9 added `GET /api/v1/users`,
Admin only. It sends every user, oldest first, with no paging, because the app has a handful of
accounts. It goes through MediatR like every endpoint: `GetUsersQuery`, its handler, and a new
`ListAsync` on `IUserRepository`. It has no input, so it has no validator, like `GetPriceSourcesQuery`.

```ts
// app/src/features/users/usersApi.ts (parts)
getUsers: build.query<ApiResponse<UserDto[]>, void>({
  query: () => '/users',
  providesTags: ['User'],
}),
setUserStatus: build.mutation<ApiResponse<boolean>, { id: number; status: UserStatus }>({
  query: ({ id, status }) => ({ url: `/users/${id}/status`, method: 'PUT', body: { status } }),
  invalidatesTags: ['User'],                         // the list fetches again, with the new status
}),
setUserPassword: build.mutation<ApiResponse<boolean>, { id: number; newPassword: string }>({
  query: ({ id, newPassword }) => ({ url: `/users/${id}/password`, method: 'PUT', body: { newPassword } }),
}),
signOutEveryoneElse: build.mutation<ApiResponse<boolean>, void>({
  query: () => ({ url: '/sessions', method: 'DELETE' }),
}),
```

This is the first time the app uses `invalidatesTags`. Until now, only the live connection marked a
tag out of date (section 20). Here a mutation does it: after a lock, unlock, deactivate or reactivate, every query
tagged `User` fetches again, so the row shows its new status without the screen keeping its own copy.
A password change and signing everyone out don't change anything the list shows, so they mark
nothing out of date. `'User'` was added to `tagTypes` in `services/api.ts`.

### What each button does

| Button | Shown when | Sends | What happens on the server |
|---|---|---|---|
| Lock | The user is `Active` | `PUT /users/{id}/status` with `Locked` | The user can't sign in, and every session of theirs ends |
| Unlock | The user is `Locked` | `PUT /users/{id}/status` with `Active` | The user can sign in again. This also clears a lock from too many wrong passwords. |
| Reactivate | The user is `Deactivated` | `PUT /users/{id}/status` with `Active` | The user can sign in again with the same password |
| Change password | Always | `PUT /users/{id}/password` | The new password is temporary: every session of theirs ends, and they choose their own at the next sign-in |
| Deactivate | The user isn't deactivated | `PUT /users/{id}/status` with `Deactivated` | The user can't sign in until an Admin reactivates them, and every session of theirs ends. The screen asks first. |
| Sign out everyone else | Always | `DELETE /sessions` | Every session of every user ends, except this one (D-38) |

**"Change password" also shows for a deactivated user.** Reactivating brings the old password back. If
the account was broken into, change its password first, then reactivate it. The screen doesn't enforce
that order.

A user with a profile also shows their first and last name, and their email if they gave one.

**Your own row has no buttons.** Locking, deactivating or changing your own password here would end
your own session, and the next request would sign you out. Your own password is changed with
`PUT /users/me/password`, which keeps the session you're using, on `/account` (below).

**The server's refusals are shown as they come.** A short password gets a 400 with a message for the
field. The server also refuses to lock or deactivate the only active Admin, with a 409 ("conflict").
The screen can't ask for that on its own, because the signed-in Admin is active and has no buttons
on their row. It only happens if two Admins lock each other at the same moment. The screen shows the first field message, or else the general message, under the
"Sign out everyone else" button. A success shows a green line saying what happened.

```tsx
// app/src/screens/Users.tsx (part)
const show = (result: { error?: unknown }, doneText: string) => {
  if (!result.error) {
    setNotice({ text: doneText, failed: false });
    return;
  }
  const body = (result.error as { data?: ApiResponse<unknown> }).data;   // the server's ApiResponse
  const fieldError = body?.errors ? Object.values(body.errors)[0]?.[0] : undefined;
  setNotice({ text: fieldError ?? body?.message ?? 'That didn’t work. Try again.', failed: true });
};
```

A mutation's result has either `data` or `error`. When the server answers with an error, the answer's
body is kept in `error.data`. Here that's the same `ApiResponse` a success would have.

### Creating a user

The top of `/users` has a "New user" form: a name, a temporary password, and `User` or `Admin` (`User` is
picked to start with). "Create" sends `POST /api/v1/users`:

```ts
// app/src/features/users/usersApi.ts (part)
createUser: build.mutation<ApiResponse<UserDto>, { userName: string; password: string; role: UserRole }>({
  query: (body) => ({ url: '/users', method: 'POST', body }),
  invalidatesTags: ['User'],                         // the new user appears in the list
}),
```

The server checks the same rules as for any password (12 to 128 characters) and a name of up to 64
characters. A name already in use, ignoring case, gets a 409 with "That user name is already in use."
Each refusal is shown by the same `show` function as the other buttons. On success the form empties.

The very first account still can't be made here, because the screen needs a signed-in Admin. It's
made once with curl (section 17).

### First-login setup: a screen with no address

A password an Admin chose is temporary. The user has to replace it, and say who they are, before
anything else works (D-44). `src/screens/Setup.tsx` is that form: the new password twice, first and
last name, and an optional display name and email.

It has no route file. The `(signed-in)` layout draws it in place of every screen (section 19), so
typing another address can't skip it:

```tsx
// app/app/(signed-in)/_layout.tsx (part)
{ready && <Slot />}
{user?.mustChangePassword && <Setup profile={user.profile} />}
```

```ts
// app/src/features/users/usersApi.ts (part)
completeSetup: build.mutation<ApiResponse<boolean>, { newPassword: string; profile: UserProfileDto }>({
  query: (body) => ({ url: '/users/me/setup', method: 'PUT', body }),
  invalidatesTags: ['User'],                         // /users/me fetches again, and the app opens
}),
```

**Nothing tells the app to open.** `getCurrentUser` carries the `User` tag, so saving makes it fetch
again. The new answer has `mustChangePassword: false`, and the layout draws the screen for the address
the user first asked for.

**The server refuses everything else too**, with a 403, so this isn't only a matter of what's drawn.
That includes the live price connection. It tries again every 10 seconds, so prices start by
themselves soon after setup. Each failed try also reloads `/users/me`. The form stays on screen while
that happens, so nothing typed is lost.

When an Admin sets the password of someone who already has a profile, the form starts filled in.

### `/account`: your profile

Every signed-in user, Admin or User, has an "Account" link in the header. It opens
`src/screens/Account.tsx`, which has two forms. The first is your profile, with the same four fields
as setup:

```ts
// app/src/features/users/usersApi.ts (part)
saveOwnProfile: build.mutation<ApiResponse<boolean>, UserProfileDto>({
  query: (body) => ({ url: '/users/me/profile', method: 'PUT', body }),
  invalidatesTags: ['User'],                         // the header's name updates
}),
```

The fields are filled in once, when the page opens. An account that existed before profiles did starts
with an empty form.

### `/account`: changing your own password

The second form has the current password, the new one, and the new one again.

```ts
// app/src/features/users/usersApi.ts (part)
changeOwnPassword: build.mutation<ApiResponse<boolean>, { currentPassword: string; newPassword: string }>({
  query: (body) => ({ url: '/users/me/password', method: 'PUT', body }),
}),
```

This is a different endpoint from the Admin's `PUT /users/{id}/password`. It needs the current
password, and it ends every session of yours **except the one you're using**, so you stay signed in.
A wrong current password gets a 400 with "The current password is wrong." The two new passwords are
compared on the screen before anything is sent, because a typing mistake here would leave you
unable to sign in until an Admin sets a new password for you. It marks no tag out of date: nothing on screen shows a password.

### What these screens don't do

- **No screen for the very first account.** It's made once with curl (section 17).
- **No role change, and no delete.** The server has no endpoint to change a role, and it never
  deletes a user. A deactivated account stays in the list and can be reactivated.
- **An Admin can't edit someone else's profile**, only read it.
- **A lock's end time isn't shown.** Too many wrong passwords lock an account. A User stays locked
  until an Admin unlocks them, but an Admin's own lock ends by itself after a set time. `UserDto`
  doesn't carry that end time, so the screen shows both as `Locked`.
- **Signing everyone else out doesn't close their live connections.** They find out at their next
  request (finding 9 in `ops/phase-4-todo.md`).
- **No tests for the screens.** `usersApi.test.ts` checks that a status change and a new user each
  fetch the list again, that setup and a saved profile each fetch `/users/me` again, and where the
  password, own-password and sign-out requests go. The macro call has no test: it's one address with
  no options.

---

## 25. The whole journey, start to finish

Here's what happens when someone opens the app, from the first request to the first screen.

### While developing (`pnpm web`)

```text
Browser at http://localhost:8081/
   │
   │ 1. Expo's development server sends index.html and the JavaScript.
   ▼
expo-router/entry runs
   │ 2. Reads app/app/, finds that "/" is index.tsx, which redirects to /dashboard,
   │    and that "/dashboard" is (signed-in)/dashboard.tsx.
   ▼
RootLayout (_layout.tsx)
   │ 3. Wraps everything in <Provider store>, draws the frame and the disclaimer.
   ▼
SignedInLayout ((signed-in)/_layout.tsx)
   │ 4. Reads state.auth.token. The store started with whatever localStorage held (section 20).
   │ 5. No token? Returns <Redirect href="/sign-in" />.
   ▼
Address changes to /sign-in
   │ 6. The router draws sign-in.tsx inside RootLayout.
   ▼
The sign-in form, with the disclaimer underneath.
```

Signing in and out from there:

```text
Sign-in form: user name, password, Enter
   │ 1. POST /api/v1/sessions             → 201 with the token   (or 401: message under the form)
   │ 2. dispatch(signedIn(token))
   │      ├─ listener: localStorage.setItem('aurum.token', token)
   │      └─ listener: runLiveConnection starts (below)
   │ 3. The screen redraws, finds a token, <Redirect href="/dashboard" />
   ▼
SignedInLayout
   │ 4. GET /api/v1/users/me              → the name and role in the header, and whether
   │    setup is pending. If it is, only the setup form shows (section 24)
   │ 5. Draws the dashboard in <Slot />: the price from state.live,
   │    GET /api/v1/events for the recent moves, and
   │    GET /api/v1/price/history page after page for the chart, and,
   │    once the first price is in, GET /api/v1/explanations?limit=5
   ▼
Click "Sign out"
   │ 6. DELETE /api/v1/sessions/current   → this session ends on the server
   │ 7. dispatch(signedOut())
   │      ├─ listener: localStorage.removeItem, resetApiState()
   │      ├─ live slice: back to idle, no price
   │      └─ runLiveConnection: take() returns, hub.stop() closes the connection
   │ 8. The layout redraws, finds no token, <Redirect href="/sign-in" />
   ▼
Back on the sign-in form
```

A reload while signed in skips steps 1 and 3: when the store is made, it finds the token in
`localStorage` and sends `signedIn` itself (section 20). Steps 2 and 4 then run as usual.

Meanwhile, from step 2, the live connection runs alongside the screens:

```text
runLiveConnection (features/live/liveConnection.ts)
   │ 1. hub.start()
   │      POST /hubs/price/negotiate          → which ways of connecting the server offers
   │      WebSocket /hubs/price?access_token=<token>
   │ 2. hub.invoke('Subscribe', 'XAUUSD')     → the server sends the price it holds straight away
   │      └─ PriceUpdated → priceReceived → state.live.bySymbol.XAUUSD
   │ 3. Every new price on the server: PriceUpdated again
   │      └─ invalidateTags(['PriceEvent']) → the dashboard fetches /api/v1/events again
   │ 4. An explanation saved: ExplanationReady → explanation screens fetch again
   ▼
The connection drops
   │ 5. SignalR tries again by itself: status 'reconnecting'
   │      back?  → Subscribe again, status 'connected'
   │      gave up? → start again; if that fails, GET /api/v1/users/me
   │                 401 → signedOut()    anything else → wait 10 seconds, try again
```

Every request to the server, the sign-in calls included, goes like this:

```text
Dashboard asks for "/events?symbol=XAUUSD&limit=20"
   │
   ▼
baseQuery (services/api.ts)
   │ prepareHeaders adds  Authorization: Bearer <token>
   │ fetch → http://localhost:8080/api/v1/events?symbol=XAUUSD&limit=20
   │         ↑ a different port from the page
   ▼
Aurum API (Docker, port 8080)
   │ Development only: CORS allows http://localhost:8081  (src/Aurum.Api/Program.cs)
   ▼
Answer comes back
   │ 401 while signed in?  → dispatch(signedOut()) → token = null → (signed-in) layout redirects to /sign-in
   │ else  → RTK Query saves the answer in state.api and redraws the screen
```

**CORS** (Cross-Origin Resource Sharing) is a browser rule. A page from one address (here
`localhost:8081`) may not read answers from another address (`localhost:8080`) unless that server
says it's allowed. The API says so only in development, and only for `http://localhost:8081`,
which is where Expo's development server runs.

### In the built app (`docker compose up`)

```text
Browser at http://localhost:8000, the web container
   │
   ├── GET /            → nginx sends index.html (and the JavaScript built by `expo export`)
   ├── GET /sign-in     → not a file, so nginx sends index.html; the router draws sign-in
   │
   ├── GET /api/v1/...  → nginx passes it on to http://api:8080   (app/nginx.conf)
   └── /hubs/price      → passed on too, with the headers that turn it into a WebSocket
```

In the built app `.env.development` isn't loaded, so `EXPO_PUBLIC_API_URL` is missing, the `?? ''`
kicks in, and the base becomes `/api/v1`. The browser sends API requests to the same address the
page came from. nginx, the web server in the `web` container, passes anything starting with `/api/`
on to the API container (decision D-41). The browser only ever talks to one address, so CORS never
applies, and the API turns it off outside development.

---

## 26. Running it

You need Node.js and, for the API, Docker.

```bash
# 1. Start the API and its databases (from the repository root)
docker compose up --build

# 2. In a second terminal, start the web app in development mode
cd app
pnpm install         # first time only, or after package.json changes
pnpm web             # runs: expo start --web
```

Expo prints an address, normally `http://localhost:8081`. Open it. If there's no account yet, make
one with the curl command in section 17.

**Expected result (not run):**

1. The address changes to `/sign-in`, showing the form, with the financial disclaimer at the bottom.
2. A wrong password shows "Wrong user name or password, or the account is locked." under the form.
3. The right password moves to `/dashboard`, with your name and role in the header. Below it: the
   gold price with its source and an age that counts up, a chart of the last day, six boxes for the
   moves (most show "—" with a 15-minute poll), and the recent moves, or "No big moves saved yet."
   "1 week" changes the address to `/dashboard?range=1w` and redraws the chart; a reload keeps it.
   The "Latest explanations" card fills in after the price.
4. "Explanations" in the header opens `/explanations`. "Needs confirmation" changes the address to
   `/explanations?status=AwaitingConfirmation`. A row opens `/explanations/<id>`; as a User, its
   sources say only Admins can see them.
5. "Economic figures" opens `/macro`: one row per figure, with its value, its date and its age.
6. As an Admin, "Users" opens `/users` with every account. "Lock" on another user turns their status
   red and shows a green line. Your own row says "This is you." "Create" with a new name adds a row.
   As a User there's no "Users" link. "Account" changes your own password and keeps you signed in.
7. A reload stays on the same screen, still signed in.
8. "Sign out" goes back to `/sign-in`, and a reload stays there.

Your browser's developer tools show the saved token under Application → Local Storage →
`http://localhost:8081` → `aurum.token`. It appears after step 3 and goes after step 8.

The live connection shows in the Network tab, filtered to "WS" (WebSocket). After step 3 there's one
connection to `localhost:8080/hubs/price`, and its Messages list gets a `PriceUpdated` each time
the server has a new price. After step 7 there's still one, not two. After step 8 it's closed.
Each one also brings a `GET /api/v1/events` in the Fetch/XHR filter, the moves list reloading.

To build the files the way the web container does:

```bash
cd app
pnpm exec expo export --platform web     # writes the finished site to app/dist/
```

To run the tests (section 20) and check the types:

```bash
cd app
pnpm test            # runs: jest
pnpm exec tsc --noEmit     # checks every TypeScript file, writes nothing
```

---

## 27. What is not built yet

These gaps are known, and no item in `ops/phase-4-todo.md` covers them yet:

- **The first account is made with curl** (section 17): every screen that makes accounts needs an
  Admin.
- **No role change on the user screen**, and no lock end time (section 24).
- **No screen has tests.** The live connection, the chart's rules and the price, explanation and user
  calls do. So does a refused sign-in. The other sign-in calls and the macro call don't.

---

## 28. How to add the next thing

### A new screen that needs sign-in

Write the screen in `app/src/screens/`, then add a one-line route file inside `app/app/(signed-in)/`.
The route file sets the address, and the folder protects it automatically.

```tsx
// app/src/screens/Explanation.tsx  (a cut-down copy; the real one is in section 23)
import { Text } from 'react-native';
import { useLocalSearchParams } from 'expo-router';

export default function Explanation() {
  const { id } = useLocalSearchParams<{ id: string }>();   // "12" from /explanations/12
  return <Text>Explanation {id}</Text>;
}
```

```tsx
// app/app/(signed-in)/explanations/[id].tsx  →  answers to /explanations/12, /explanations/13, …
export { default } from '../../../src/screens/Explanation';
```

Square brackets in a file name, like `[id].tsx`, make that part of the address a variable.
`useLocalSearchParams` reads it. It always arrives as text, so turn it into a number if you need one.

### A call to the server

Add the endpoint in its feature's own file, using `injectEndpoints`, and use the hook RTK Query
generates. `features/auth/authApi.ts` (section 16) and `features/prices/pricesApi.ts` (section 21)
are real examples to copy. So are `explanationsApi.ts` (section 23), and `usersApi.ts` and
`macroApi.ts` (section 24). Here is a second price call added to `pricesApi.ts`, as an example:

```ts
// app/src/features/prices/pricesApi.ts  (getLivePrice is an example, not in the code yet)
import type { LivePriceDto } from '../../models/prices/LivePriceDto.model';

export const pricesApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getEvents: build.query<ApiResponse<CursorPage<PriceEventDto>>, void>({ … }),   // already there
    getHistory: build.infiniteQuery<…>({ … }),                                     // already there
    getLivePrice: build.query<ApiResponse<LivePriceDto>, void>({
      query: () => '/price/live',          // becomes <baseUrl>/api/v1/price/live
    }),
  }),
});

// RTK Query makes each hook from its endpoint's name
export const { useGetEventsQuery, useGetHistoryInfiniteQuery, useGetLivePriceQuery } = pricesApi;
```

```tsx
// in a screen
const { data, isLoading, error } = useGetLivePriceQuery();
// data?.data?.mid is the price; the token header and 401 handling come for free
```

`/price/live` is the real address: `PricesController` answers on `api/v1/price` with a `live`
action (`src/Aurum.Api/Controllers/PricesController.cs`). For any other endpoint, check the address
in its controller before writing it.

### A new piece of shared state

Add a slice in `app/src/features/<area>/<area>Slice.ts` (copy the shape of `authSlice.ts`), then
add its reducer to `combineReducers` in `app/src/store/aurumStore.ts`. `RootState` updates itself, and
`useAppSelector` sees the new area straight away. `features/live/liveSlice.ts` (section 20) is the
newest example, with a test file beside it.

Not everything belongs in Redux. Data only one screen uses, like the text in a form field, stays in
that component with React's `useState`. See `docs/best-practices-redux.md`, section 3.3.

---

## 29. Words used in this tutorial

| Word | Meaning |
|---|---|
| **action** | A small object describing something that happened, sent to the Redux store. |
| **bearer token** | A secret string the server gives you at sign-in. Sending it proves you're signed in. |
| **component** | A function that returns what should be drawn on the screen. |
| **CORS** | Cross-Origin Resource Sharing: the browser rule that blocks a page from reading answers from another address unless that address allows it. |
| **cursor** | A bookmark the server gives you to fetch the next page of results. |
| **dispatch** | Send an action to the Redux store. |
| **DTO** | Data transfer object: a class that only carries data between the server and its callers. |
| **fallback source** | A backup price service, used when the main one isn't answering. Its prices can be older or less exact. |
| **flexbox** | A layout mode that lines boxes up in a row or column and shares out the spare space. |
| **group** | A folder in brackets, like `(signed-in)`, that shares a layout but isn't part of the address. |
| **hook** | A React function starting with `use`, called inside a component. |
| **hub** | The place on the server apps connect to for live messages. Aurum's is `PriceHub`, at `/hubs/price`. |
| **infinite query** | An RTK Query call for a list loaded one page at a time and kept as one entry, with every page loaded so far. |
| **Jest** | The program that runs the app's tests. |
| **layout** | A `_layout.tsx` file: the frame drawn around every screen in its folder. |
| **listener** | Redux Toolkit code that runs after a given action, used for side effects such as saving to `localStorage`. |
| **`localStorage`** | Text the browser keeps for each website, which survives reloads and closing the tab. |
| **middleware** | Code that sees every Redux action before the reducers do. |
| **mutation** | An RTK Query endpoint that changes something on the server, sent only when you call it. |
| **query** | An RTK Query endpoint that reads data, sent as soon as a component uses its hook. |
| **reconnect** | Opening a new live connection after the old one dropped. The server treats it as a stranger, so the app subscribes again. |
| **reducer** | A function that takes the current state and an action and returns the new state. |
| **selector** | A function that picks one value out of the Redux state. |
| **side effect** | Anything an action causes beyond changing the state, such as writing to `localStorage`. |
| **SignalR** | The library that keeps a live connection open between the browser and the server, so the server can send without being asked. |
| **single-page app** | A website that loads one HTML page and then draws every screen with JavaScript. |
| **slice** | One area of the Redux state, with its reducer and actions defined together. |
| **`Slot`** | The spot in a layout where the current screen is drawn. |
| **stale price** | A price older than the server's limit, shown with a warning because it may no longer be true. |
| **store** | The one object holding the app's shared data. |
| **tag** | A label on RTK Query's saved answers. Marking a tag out of date makes every answer with it fetch again. |
| **union type** | A TypeScript type that accepts one of a fixed list, like `'Up' \| 'Down'`. |
| **UTC** | Coordinated Universal Time: the world's reference clock, with no time zone or daylight saving. |
| **WebSocket** | A connection between the browser and a server that stays open, so either side can send at any time. |
| **whitespace** | In `lightweight-charts`, a point with a time and no price. The line stops there, leaving a hole. |
| **window** | A length of time, such as 1 hour, over which the app measures how much the price moved. |
