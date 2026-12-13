# Aurum

Aurum tracks the price of gold, records when it moves sharply, and explains why, using an AI model
that runs on my own machine. It's a personal project, used by me alone.

## What it does

- Checks the gold price every 15 minutes. If one price service fails, it tries the next.
- Saves every price, and records the big moves.
- Sends each new price to connected apps as it arrives.
- Collects gold news and economic figures, such as inflation and jobs reports.
- Explains each big move from that news and those figures, and checks the explanation.

The server side works today. There's no endpoint for the explanations yet, and the app screens come
after.

## Running it

You need Docker, an NVIDIA graphics card for the AI model, and free API keys from
[GoldAPI](https://www.goldapi.io), [API Ninjas](https://api-ninjas.com),
[MetalpriceAPI](https://metalpriceapi.com), [FRED](https://fred.stlouisfed.org) (economic data) and
[BLS](https://data.bls.gov/registrationEngine/) (US jobs and inflation figures).

**1. Add your settings.** Copy the example file, then fill in the five keys and a database password.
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

**5. Sign in and get the gold price.** This uses `jq`, a small tool that reads JSON.

```bash
TOKEN=$(curl -s -X POST localhost:8080/api/v1/sessions -H 'Content-Type: application/json' \
     -d '{"userName":"admin","password":"choose-a-long-password"}' | jq -r .data.token)
curl localhost:8080/api/v1/price/live -H "Authorization: Bearer $TOKEN"
```

You can also try every endpoint in the browser at <http://localhost:8080/swagger>. Press
**Authorize** and paste the token.

## Running the tests

Docker must be running.

```bash
dotnet test
```

## More documentation

| To find out | Read |
|---|---|
| How the code works, and how to do common tasks | [docs/code-overview.md](docs/code-overview.md) |
| Why it was built this way | [ops/decisions/decisions.md](ops/decisions/decisions.md) |
| What's being built now | [ops/phase-2-todo.md](ops/phase-2-todo.md) |
