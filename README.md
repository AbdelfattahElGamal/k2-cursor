# K2 Weather API

ASP.NET Core 8 Web API that returns a **complex nested weather object** to **K2**, accepts **workflow status** callbacks, and **validates Bearer JWTs issued by Keycloak**.

K2 must obtain tokens from Keycloak (`client_credentials`). The API does not issue production tokens.

## Endpoints

| Method | Path | Auth | Purpose |
|--------|------|------|---------|
| `GET` | `/api/weather?city=&days=` | Keycloak Bearer JWT | Nested weather report for SmartForms |
| `GET` | `/api/weather/{city}` | Keycloak Bearer JWT | Same report by city path |
| `POST` | `/api/workflow/status` | Keycloak Bearer JWT | Receive workflow status from K2 |
| `GET` | `/api/workflow/status` | Keycloak Bearer JWT | List received statuses (demo) |
| `POST` | `/api/dev/token` | None (Development only) | Local Keycloak-shaped JWT for smoke tests |

## Nested weather shape (high level)

```text
WeatherReport
├── location (city, region, country, coordinates, timezone)
├── current (temperature, feelsLike, condition, wind, pressure, ...)
├── forecast.days[] (daily temp, condition, precipitation, astronomy)
├── alerts[]
├── airQuality (index, category, pollutants)
└── source
```

## Authentication (Keycloak)

Production config:

```json
"Authentication": {
  "Keycloak": {
    "Authority": "https://keycloak.contoso.com/realms/k2",
    "Audience": "k2-weather-api",
    "K2ClientId": "k2-rest-client",
    "RequireHttpsMetadata": true
  }
}
```

K2 Rest Service Instance must use **OAuth 2.0 client credentials** against:

`{Authority}/protocol/openid-connect/token`

Optional local Keycloak: `docker compose -f docker-compose.keycloak.yml up -d` (imports `keycloak/k2-realm.json`).

## Run locally (Development signing key)

```bash
export PATH="$HOME/.dotnet:$PATH"
cd src/K2WeatherApi
dotnet run --urls http://localhost:5080
```

```bash
TOKEN=$(curl -s -X POST http://localhost:5080/api/dev/token | jq -r .access_token)
curl -s http://localhost:5080/api/weather?city=Cape%20Town&days=3 \
  -H "Authorization: Bearer $TOKEN" | jq .
```

Swagger: http://localhost:5080/swagger

## K2 integration (full tutorial)

See **[docs/K2-INTEGRATION.md](docs/K2-INTEGRATION.md)** for:

- Architecture diagrams (Keycloak + K2 + API)
- K2 theory (brokers, instances, SmartObjects, associations, method chaining, SmartForms, workflows)
- Keycloak realm/client setup
- Step-by-step Rest Service OAuth configuration
- Parsing nested JSON with **method chaining** into a SmartForm
- Workflow status callback

**SmartObject Reference worked example:** [docs/SMARTOBJECT-REFERENCE-EXAMPLE.md](docs/SMARTOBJECT-REFERENCE-EXAMPLE.md)
