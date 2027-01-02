# Aurum

Aurum tracks the price of gold, records when it moves sharply, and explains why, using an AI model
that runs on my own machine. It's a personal project, used by me alone.

## What it does

- Checks the gold price every minute. Two backup price services are optional, and off by default.
- Saves every price, and records the big moves.
- Sends each new price to connected apps as it arrives.
- Collects gold news and economic figures, such as inflation and jobs reports.
- Explains each big move from that news and those figures, and checks the explanation.
- Shows it all in a web app: the live price and its chart, the moves, their explanations and the
  economic figures.

## Running it

You need Docker, an NVIDIA graphics card for the AI model, and three API keys:

- [GoldAPI](https://www.goldapi.io), on the paid Pro plan. The free plan's 100 requests a month run out
  within two hours.
- [FRED](https://fred.stlouisfed.org) (economic data), free.
- [BLS](https://data.bls.gov/registrationEngine/) (US jobs and inflation figures), free.

The backups, [API Ninjas](https://api-ninjas.com) and [MetalpriceAPI](https://metalpriceapi.com), need a
key only if you switch them on.

**1. Add your settings.** Copy the example file, then fill in the three keys and a database password.
The password appears on three lines, and they must match.

```bash
cp .env.example .env
```

**2. Set up storage and download the AI models** (about 10 GB, once per machine).

```bash
docker volume create aurum_aurum-postgres-data
docker volume create aurum_aurum-ollama-models
docker compose up -d ollama
docker exec aurum-ollama ollama pull gemma4:12b-it-qat
docker exec aurum-ollama ollama pull nomic-embed-text
```

**3. Start it.**

```bash
docker compose up --build
```

**4. Create your account**, in a second terminal. The first account is the Admin. The password needs
at least 12 characters.

```bash
curl -X POST localhost:8080/api/v1/users -H 'Content-Type: application/json' \
     -d '{"userName":"admin","password":"choose-a-long-password"}'
```

**5. Open the app** at <http://localhost:8000> and sign in.

You can also try every endpoint at <http://localhost:8080/swagger>. Sign in with
`POST /api/v1/sessions`, press **Authorize** and paste the token.

## Running the tests

Docker must be running.

```bash
dotnet test                 # the API
cd app && pnpm install && pnpm test   # the web app; needs pnpm (app/README.md)
```

## More documentation

| To find out | Read |
|---|---|
| How the code works, and how to do common tasks | [docs/code-overview.md](docs/code-overview.md) |
| Why it was built this way | [ops/decisions/decisions.md](ops/decisions/decisions.md) |
| How the web app works, file by file | [docs/react-native-web-tutorial.md](docs/react-native-web-tutorial.md) |
| Running the web app while developing it | [app/README.md](app/README.md) |
| What's being built now | [ops/phase-4-todo.md](ops/phase-4-todo.md) |
