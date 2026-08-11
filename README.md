# K2 Weather API

ASP.NET Core 8 Web API that exposes weather data to **K2** and accepts **workflow status** callbacks from K2. All business endpoints require a **Bearer token**.

## Endpoints

| Method | Path | Auth | Purpose |
|--------|------|------|---------|
| `POST` | `/api/auth/token` | None | Issue a JWT using client credentials |
| `GET` | `/api/weather?city=&days=` | Bearer | Multi-day weather forecast for K2 |
| `GET` | `/api/weather/{city}` | Bearer | Current-day weather for a city |
| `POST` | `/api/workflow/status` | Bearer | Receive workflow status from K2 |
| `GET` | `/api/workflow/status` | Bearer | List received status updates (demo) |

## Authentication

Two Bearer modes are supported:

1. **Static API key** (simplest for K2 Rest Service Broker):
   ```http
   Authorization: Bearer k2-demo-api-key-change-me
   ```
2. **JWT** from `POST /api/auth/token` with `clientId` / `clientSecret`, then:
   ```http
   Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
   ```

Configure credentials in `appsettings.json` under `Authentication` (change defaults before production).

## Run locally

```bash
export PATH="$HOME/.dotnet:$PATH"
cd src/K2WeatherApi
dotnet run --urls http://localhost:5080
```

Open Swagger: http://localhost:5080/swagger

## Sample requests

**Weather**

```bash
curl -s http://localhost:5080/api/weather?city=Cape%20Town&days=3 \
  -H "Authorization: Bearer k2-demo-api-key-change-me"
```

**Workflow status from K2**

```bash
curl -s -X POST http://localhost:5080/api/workflow/status \
  -H "Authorization: Bearer k2-demo-api-key-change-me" \
  -H "Content-Type: application/json" \
  -d '{
    "processInstanceId": "12345",
    "processName": "Leave Approval",
    "status": "Completed",
    "folio": "LA-2026-001",
    "activityName": "Notify External System",
    "comment": "Approved by manager"
  }'
```

## K2 integration

See the full step-by-step guide: [docs/K2-INTEGRATION.md](docs/K2-INTEGRATION.md)
