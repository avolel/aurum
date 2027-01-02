# app: the Aurum web app

The Aurum web app, built with Expo (a toolkit for building one app that runs on the web, iPhone and
Android). It runs in a browser today. You sign in, then see the live gold price and its chart, the
big moves and their explanations, and the economic figures. Anyone can edit their own profile and
password, and an Admin also gets a screen to create and manage users.

- `app/`: the web addresses. Each route file is one line pointing to a screen.
- `src/screens/`: the screens themselves.
- `src/features/`: the calls to the server and the live connection, one folder per area.
- `src/store/aurumStore.ts`: the shared data store.
- `src/services/api.ts`: the one place that calls the server.

`docs/react-native-web-tutorial.md` explains every file.

## Running it in development

While developing, the Expo dev server serves the app on `http://localhost:8081` and rebuilds it on
every save. The app calls the API directly on `http://localhost:8080`.

**1. Start the API**, from the repository root. Follow the root README's first steps, then:

```bash
docker compose up --build
```

The repository's `.env` must say `ASPNETCORE_ENVIRONMENT=Development`. `.env.example` does. In any
other mode the API refuses calls from `localhost:8081`, and signing in fails with "Couldn't sign in".
This rule is called CORS (Cross-Origin Resource Sharing): a browser only lets a page read answers
from another address if that address allows it.

**2. Create an account** if there isn't one yet. The root README's step 4 shows the `curl` command.
The first account is the Admin.

**3. Start the app**, in a second terminal:

The app uses pnpm, not npm, to install its packages (D-46). If you don't have it, run
`npm install -g pnpm@12.31.0` once.

```bash
cd app
pnpm install    # the first time, and after package.json changes
pnpm web
```

Open `http://localhost:8081` and sign in.

The API's address comes from `EXPO_PUBLIC_API_URL` in `app/.env.development`. If the API runs
somewhere else, change it there and restart `pnpm web`: the value is fixed when the app is built.

## Tests and type checks

```bash
cd app
pnpm test                 # Jest: the live connection, the chart's rules, the price, explanation and user calls, a refused sign-in
pnpm exec tsc --noEmit    # checks every TypeScript file, writes nothing
```

## The built app

`docker compose up --build` also builds the app into the `web` container, at
`http://localhost:8000`. There, nginx serves the finished files and passes `/api` and `/hubs` on to
the API, so the browser sees one address and no CORS is needed. `docs/code-overview.md` section 15
explains how.

To build the same files by hand:

```bash
pnpm exec expo export --platform web    # writes the finished site to dist/
```

## What happened to the chart experiment (D-2)

This folder used to hold a test bed for comparing three chart libraries. The website uses
`lightweight-charts`, chosen without running the comparison. Whether phones need a different chart is
decided later, when there's a real phone to test on. The test bed and its made-up price generator have
been deleted.

`react-native-gesture-handler` and `react-native-reanimated` stay. A chart you can drag and zoom needs
them whichever library wins.

Read D-2 in `ops/decisions/decisions.md` before assuming `lightweight-charts` beat anything.
