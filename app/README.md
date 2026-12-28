# app: the Aurum web app

This is the start of the Aurum web app, built with Expo (a toolkit for building one app that runs on
the web, iPhone and Android). You can sign in and out. The dashboard is still a placeholder.

- `app/`: the web addresses. Each route file is one line pointing to a screen.
- `src/screens/`: the screens themselves.
- `src/store/aurumStore.ts`: the shared data store.
- `src/services/api.ts`: the one place that calls the server.

`docs/react-native-web-tutorial.md` explains every file.

## Running it

Start the API first (see the root README), then:

```bash
npm install
npm run web
```

## What happened to the chart experiment (D-2)

This folder used to hold a test bed for comparing three chart libraries. The website uses
`lightweight-charts`, chosen without running the comparison. Whether phones need a different chart is
decided later, when there's a real phone to test on. The test bed and its made-up price generator have
been deleted.

`react-native-gesture-handler` and `react-native-reanimated` stay. A chart you can drag and zoom needs
them whichever library wins.

Read D-2 in `ops/decisions/decisions.md` before assuming `lightweight-charts` beat anything.
