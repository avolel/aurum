# Learn React Native Web by building a small app

This tutorial teaches React Native Web from an empty folder. You build one small app, called Shelf,
that keeps a list of books. You don't need any other project or document to follow it: every file is
shown here in full.

**What you should already know:** JavaScript, and how to run commands in a terminal. The code is in
TypeScript, which is JavaScript with types added. New React and TypeScript ideas are explained as
they come up.

**What you'll have at the end:** an app in the browser where you can sign in, browse and filter books,
add one, mark one as read, and see changes made elsewhere appear by themselves. It also has tests,
and a finished build you can put on a web server.

## Contents

1. [What React Native Web is](#1-what-react-native-web-is)
2. [Set up the project](#2-set-up-the-project)
3. [Your first screen](#3-your-first-screen)
4. [Styles and layout](#4-styles-and-layout)
5. [Screens and web addresses](#5-screens-and-web-addresses)
6. [A practice server](#6-a-practice-server)
7. [Shared data: the store](#7-shared-data-the-store)
8. [Talking to the server](#8-talking-to-the-server)
9. [Signing in and out](#9-signing-in-and-out)
10. [The book list](#10-the-book-list)
11. [One book, and changing it](#11-one-book-and-changing-it)
12. [Live updates](#12-live-updates)
13. [Code that only works in a browser](#13-code-that-only-works-in-a-browser)
14. [Tests](#14-tests)
15. [Build it for a real web server](#15-build-it-for-a-real-web-server)
16. [When something goes wrong](#16-when-something-goes-wrong)
17. [Practice on your own](#17-practice-on-your-own)
18. [Words used here](#18-words-used-here)

---

## 1. What React Native Web is

Three tools share similar names. Each one builds on the one before it.

| Tool | What it does |
|---|---|
| **React** | Builds a screen out of small pieces called *components*. A component is a function that returns what should be on the screen. When its data changes, React updates the screen. |
| **React Native** | Uses React to make iPhone and Android apps. You write `<View>` and `<Text>`, and it shows the phone's own boxes and text. |
| **React Native Web** | Runs the same code in a browser. It turns `<View>` into a `<div>`, and turns styles into CSS (Cascading Style Sheets, the browser's own styling language). |

The main idea: **you write React Native components, not HTML**.

```text
                      ┌─ phone build ──▶ the phone's own boxes and text
<View><Text>Hi</Text></View>
                      └─ web build ────▶ <div><div>Hi</div></div>
```

**Why use it?** One set of code can serve a website and phone apps. **When not to:** if you will only
ever have a website, plain React with HTML is simpler. It also gives you more of what browsers do well.

You'll also use these:

| Tool | What it does here |
|---|---|
| **Expo** | Creates, runs and builds the project, so you don't set up the build yourself. |
| **Expo Router** | Decides which screen to show for each web address. |
| **Redux Toolkit** | Keeps data that many screens need in one shared place. |
| **RTK Query** | Part of Redux Toolkit (RTK). It fetches data from a server and remembers the answers. |

---

## 2. Set up the project

You need Node.js. I tested the code with Node 24 and Expo 57 on Linux, in Chrome. I haven't run it on a phone.

```bash
npx create-expo-app@latest shelf --template blank-typescript@sdk-57
cd shelf
npx expo install react-dom react-native-web
npx expo install react-native-gesture-handler react-native-reanimated
npx expo install react-native-worklets
npx expo install react-native-safe-area-context react-native-screens
npx expo install expo-router expo-constants expo-linking
npm install @reduxjs/toolkit react-redux
```

- **`@sdk-57`** picks the Expo version this tutorial was tested with.
- **`npx expo install`** is like `npm install`, but it picks package versions that match your Expo
  version. Use it for anything named `expo-…` or `react-native-…`.
- **Run each line on its own, exactly as shown.** Every line is a full command. If copying adds a line
  break in the middle of one, the shell runs two broken commands.
- **Keep them in this order.** You won't use most of these packages directly, but Expo Router
  needs them. If the `react-native-gesture-handler` line is skipped, npm can pick a version of
  `react-native-reanimated` that's too new, and installing stops with an `ERESOLVE` error.
- **If you do get an `ERESOLVE` error,** run these two lines first, then every install line above
  again. Don't use `--force` or `--legacy-peer-deps`: they install versions that don't match.

```bash
npx expo install react-native-gesture-handler react-native-reanimated
npx expo install react-native-worklets
```

`npm` may report some known security problems in these packages. **Don't run `npm audit fix --force`**
here: it can install versions that don't match your Expo version.

---

## 3. Your first screen

Replace everything in `App.tsx`:

```tsx
// App.tsx
import { useState } from 'react';
import { Pressable, StyleSheet, Text, View } from 'react-native';

export default function App() {
  const [count, setCount] = useState(0);

  return (
    <View style={styles.page}>
      <Text style={styles.title}>Shelf</Text>
      <Text>You have read {count} books.</Text>
      <Pressable style={styles.button} onPress={() => setCount(count + 1)} role="button">
        <Text>I read another one</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  page: { flex: 1, padding: 24, gap: 12, alignItems: 'flex-start' },
  title: { fontSize: 24, fontWeight: '600' },
  button: { borderWidth: 1, borderColor: '#999', borderRadius: 6, padding: 10 },
});
```

Run it:

```bash
npm run web
```

Open `http://localhost:8081`. Press the button, and the number goes up. Leave this command running: it
updates the page each time you save a file.

### What each part does

**The tags with capital letters are components.** The HTML-like syntax inside JavaScript is called JSX.
Curly brackets, as in `{count}`, put a JavaScript value into it.

**`useState` lets a component remember a value.** It gives you two things: the value now (`count`) and a
function that changes it (`setCount`). Calling `setCount` makes React run `App` again and update the
screen. Changing a normal variable would not.

**Functions whose names start with `use` are called *hooks*.** They have one strict rule: call them at
the top of a component, in the same order every time. Never put one inside an `if`, or below an early
`return`.

### The components you'll use most

| React Native | Closest HTML | What to know |
|---|---|---|
| `View` | `<div>` | A box. It can't hold text directly. |
| `Text` | `<div>` or `<span>` | **All text must be inside a `Text`.** |
| `Pressable` | `<button>` | Anything you can click or tap. It uses `onPress`, not `onClick`. |
| `TextInput` | `<input>` | A text box. `onChangeText` gives you the text itself, not an event. |
| `ScrollView` | a `<div>` that scrolls | **The page doesn't scroll by itself.** Long content needs one of these. |
| `Image` | `<img>` | Give it a size, or a picture from the web won't show. |

**`role="button"`** tells screen readers, which read the page aloud, that the box is a button. Add it to
every `Pressable` that acts as one.

---

## 4. Styles and layout

There are no CSS files. A style is a JavaScript object, and it differs from CSS in four ways:

| CSS | React Native |
|---|---|
| `background-color: red` | `backgroundColor: 'red'` |
| `padding: 12px` | `padding: 12` (plain numbers are pixels) |
| `padding: 8px 16px` | `paddingVertical: 8, paddingHorizontal: 16` |
| Text takes its colour from the box around it | **A `Text` takes nothing from a `View`.** Put text styles on the `Text`. |

`StyleSheet.create` groups the styles and lets TypeScript check their names. To combine styles, pass a
list. Later ones win, and `false` is skipped:

```tsx
<View style={[styles.button, isSelected && styles.selected]} />
```

### Rows, columns and spare space

Every `View` lays out its children with *flexbox*, a layout system that lines boxes up in a row or a
column. **In React Native the default is a column.** In CSS it's a row.

| Style | What it does |
|---|---|
| `flexDirection: 'row'` | Puts the children side by side |
| `flex: 1` | Grows to fill the space that's left |
| `gap: 12` | Leaves 12 pixels between children |
| `justifyContent` | Places children along the main direction (down a column, across a row) |
| `alignItems` | Places children in the other direction |
| `flexWrap: 'wrap'` | Lets a row continue on a new line when it runs out of room |

The most common page layout is a main area that grows, with a footer below it:

```text
┌───────────────────────────┐  root     flex: 1   (fills the window)
│ ┌───────────────────────┐ │
│ │ screen                │ │  screen   flex: 1   (takes the spare space)
│ │                       │ │
│ └───────────────────────┘ │
│ footer                    │  footer   no flex   (only as tall as its text)
└───────────────────────────┘
```

You'll build exactly this in the next section.

### Narrow and wide windows

React Native has no media queries, the CSS feature that changes styles by window size. Often you don't
need one: `flexWrap`, `maxWidth` and `minWidth` adapt by themselves. When you do, read the width in the
component:

```tsx
const { width } = useWindowDimensions();
const isWide = width >= 768;
```

`useWindowDimensions` comes from `react-native`. The component updates when the window is resized.

---

## 5. Screens and web addresses

So far there's one screen. Expo Router gives you many, with one simple idea: **each file in the `app/`
folder is a web address**.

### Switch to the router

Expo Router replaces `App.tsx` as the starting point. Stop the running command with Ctrl+C, then:

```bash
rm App.tsx index.ts
npm pkg set main=expo-router/entry
mkdir -p "app/(signed-in)/books" src/screens
```

`"main"` in `package.json` names the first file that runs. It now points to the router.

Make two changes in `app.json`:

```jsonc
// app.json
// BEFORE
    "slug": "shelf",
// AFTER
    "slug": "shelf",
    "scheme": "shelf",
```

```jsonc
// app.json
// BEFORE
      "favicon": "./assets/favicon.png"
// AFTER
      "favicon": "./assets/favicon.png",
      "output": "single"
```

`"output": "single"` builds one HTML page, and JavaScript draws the right screen for the address. This
is called a *single-page app*. `"scheme"` gives a phone app its own links, such as `shelf://books`. The
website doesn't use it.

### How file names become addresses

This is where you're heading:

| File | Address |
|---|---|
| `app/_layout.tsx` | none: it's the frame around every screen |
| `app/index.tsx` | `/` |
| `app/sign-in.tsx` | `/sign-in` |
| `app/(signed-in)/_layout.tsx` | none: it's the frame around the screens in this folder |
| `app/(signed-in)/books/index.tsx` | `/books` |
| `app/(signed-in)/books/[id].tsx` | `/books/1`, `/books/2`, and so on |

Five rules explain the table:

1. A file name becomes part of the address.
2. `index.tsx` answers to its folder's own address.
3. `_layout.tsx` is a frame. The frame stays while the screen inside it changes.
4. A folder name in round brackets, like `(signed-in)`, is left out of the address. It only groups
   screens that share a frame.
5. A name in square brackets, like `[id]`, matches anything. The screen can read what it matched.

### Write the files

The frame around every screen:

```tsx
// app/_layout.tsx
import { Slot } from 'expo-router';
import { StyleSheet, Text, View } from 'react-native';

export default function RootLayout() {
  return (
    <View style={styles.root}>
      <View style={styles.screen}>
        <Slot />
      </View>
      <Text style={styles.footer}>Shelf, a practice app</Text>
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#fff' },
  screen: { flex: 1 },
  footer: { padding: 12, fontSize: 12, color: '#555', borderTopWidth: 1, borderTopColor: '#ddd' },
});
```

`Slot` marks where the current screen goes.

The address `/` sends people on to `/books`:

```tsx
// app/index.tsx
import { Redirect } from 'expo-router';

export default function Index() {
  return <Redirect href="/books" />;
}
```

Now two simple screens. You'll replace both later.

```tsx
// src/screens/Books.tsx
import { Link } from 'expo-router';
import { View } from 'react-native';

export default function Books() {
  return (
    <View>
      <Link href="/books/1">Book 1</Link>
      <Link href="/books/2">Book 2</Link>
    </View>
  );
}
```

```tsx
// src/screens/BookDetail.tsx
import { useLocalSearchParams } from 'expo-router';
import { Text } from 'react-native';

export default function BookDetail() {
  const { id } = useLocalSearchParams<{ id: string }>();
  return <Text>This is book {id}</Text>;
}
```

- **`Link`** becomes a normal web link, so opening it in a new tab works.
- **`useLocalSearchParams`** reads the `[id]` part of the address. It always gives you text, so turn it
  into a number if you need one.

Last, connect the addresses to the screens. Each of these files is one line:

```tsx
// app/(signed-in)/books/index.tsx
export { default } from '../../../src/screens/Books';
```

```tsx
// app/(signed-in)/books/[id].tsx
export { default } from '../../../src/screens/BookDetail';
```

**Why keep the screens in `src/`?** The router treats every file in `app/` as a screen. A helper file
left there by mistake would get its own web address. So `app/` holds addresses, and `src/` holds
everything else.

### Check it

Run `npm run web` again and open `http://localhost:8081`. The address changes to `/books`. Click a book
and it changes to `/books/1`. The browser's back button works, and the footer never moves.

---

## 6. A practice server

The rest of the app needs a server to talk to. This one uses only what comes with Node. It keeps
everything in memory, so restarting it brings back the starting books and signs everyone out.

You don't need to study this file. Copy it into the project's top folder:

```js
// server.mjs
import { randomUUID } from 'node:crypto';
import { createServer } from 'node:http';

const books = Array.from({ length: 25 }, (_, i) => ({
  id: i + 1,
  title: `Book number ${i + 1}`,
  author: i % 2 ? 'Ada Page' : 'Sam Reader',
  isRead: i % 3 === 0,
}));
const tokens = new Set();
const listeners = new Set();

const announce = () => {
  for (const listener of listeners) listener.write('data: books-changed\n\n');
};

const readBody = async (req) => {
  let text = '';
  for await (const chunk of req) text += chunk;
  return text ? JSON.parse(text) : {};
};

createServer(async (req, res) => {
  const url = new URL(req.url, 'http://localhost');
  const route = `${req.method} ${url.pathname}`;
  const send = (status, body) => {
    res.writeHead(status, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify(body));
  };

  res.setHeader('Access-Control-Allow-Origin', 'http://localhost:8081');
  res.setHeader('Access-Control-Allow-Headers', 'Authorization, Content-Type');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, PUT, DELETE');
  if (req.method === 'OPTIONS') return res.writeHead(204).end();

  if (route === 'POST /api/sessions') {
    const { userName, password } = await readBody(req);
    if (userName !== 'demo' || password !== 'demo') return send(401, { message: 'Wrong name or password.' });
    const token = randomUUID();
    tokens.add(token);
    return send(201, { token });
  }

  const token = req.headers.authorization?.replace('Bearer ', '') ?? url.searchParams.get('token');
  if (!tokens.has(token)) return send(401, { message: 'Sign in first.' });

  if (route === 'DELETE /api/sessions/current') {
    tokens.delete(token);
    return send(200, true);
  }

  if (route === 'GET /api/live') {
    res.writeHead(200, { 'Content-Type': 'text/event-stream', 'Cache-Control': 'no-cache' });
    res.write(': connected\n\n');
    listeners.add(res);
    return req.on('close', () => listeners.delete(res));
  }

  if (route === 'GET /api/books') {
    const status = url.searchParams.get('status');
    const start = Number(url.searchParams.get('cursor') ?? 0);
    const matching = books.filter((b) => !status || b.isRead === (status === 'read'));
    const next = start + 10;
    return send(200, {
      items: matching.slice(start, next),
      nextCursor: next < matching.length ? String(next) : null,
    });
  }

  if (route === 'POST /api/books') {
    const { title, author } = await readBody(req);
    if (!title?.trim() || !author?.trim()) return send(400, { message: 'A book needs a title and an author.' });
    const book = { id: books.length + 1, title, author, isRead: false };
    books.unshift(book);
    announce();
    return send(201, book);
  }

  const id = Number(url.pathname.match(/^\/api\/books\/(\d+)$/)?.[1]);
  const book = books.find((b) => b.id === id);
  if (!book) return send(404, { message: 'Not found.' });
  if (req.method === 'GET') return send(200, book);
  if (req.method === 'PUT') {
    book.isRead = (await readBody(req)).isRead === true;
    announce();
    return send(200, book);
  }
  return send(405, { message: 'Not allowed.' });
}).listen(4000, '127.0.0.1', () => console.log('Shelf server on http://localhost:4000'));
```

Run it in a second terminal and leave it running:

```bash
node server.mjs
```

This is what it offers. The only account is `demo`, with the password `demo`.

| Request | What it does |
|---|---|
| `POST /api/sessions` | Signs in. The answer holds a *token*, a secret text that proves who you are. |
| `DELETE /api/sessions/current` | Signs out |
| `GET /api/books?status=read&cursor=10` | Ten books at a time. Both parts after the `?` are optional. |
| `GET /api/books/1` | One book |
| `POST /api/books` | Adds a book |
| `PUT /api/books/1` | Marks a book as read or unread |
| `GET /api/live` | Stays open, and sends a message whenever a book changes |

Every request except signing in needs the token. Without a valid one, the server answers with status
**401**, which means "you're not signed in".

> **This server is for practice only.** It has one fixed password, and it forgets everything. Don't put
> it on the internet.

**Why the `Access-Control-…` lines?** The page comes from port 8081 and the server is on port 4000. A
browser won't let a page read answers from a different address unless that address allows it. This rule
is called CORS (Cross-Origin Resource Sharing). Those lines allow it.

Tell the app where the server is:

```bash
# .env.development
EXPO_PUBLIC_API_URL=http://localhost:4000
```

- Expo loads this file only while you're developing.
- **The name must start with `EXPO_PUBLIC_`**, or the app can't see it.
- **Never put a secret here.** The value is copied into the JavaScript, where anyone can read it.
- Restart `npm run web` after changing it.

---

## 7. Shared data: the store

`useState` is right for data that one component uses. But many parts of the app need to know if someone
is signed in. That kind of data goes in the *store*: one object, outside every component, that any
component can read.

Redux Toolkit provides the store. Data moves through it in one direction:

```text
 a button               the store                     a screen
┌──────────┐  action  ┌──────────────────────┐ read ┌───────────────┐
│ Sign out │ ───────▶ │ reducer: token = null │ ───▶ │ no token:     │
│          │ signedOut│                      │      │ go to sign-in │
└──────────┘          └──────────────────────┘      └───────────────┘
```

| Word | Meaning |
|---|---|
| **action** | A small object that says what happened, such as "signed out" |
| **dispatch** | To send an action to the store |
| **reducer** | A function that takes the data now and an action, and works out the new data |
| **slice** | One area of the store, with its reducers and actions together |

Make the folders:

```bash
mkdir -p src/store src/services
mkdir -p src/features/auth src/features/books src/features/live
```

### The sign-in slice

```ts
// src/features/auth/authSlice.ts
import { createSlice, type PayloadAction } from '@reduxjs/toolkit';

interface AuthState {
  token: string | null;
}

const initialState: AuthState = { token: null };

const authSlice = createSlice({
  name: 'auth',
  initialState,
  reducers: {
    signedIn: (state, action: PayloadAction<string>) => {
      state.token = action.payload;
    },
    signedOut: (state) => {
      state.token = null;
    },
  },
});

export const { signedIn, signedOut } = authSlice.actions;
export default authSlice.reducer;
```

- `createSlice` makes the reducer and the actions together. `signedIn('abc')` builds an action that
  carries `'abc'`, and the reducer reads it from `action.payload`.
- `string | null` is TypeScript for "text, or nothing".
- `state.token = null` looks like it changes the data directly. Redux Toolkit turns it into a new copy
  for you. **This only works inside `createSlice`.** Don't change store data anywhere else.
- Actions are named after something that happened (`signedOut`), not an order (`clearToken`). Several
  parts of the app can then react to the same event.

The store itself comes in section 9, because it also needs the file you write next.

---

## 8. Talking to the server

RTK Query sends requests, remembers the answers, and tells your screens when they arrive. Every request
goes through this one file:

```ts
// src/services/api.ts
import {
  createApi,
  fetchBaseQuery,
  type BaseQueryFn,
  type FetchArgs,
  type FetchBaseQueryError,
} from '@reduxjs/toolkit/query/react';
import { signedOut } from '../features/auth/authSlice';
import type { RootState } from '../store/store';

const rawBaseQuery = fetchBaseQuery({
  baseUrl: `${process.env.EXPO_PUBLIC_API_URL ?? ''}/api`,
  prepareHeaders: (headers, { getState }) => {
    const token = (getState() as RootState).auth.token;
    if (token) headers.set('Authorization', `Bearer ${token}`);
    return headers;
  },
});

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

export const apiSlice = createApi({
  reducerPath: 'api',
  baseQuery,
  tagTypes: ['Book'],
  endpoints: () => ({}),
});
```

It does three jobs:

1. **It puts the server's address in front of every request.** `?? ''` means "or empty text if it's
   missing". An empty address means "the same server the page came from", which section 15 uses.
2. **It adds the token to every request**, in a header called `Authorization`. `Bearer` means "whoever
   holds this token is allowed in".
3. **It signs the user out if the server answers 401.** No screen has to handle that itself.

**Why check `wasSignedIn`?** The server also answers 401 to a wrong password. Nobody is signed in at that
point, so there's nothing to sign out of. Without this check, the clean-up you'll write in section 9
would cancel the sign-in request while it's still finishing. The screen would then get "cancelled"
instead of "wrong password".

`tagTypes` lists labels for saved answers. Section 11 uses them. `endpoints` is empty because each
feature adds its own requests, starting with signing in:

```ts
// src/features/auth/authApi.ts
import { apiSlice } from '../../services/api';

export const authApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    signIn: build.mutation<{ token: string }, { userName: string; password: string }>({
      query: (body) => ({ url: '/sessions', method: 'POST', body }),
    }),
    signOut: build.mutation<boolean, void>({
      query: () => ({ url: '/sessions/current', method: 'DELETE' }),
    }),
  }),
});

export const { useSignInMutation, useSignOutMutation } = authApi;
```

There are two kinds of request:

| Kind | Used for | When it's sent |
|---|---|---|
| `build.query` | Reading data | As soon as a component uses its hook |
| `build.mutation` | Changing something | Only when you call the function the hook gives you |

The two types in `<…>` are what the server sends back, and what you pass in. `void` means "nothing". RTK
Query makes a hook for each request and names it for you: `signIn` becomes `useSignInMutation`.

---

## 9. Signing in and out

### The store

```ts
// src/store/store.ts
import { combineReducers, configureStore, createListenerMiddleware } from '@reduxjs/toolkit';
import authReducer, { signedIn, signedOut } from '../features/auth/authSlice';
import { apiSlice } from '../services/api';

const TOKEN_KEY = 'shelf.token';

const rootReducer = combineReducers({
  auth: authReducer,
  [apiSlice.reducerPath]: apiSlice.reducer,
});

const listeners = createListenerMiddleware();

listeners.startListening({
  actionCreator: signedIn,
  effect: (action) => {
    localStorage.setItem(TOKEN_KEY, action.payload);
  },
});

listeners.startListening({
  actionCreator: signedOut,
  effect: (_action, { dispatch }) => {
    localStorage.removeItem(TOKEN_KEY);
    dispatch(apiSlice.util.resetApiState());
  },
});

export const store = configureStore({
  reducer: rootReducer,
  middleware: (getDefaultMiddleware) =>
    getDefaultMiddleware().prepend(listeners.middleware).concat(apiSlice.middleware),
});

const savedToken = localStorage.getItem(TOKEN_KEY);
if (savedToken) store.dispatch(signedIn(savedToken));

export type RootState = ReturnType<typeof rootReducer>;
export type AppDispatch = typeof store.dispatch;
```

**A *listener* runs code after an action.** A reducer may only work out new data, so anything else goes
in a listener. Here, one saves the token after `signedIn`, and one forgets it after `signedOut`.

**`localStorage`** is a small store of text the browser keeps for each website. It survives a reload. The
line near the bottom reads the saved token when the app starts, so a reload keeps you signed in.

**`resetApiState()`** throws away every saved answer. Without it, the next person to sign in on the same
browser could briefly see the last person's data.

> **Know the risk.** Any script running in the page can read `localStorage`. If an attacker gets a script
> into your page, they can take the token. For an app with sensitive data, ask the server to keep the
> token in an `HttpOnly` cookie, which scripts can't read.

Two short hooks tell TypeScript what's in your store. Always use these instead of the plain
`useSelector` and `useDispatch`:

```ts
// src/store/hooks.ts
import { useDispatch, useSelector } from 'react-redux';
import type { AppDispatch, RootState } from './store';

export const useAppSelector = useSelector.withTypes<RootState>();
export const useAppDispatch = useDispatch.withTypes<AppDispatch>();
```

### Give every screen the store

`Provider` lets every component inside it use the store. It goes in the outermost frame:

```tsx
// app/_layout.tsx
import { Slot } from 'expo-router';
import { StyleSheet, Text, View } from 'react-native';
import { Provider } from 'react-redux';
import { store } from '../src/store/store';

export default function RootLayout() {
  return (
    <Provider store={store}>
      <View style={styles.root}>
        <View style={styles.screen}>
          <Slot />
        </View>
        <Text style={styles.footer}>Shelf, a practice app</Text>
      </View>
    </Provider>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1, backgroundColor: '#fff' },
  screen: { flex: 1 },
  footer: { padding: 12, fontSize: 12, color: '#555', borderTopWidth: 1, borderTopColor: '#ddd' },
});
```

### The sign-in screen

```tsx
// src/screens/SignIn.tsx
import { useState } from 'react';
import { Redirect } from 'expo-router';
import { Pressable, StyleSheet, Text, TextInput, View } from 'react-native';
import { useSignInMutation } from '../features/auth/authApi';
import { signedIn } from '../features/auth/authSlice';
import { useAppDispatch, useAppSelector } from '../store/hooks';

export default function SignIn() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const [signIn, { isLoading }] = useSignInMutation();
  const [userName, setUserName] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);

  if (token) return <Redirect href="/books" />;

  const submit = async () => {
    setError(null);
    const result = await signIn({ userName, password });
    if (result.data) {
      dispatch(signedIn(result.data.token));
      return;
    }
    const refused = 'status' in result.error && result.error.status === 401;
    setError(refused ? 'Wrong name or password.' : "Couldn't reach the server. Try again.");
  };

  return (
    <View style={styles.form}>
      <Text style={styles.title}>Sign in to Shelf</Text>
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
      <Pressable style={styles.button} onPress={submit} disabled={isLoading} role="button">
        <Text style={styles.buttonText}>{isLoading ? 'Signing in…' : 'Sign in'}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  form: { width: '100%', maxWidth: 360, alignSelf: 'center', padding: 24, gap: 12 },
  title: { fontSize: 24, fontWeight: '600' },
  input: { borderWidth: 1, borderColor: '#999', borderRadius: 6, padding: 10, fontSize: 16 },
  error: { color: '#b00020' },
  button: { backgroundColor: '#1d4ed8', borderRadius: 6, padding: 12, alignItems: 'center' },
  buttonText: { color: '#fff', fontWeight: '600' },
});
```

```tsx
// app/sign-in.tsx
export { default } from '../src/screens/SignIn';
```

What to notice:

- **`value` and `onChangeText` work as a pair.** The box shows what's in `useState`, and each key press
  updates it.
- **`await signIn(…)` never throws.** The result has either `data` or `error`, so check which one you got.
- **`{error && <Text>…</Text>}`** shows the message only when there is one.
- **Nothing says "go to the books screen" after signing in.** The token enters the store, this component
  runs again, and the `if (token)` line redirects.
- **The `if (token)` line is below every hook**, because of the rule in section 3.

### Keep signed-out people out

This frame goes around every screen in the `(signed-in)` folder:

```tsx
// app/(signed-in)/_layout.tsx
import { Link, Redirect, Slot } from 'expo-router';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useSignOutMutation } from '../../src/features/auth/authApi';
import { signedOut } from '../../src/features/auth/authSlice';
import { useAppDispatch, useAppSelector } from '../../src/store/hooks';

export default function SignedInLayout() {
  const dispatch = useAppDispatch();
  const token = useAppSelector((state) => state.auth.token);
  const [signOut] = useSignOutMutation();

  if (!token) return <Redirect href="/sign-in" />;

  const onSignOut = async () => {
    await signOut();
    dispatch(signedOut());
  };

  return (
    <View style={styles.root}>
      <View style={styles.header}>
        <Link href="/books">Books</Link>
        <Pressable onPress={onSignOut} role="button">
          <Text>Sign out</Text>
        </Pressable>
      </View>
      <Slot />
    </View>
  );
}

const styles = StyleSheet.create({
  root: { flex: 1 },
  header: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    padding: 16,
    borderBottomWidth: 1,
    borderBottomColor: '#ddd',
  },
});
```

With no token, it sends you to `/sign-in`. Any screen you add to this folder is covered without extra
work. It also reacts to signing out: when the token goes, this frame runs again and redirects.

**Keep `sign-in.tsx` outside this folder.** Inside, the frame would redirect to a screen that redirects
again, forever.

**This is not security.** Anyone can change what runs in their own browser. The real protection is the
server, which refuses every request without a valid token. This check only saves people from seeing a page
of errors.

### Check it

1. Open `http://localhost:8081`. You land on `/sign-in`.
2. Sign in with a wrong password. You see "Wrong name or password."
3. Sign in with `demo` and `demo`. You land on `/books`.
4. Reload. You're still signed in.
5. Press "Sign out", then open `/books/1`. You're sent back to `/sign-in`.

---

## 10. The book list

### The requests

```ts
// src/features/books/booksApi.ts
import { apiSlice } from '../../services/api';

export interface Book {
  id: number;
  title: string;
  author: string;
  isRead: boolean;
}

export type BookStatus = 'read' | 'unread';

export interface BookPage {
  items: Book[];
  nextCursor: string | null;
}

export const booksApi = apiSlice.injectEndpoints({
  endpoints: (build) => ({
    getBooks: build.infiniteQuery<BookPage, BookStatus | null, string | null>({
      infiniteQueryOptions: {
        initialPageParam: null,
        getNextPageParam: (lastPage) => lastPage.nextCursor ?? undefined,
      },
      query: ({ queryArg, pageParam }) => ({
        url: '/books',
        params: { status: queryArg ?? undefined, cursor: pageParam ?? undefined },
      }),
      providesTags: ['Book'],
    }),
    getBook: build.query<Book, number>({
      query: (id) => `/books/${id}`,
      providesTags: ['Book'],
    }),
    addBook: build.mutation<Book, { title: string; author: string }>({
      query: (body) => ({ url: '/books', method: 'POST', body }),
      invalidatesTags: ['Book'],
    }),
    setBookRead: build.mutation<Book, { id: number; isRead: boolean }>({
      query: ({ id, isRead }) => ({ url: `/books/${id}`, method: 'PUT', body: { isRead } }),
      invalidatesTags: ['Book'],
    }),
  }),
});

export const {
  useGetBooksInfiniteQuery,
  useGetBookQuery,
  useAddBookMutation,
  useSetBookReadMutation,
} = booksApi;
```

**The server sends ten books at a time.** Each answer has a `nextCursor`, a bookmark for the next ten. On
the last page it's `null`. You send the bookmark back exactly as you got it.

**An *infinite query* handles a list like this.** RTK Query keeps all the pages you've loaded together, in
`data.pages`. `getNextPageParam` tells it where the next bookmark is. Returning `undefined` means there
are no more pages.

The three types in `build.infiniteQuery<…>` are one page, what the screen passes in (the filter), and the
bookmark.

### The screen

```tsx
// src/screens/Books.tsx
import { useState } from 'react';
import { Link, useLocalSearchParams, useRouter } from 'expo-router';
import { Pressable, ScrollView, StyleSheet, Text, TextInput, View } from 'react-native';
import { useAddBookMutation, useGetBooksInfiniteQuery } from '../features/books/booksApi';

const FILTERS = [
  { label: 'All', status: null },
  { label: 'Read', status: 'read' },
  { label: 'Unread', status: 'unread' },
] as const;

export default function Books() {
  const router = useRouter();
  const params = useLocalSearchParams<{ status?: string }>();
  const selected = FILTERS.find((f) => f.status === params.status) ?? FILTERS[0];
  const { data, isLoading, isError, hasNextPage, isFetching, fetchNextPage } =
    useGetBooksInfiniteQuery(selected.status);
  const [addBook, { isLoading: isAdding, isError: addFailed }] = useAddBookMutation();
  const [title, setTitle] = useState('');
  const [author, setAuthor] = useState('');

  const books = data?.pages.flatMap((page) => page.items) ?? [];

  const add = async () => {
    const result = await addBook({ title, author });
    if (result.error) return;
    setTitle('');
    setAuthor('');
  };

  return (
    <ScrollView contentContainerStyle={styles.page}>
      <View style={styles.row}>
        <TextInput style={styles.input} placeholder="Title" value={title} onChangeText={setTitle} />
        <TextInput style={styles.input} placeholder="Author" value={author} onChangeText={setAuthor} />
        <Pressable style={styles.button} onPress={add} disabled={isAdding} role="button">
          <Text>Add</Text>
        </Pressable>
      </View>
      {addFailed && <Text style={styles.error}>Couldn't add it. A book needs a title and an author.</Text>}

      <View style={styles.row}>
        {FILTERS.map((f) => (
          <Pressable
            key={f.label}
            style={[styles.button, f === selected && styles.selected]}
            onPress={() => router.setParams({ status: f.status ?? undefined })}
            role="button"
          >
            <Text>{f.label}</Text>
          </Pressable>
        ))}
      </View>

      {isLoading && <Text>Loading…</Text>}
      {isError && <Text style={styles.error}>Couldn't load the books.</Text>}
      {data && books.length === 0 && <Text>No books here yet.</Text>}

      {books.map((book) => (
        <Link key={book.id} href={{ pathname: '/books/[id]', params: { id: book.id } }} style={styles.book}>
          {book.title} by {book.author} {book.isRead ? '✓' : ''}
        </Link>
      ))}

      {hasNextPage && (
        <Pressable style={styles.button} onPress={() => fetchNextPage()} disabled={isFetching} role="button">
          <Text>{isFetching ? 'Loading…' : 'Load more'}</Text>
        </Pressable>
      )}
    </ScrollView>
  );
}

const styles = StyleSheet.create({
  page: { padding: 16, gap: 12, width: '100%', maxWidth: 720, alignSelf: 'center' },
  row: { flexDirection: 'row', flexWrap: 'wrap', gap: 8 },
  input: { flex: 1, minWidth: 160, borderWidth: 1, borderColor: '#999', borderRadius: 6, padding: 10 },
  button: { borderWidth: 1, borderColor: '#999', borderRadius: 6, padding: 10, alignItems: 'center' },
  selected: { backgroundColor: '#dbeafe', borderColor: '#1d4ed8' },
  book: { paddingVertical: 10, borderBottomWidth: 1, borderBottomColor: '#ddd' },
  error: { color: '#b00020' },
});
```

**The filter lives in the web address.** Pressing "Unread" changes the address to `/books?status=unread`,
and the screen reads the filter from there. A reload keeps it, and you can send someone the link. Don't
also keep a copy in `useState`, because the two could disagree.

**Always show four cases:** loading, failed, empty, and the list. The empty case is the one people forget.

**`key`** gives React a way to tell rows apart when the list changes. Use the item's id, not its position.

**`.map` in a `ScrollView` is fine for short lists.** It draws every row, even the ones off the screen. For
hundreds of rows, use `FlatList` from `react-native`, which draws only the rows near the visible part.

### Where does each piece of data go?

| Data | Where to keep it | Here |
|---|---|---|
| Only one component needs it | `useState` | Text being typed |
| It came from the server | RTK Query | Books |
| It should survive a reload or be in a link | The web address | The filter |
| Many parts of the app need it | The store | The token |

### Check it

You see ten books. "Load more" adds ten more. "Unread" changes the address, and a reload keeps the filter.

---

## 11. One book, and changing it

```tsx
// src/screens/BookDetail.tsx
import { useLocalSearchParams } from 'expo-router';
import { Pressable, StyleSheet, Text, View } from 'react-native';
import { useGetBookQuery, useSetBookReadMutation } from '../features/books/booksApi';

export default function BookDetail() {
  const { id } = useLocalSearchParams<{ id: string }>();
  const { data: book, isLoading } = useGetBookQuery(Number(id));
  const [setBookRead, { isLoading: isSaving }] = useSetBookReadMutation();

  if (isLoading) return <Text style={styles.page}>Loading…</Text>;
  if (!book) return <Text style={styles.page}>Couldn't load this book.</Text>;

  return (
    <View style={styles.page}>
      <Text style={styles.title}>{book.title}</Text>
      <Text>by {book.author}</Text>
      <Text>{book.isRead ? 'You have read this.' : 'Not read yet.'}</Text>
      <Pressable
        style={styles.button}
        onPress={() => setBookRead({ id: book.id, isRead: !book.isRead })}
        disabled={isSaving}
        role="button"
      >
        <Text>{book.isRead ? 'Mark as unread' : 'Mark as read'}</Text>
      </Pressable>
    </View>
  );
}

const styles = StyleSheet.create({
  page: { padding: 16, gap: 12, alignItems: 'flex-start' },
  title: { fontSize: 24, fontWeight: '600' },
  button: { borderWidth: 1, borderColor: '#999', borderRadius: 6, padding: 10 },
});
```

Press "Mark as read". The text changes, but nothing in this file updates it. That's what the tags in
`booksApi.ts` do:

```text
setBookRead finishes
   │  invalidatesTags: ['Book']     "every answer labelled Book is out of date"
   ▼
getBook has providesTags: ['Book']  "my answer is labelled Book"
   │  a screen is showing it, so RTK Query asks the server again
   ▼
the screen shows the new answer
```

Saved answers that no screen is showing are dropped, not fetched again. They load fresh the next time a
screen needs them.

**Why not change the screen yourself?** Then the screen would show what you hope happened. Asking again
shows what the server really has.

### Check it

Open a book and mark it as read. Go back to the list: the book has a tick. Then add a book with the form.
It appears at the top.

---

## 12. Live updates

So far the app asks and the server answers. If someone else adds a book, you don't see it until you
reload. Now the server will tell the app.

The browser has a built-in tool for this, `EventSource`. It opens one request that stays open, and the
server sends messages through it. If the connection drops, it reconnects by itself.

```ts
// src/features/live/liveUpdates.ts
let source: EventSource | null = null;

export function openLiveUpdates(token: string, onChange: () => void) {
  closeLiveUpdates();
  const address = `${process.env.EXPO_PUBLIC_API_URL ?? ''}/api/live`;
  source = new EventSource(`${address}?token=${encodeURIComponent(token)}`);
  source.onmessage = onChange;
}

export function closeLiveUpdates() {
  source?.close();
  source = null;
}
```

Now open it when someone signs in, and close it when they sign out. Make three changes in the store:

```ts
// src/store/store.ts
// BEFORE
import { apiSlice } from '../services/api';
// AFTER
import { closeLiveUpdates, openLiveUpdates } from '../features/live/liveUpdates';
import { apiSlice } from '../services/api';
```

```ts
// src/store/store.ts
// BEFORE
  effect: (action) => {
    localStorage.setItem(TOKEN_KEY, action.payload);
  },
// AFTER
  effect: (action, { dispatch }) => {
    localStorage.setItem(TOKEN_KEY, action.payload);
    openLiveUpdates(action.payload, () => dispatch(apiSlice.util.invalidateTags(['Book'])));
  },
```

```ts
// src/store/store.ts
// BEFORE
    localStorage.removeItem(TOKEN_KEY);
// AFTER
    localStorage.removeItem(TOKEN_KEY);
    closeLiveUpdates();
```

**The message only says that something changed.** The app then marks the `Book` answers as out of date, and
RTK Query fetches them the usual way. So there's one way for books to reach the screen, not two.

**Why open it in the store and not in a component?** Components come and go as people move around the app.
The connection should last as long as the sign-in does.

**If a component does open something**, such as a timer or a connection, use `useEffect` and return a
function that closes it:

```tsx
useEffect(() => {
  const timer = setInterval(refresh, 1000);
  return () => clearInterval(timer);
}, []);
```

`useEffect` runs code after the component appears. The function it returns runs when the component goes
away. Without it, each visit to the screen would leave another timer running.

> **The token is in the address here**, because `EventSource` can't send headers. Servers often write
> addresses to their logs, so a real app should use a cookie or a token that expires quickly.

`EventSource` only goes one way, from server to browser. If both sides need to send, look at `WebSocket`.

### Check it

Open the app in two browser windows and sign in to both. Add a book in one. It appears in the other
without a reload.

---

## 13. Code that only works in a browser

Sometimes you want something only a browser has, such as a chart library or a special HTML tag. Put it in a
file ending in `.web.tsx`, with a plain version for phones next to it:

```bash
mkdir -p src/components
```

```tsx
// src/components/ReadBar.web.tsx
export default function ReadBar({ read, total }: { read: number; total: number }) {
  return <progress value={read} max={total} aria-label={`${read} of ${total} read`} style={{ width: '100%' }} />;
}
```

```tsx
// src/components/ReadBar.tsx
import { Text } from 'react-native';

export default function ReadBar({ read, total }: { read: number; total: number }) {
  return (
    <Text>
      {read} of {total} read
    </Text>
  );
}
```

Use it in the list, with a normal import that has no `.web` in it:

```tsx
// src/screens/Books.tsx
// BEFORE
import { useAddBookMutation, useGetBooksInfiniteQuery } from '../features/books/booksApi';
// AFTER
import ReadBar from '../components/ReadBar';
import { useAddBookMutation, useGetBooksInfiniteQuery } from '../features/books/booksApi';
```

```tsx
// src/screens/Books.tsx
// BEFORE
      {data && books.length === 0 && <Text>No books here yet.</Text>}
// AFTER
      {data && books.length === 0 && <Text>No books here yet.</Text>}
      {books.length > 0 && <ReadBar read={books.filter((b) => b.isRead).length} total={books.length} />}
```

The web build picks `ReadBar.web.tsx`, and a phone build picks `ReadBar.tsx`. Both must accept the same
inputs, because TypeScript checks only the plain one. The bar counts only the books loaded so far.

For a small difference, check the platform instead: `Platform.OS === 'web'`, with `Platform` from
`react-native`.

**This app isn't ready for phones yet.** `localStorage` and `EventSource` are browser features too. A phone
version would need replacements for both, such as the `expo-secure-store` package for the token.

---

## 14. Tests

Jest is the program that runs the tests. Install it:

```bash
npx expo install jest-expo jest @types/jest babel-preset-expo --dev
npm pkg set scripts.test=jest jest.preset=jest-expo/web
npm pkg set "jest.setupFiles[0]=<rootDir>/jest.setup.js"
```

Add two small files, and replace `tsconfig.json`:

```js
// babel.config.js
module.exports = function (api) {
  api.cache(true);
  return { presets: ['babel-preset-expo'] };
};
```

```js
// jest.setup.js
process.env.EXPO_PUBLIC_API_URL = 'http://localhost:4000';
```

```jsonc
// tsconfig.json
{
  "extends": "expo/tsconfig.base",
  "compilerOptions": {
    "strict": true,
    "types": ["jest"]
  }
}
```

- `babel.config.js` lets Jest read TypeScript.
- `jest.setup.js` sets the server's address before any of your code loads.
- `"types": ["jest"]` tells TypeScript about words like `test` and `expect`.

Now test the two rules that would hurt most if they broke:

```ts
// src/features/books/booksApi.test.ts
/** @jest-environment node */
import { configureStore } from '@reduxjs/toolkit';
import { apiSlice } from '../../services/api';
import authReducer, { signedIn } from '../auth/authSlice';
import { booksApi } from './booksApi';

const book = { id: 1, title: 'Dune', author: 'Frank Herbert', isRead: false };

function makeTestStore() {
  return configureStore({
    reducer: { auth: authReducer, [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefaultMiddleware) => getDefaultMiddleware().concat(apiSlice.middleware),
  });
}

function answerWith(status: number, body: unknown) {
  return jest
    .spyOn(globalThis, 'fetch')
    .mockImplementation(async () => Response.json(body, { status }));
}

afterEach(() => jest.restoreAllMocks());

test('marking a book as read loads the book again', async () => {
  const fetchMock = answerWith(200, book);
  const store = makeTestStore();
  const query = store.dispatch(booksApi.endpoints.getBook.initiate(1));
  await query;

  await store.dispatch(booksApi.endpoints.setBookRead.initiate({ id: 1, isRead: true }));
  await Promise.all(store.dispatch(apiSlice.util.getRunningQueriesThunk()));

  const methods = fetchMock.mock.calls.map(([request]) => (request as Request).method);
  expect(methods).toEqual(['GET', 'PUT', 'GET']);
  query.unsubscribe();
  store.dispatch(apiSlice.util.resetApiState());
});

test('a 401 signs the user out', async () => {
  answerWith(401, { message: 'Sign in first.' });
  const store = makeTestStore();
  store.dispatch(signedIn('old-token'));

  await store.dispatch(booksApi.endpoints.getBook.initiate(1, { subscribe: false }));

  expect(store.getState().auth.token).toBeNull();
  store.dispatch(apiSlice.util.resetApiState());
});
```

- **The first line** runs the test in Node, not in a pretend browser. RTK Query needs `fetch`, which Jest's
  pretend browser doesn't have.
- **`answerWith`** replaces `fetch`, so no server is needed.
- **`resetApiState()` at the end** stops RTK Query's clean-up timers. Without it, the tests pass but Jest
  doesn't exit straight away.

Run the tests, and check the types in the whole project:

```bash
npm test
npx tsc --noEmit
```

You should see two passing tests, and nothing at all from the second command.

---

## 15. Build it for a real web server

```bash
npx expo export --platform web
```

This writes the finished site to `dist/`: one `index.html`, plus JavaScript and pictures. Any web server can
hand these files out. You need to get two things right.

**1. Unknown addresses must return `index.html`.** There's no file called `/books/12`. If someone opens that
address, the server must send `index.html`, and the router then draws the screen. In nginx, a common web
server, that's one rule:

```nginx
location / {
    try_files $uri /index.html;
}
```

If you forget it, the app works until someone reloads, and then they get a "404 not found" page.

**2. The app must know where the server is.** `.env.development` isn't used in this build, so the address is
empty and requests go to the server the page came from. The simplest setup is one web server that sends
`/api/` on to your real server and hands out files for everything else. The browser then sees one address,
and CORS never comes up.

If your server is at another address, set it when you build. The value is fixed at that moment:

```bash
EXPO_PUBLIC_API_URL=https://api.example.com npx expo export -p web --clear
```

`-p` is short for `--platform`. **Don't leave out `--clear`.** Expo keeps built files to save time, and they can still hold the old address.
Part of the app then calls the wrong server.

To try the finished site on your own machine, stop `npm run web`, keep the practice server running, and use:

```bash
EXPO_PUBLIC_API_URL=http://localhost:4000 npx expo export -p web --clear
npx serve dist --single --listen 8081
```

`--single` is that tool's version of the first rule. On Windows, set the variable in its own command first.

---

## 16. When something goes wrong

| What you see | Likely cause |
|---|---|
| `Unexpected text node` in the browser's console | Text directly inside a `View`. Wrap it in `Text`. |
| The page won't scroll | The content isn't in a `ScrollView`, or a box around it is missing `flex: 1`. |
| Things stack up when you wanted a row | The default is a column. Add `flexDirection: 'row'`. |
| Text ignores the colour you set | The colour is on the `View`. Put it on the `Text`. |
| `Rendered fewer hooks than expected` | A hook is below an early `return`, or inside an `if`. |
| `could not find react-redux context value` | The component is outside `Provider`. |
| The screen doesn't update after a change | The query is missing `providesTags`, or the mutation is missing `invalidatesTags`. |
| Every request fails, and the console mentions CORS | The page isn't on port 8081, or the practice server isn't running. |
| Requests go to the wrong server | You changed `EXPO_PUBLIC_API_URL` without restarting `npm run web`, or built without `--clear`. |
| You're suddenly signed out | You restarted the practice server. It forgets every token. |
| Strange errors after changing settings | Clear Expo's saved files: `npx expo start --web --clear`. |

Two browser tools help most. The **Network** tab shows every request and its answer. The **Elements** tab
shows the HTML your components turned into.

---

## 17. Practice on your own

Try these without looking back first. Each one uses ideas from the sections named.

1. **Add an "About" screen** at `/about`, with a link in the header. It should need a sign-in.
   *(Sections 5 and 9.)*
2. **Show "Book not found"** when the server answers 404, and keep the other message for everything else.
   Hint: `useGetBookQuery` also returns `error`. *(Sections 9 and 11.)*
3. **Add a "Delete" button** to the book screen. You'll need a new request in the practice server, a new
   mutation, and a way back to the list. *(Sections 6, 8 and 11.)*
4. **Write a test** that adding a book loads the list again. *(Section 14.)*

You're done with each one when it works in the browser and `npx tsc --noEmit` prints nothing.

---

## 18. Words used here

| Word | Meaning |
|---|---|
| **action** | A small object that says what happened, sent to the store |
| **component** | A function that returns what should be on the screen |
| **CORS** | Cross-Origin Resource Sharing: the browser rule about reading answers from another address |
| **cursor** | A bookmark from the server, used to get the next page of a list |
| **dispatch** | To send an action to the store |
| **flexbox** | The layout system that lines boxes up in rows and columns |
| **hook** | A function starting with `use`, called at the top of a component |
| **infinite query** | A request for a list that loads one page at a time |
| **layout** | A `_layout.tsx` file: the frame around the screens in its folder |
| **listener** | Code that runs after a chosen action |
| **mutation** | A request that changes something on the server |
| **query** | A request that reads data |
| **reducer** | A function that works out the store's new data after an action |
| **single-page app** | A website with one HTML page, where JavaScript draws every screen |
| **slice** | One area of the store, with its reducers and actions |
| **store** | The one object that holds the app's shared data |
| **tag** | A label on saved answers. Marking it out of date makes them load again. |
| **token** | A secret text that proves you're signed in |
