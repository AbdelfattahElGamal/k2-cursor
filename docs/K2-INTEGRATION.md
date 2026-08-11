# Integrating the K2 Weather API with K2 Five / Nintex K2

This guide explains how to connect this ASP.NET Core REST API to **K2** so that:

1. K2 can **call** the API to read weather information.
2. K2 can **post** workflow status updates back to the API.
3. All calls use a **Bearer token** (`Authorization: Bearer …`).

The patterns below apply to **K2 Five** (on-prem / Azure) using Designer and Management. Concepts also map to Nintex Automation / K2 Cloud with REST service brokers where available.

---

## 1. Architecture overview

```
┌─────────────────────┐         Bearer token          ┌──────────────────────┐
│  K2 Workflow /      │  ──── GET /api/weather ────►  │  K2 Weather API      │
│  SmartObject /      │                               │  (ASP.NET Core)      │
│  Rest Service       │  ◄─── JSON weather data ────  │                      │
│                     │                               │                      │
│                     │  ──── POST /api/workflow/ ──► │  Stores status       │
│                     │         status                │  (in-memory demo)    │
└─────────────────────┘                               └──────────────────────┘
```

**Recommended K2 path**

| Step | K2 artifact | Role |
|------|-------------|------|
| 1 | Rest Service instance | Points at the API base URL + Bearer header |
| 2 | SmartObjects | Generated from GET weather and POST status methods |
| 3 | Workflow activities | SmartObject methods used in Server Events / Rest Service steps |

---

## 2. Deploy and secure the API

1. Host the API on IIS, Azure App Service, Kubernetes, or Kestrel behind a reverse proxy.
2. Use **HTTPS** in production (required for Bearer tokens over the network).
3. Change these values in configuration (environment variables or `appsettings`):

| Setting | Purpose |
|---------|---------|
| `Authentication:ApiKey` | Static Bearer token for K2 (simplest) |
| `Authentication:ClientId` / `ClientSecret` | Used to mint JWTs via `/api/auth/token` |
| `Authentication:JwtSecret` | JWT signing key (min 32 characters) |

Example environment variables:

```bash
Authentication__ApiKey=your-long-random-secret
Authentication__ClientId=k2-client
Authentication__ClientSecret=your-client-secret
Authentication__JwtSecret=your-32-plus-character-signing-key
```

4. Confirm from a machine that can reach K2:

```bash
curl -i https://api.contoso.com/api/weather?city=Pretoria \
  -H "Authorization: Bearer your-long-random-secret"
```

You should receive `200` and a JSON array.

---

## 3. Choose a Bearer token strategy for K2

### Option A — Static API key (recommended for first integration)

K2 sends the same secret on every call:

```http
Authorization: Bearer your-long-random-secret
```

**Pros:** Easy to configure in Rest Service Broker headers; no token refresh logic.  
**Cons:** Shared secret must be rotated carefully; treat it like a password.

### Option B — JWT via client credentials

1. K2 (or a middleware) calls `POST /api/auth/token`:

```json
{
  "clientId": "k2-client",
  "clientSecret": "your-client-secret"
}
```

2. Response:

```json
{
  "accessToken": "eyJhbGciOiJIUzI1NiIs...",
  "tokenType": "Bearer",
  "expiresIn": 3600
}
```

3. Subsequent K2 calls use `Authorization: Bearer {accessToken}`.

**Pros:** Short-lived tokens.  
**Cons:** Needs a token-acquisition step before each call (or caching until expiry). In classic K2 Rest brokers this is often done with a prior SmartObject method or custom code.

For most K2 Rest Service Broker setups, **Option A** is the practical starting point.

---

## 4. Register the REST service in K2 Management

### 4.1 Create a Rest Service instance

1. Open **K2 Management** → **Integration** → **Service Instances** (or Service Types → Rest Service).
2. Ensure the **Rest Service** service type is registered (standard in K2 Five).
3. Create a new **Service Instance**, for example:
   - **Display Name:** `K2 Weather API`
   - **System Name:** `K2WeatherApi`
4. Set the **Base URI** to your API root, e.g. `https://api.contoso.com/`  
   Do **not** include `/api/weather` here — only the host/base path.

### 4.2 Configure authentication headers

In the service instance authentication / HTTP headers section:

| Header name | Header value |
|-------------|--------------|
| `Authorization` | `Bearer your-long-random-secret` |
| `Content-Type` | `application/json` (usually set per method for POST) |
| `Accept` | `application/json` |

Notes:

- Some Rest Service UIs have a dedicated **Bearer Token** / **OAuth** auth type. If available, select Bearer and paste the API key (without the `Bearer ` prefix if the UI adds it automatically).
- If the UI only supports custom headers, use the full value `Bearer your-long-random-secret`.
- Store secrets according to your security policy; avoid committing them to source control.

### 4.3 Discover or define endpoints

Depending on your K2 version you can:

- Import an **OpenAPI / Swagger** document from `https://api.contoso.com/swagger/v1/swagger.json`, or
- Manually add methods that map to the API routes below.

#### Method 1 — Get weather forecast

| Property | Value |
|----------|-------|
| HTTP verb | `GET` |
| Relative URI | `/api/weather` |
| Query parameters | `city` (string, optional), `days` (int, optional) |
| Response | JSON array of weather objects |

Example response property mapping:

| JSON property | Suggested SmartObject property |
|---------------|--------------------------------|
| `date` | `Date` |
| `temperatureC` | `TemperatureC` |
| `temperatureF` | `TemperatureF` |
| `summary` | `Summary` |
| `city` | `City` |

#### Method 2 — Get weather by city

| Property | Value |
|----------|-------|
| HTTP verb | `GET` |
| Relative URI | `/api/weather/{city}` |
| Path parameter | `city` |
| Response | Single weather object |

#### Method 3 — Post workflow status

| Property | Value |
|----------|-------|
| HTTP verb | `POST` |
| Relative URI | `/api/workflow/status` |
| Body | JSON (see schema below) |
| Response | `201 Created` with confirmation payload |

Request body schema:

```json
{
  "processInstanceId": "string (required)",
  "processName": "string (required)",
  "status": "string (required)",
  "folio": "string (optional)",
  "activityName": "string (optional)",
  "comment": "string (optional)",
  "statusChangedAt": "2026-08-11T16:00:00Z (optional)",
  "dataFields": {
    "AnyField": "value"
  }
}
```

---

## 5. Generate SmartObjects

1. In K2 Management, open the Rest Service instance → **Generate SmartObjects** (or create them from the service object methods).
2. Create SmartObjects such as:
   - `SO Weather Forecast` → method `GetWeather` (list)
   - `SO Weather By City` → method `GetByCity` (read)
   - `SO Workflow Status` → method `PostStatus` (create / execute)
3. Test each SmartObject method from **SmartObject Tester** / Management before using them in a workflow.

**SmartObject Tester checklist**

- [ ] Call `GetWeather` with `city=Cape Town`, `days=3` → returns rows.
- [ ] Call without `Authorization` configured → expect failure (`401`).
- [ ] Call `PostStatus` with sample JSON → returns success / created id.
- [ ] Confirm API logs show the received process instance and status.

---

## 6. Use the API inside a K2 workflow

### 6.1 Consume weather data (K2 → API)

Typical pattern: a **Server Event** (or REST / SmartObject step) that loads weather into process data fields.

1. Create process data fields, for example:
   - `City` (Text)
   - `WeatherSummary` (Text)
   - `TemperatureC` (Number)
2. In the workflow, add a **SmartObject method** step:
   - SmartObject: `SO Weather By City`
   - Method: `GetByCity`
   - Input: map `city` ← `City` data field (or a form control)
3. Map outputs:
   - `Summary` → `WeatherSummary`
   - `TemperatureC` → `TemperatureC`
4. Downstream steps (email, approval form, decision) can use those fields.

**Example business use:** a facilities workflow that chooses HVAC settings or outdoor work approval based on temperature.

### 6.2 Push workflow status to the API (K2 → API POST)

Typical pattern: after an approval or at process completion, notify an external system.

1. Create a Server Event / SmartObject step after the activity whose status you want to publish (e.g. after “Manager Approval” or on the End step).
2. Call `SO Workflow Status` → `PostStatus`.
3. Map inputs from K2 system / data fields:

| API field | Suggested K2 source |
|-----------|---------------------|
| `processInstanceId` | Process Instance ID (system field) |
| `processName` | Process Name / hard-coded name |
| `status` | Literal `Completed` / `Approved` / activity outcome |
| `folio` | Folio |
| `activityName` | Current activity name or literal |
| `comment` | Approver comment data field |
| `dataFields` | Optional map of extra process data |

4. Handle errors: configure the step to retry or route to an Error activity if the HTTP call fails (network / `401` / `500`).

### 6.3 Example JSON body built in K2

If you use a raw REST step with a string template:

```json
{
  "processInstanceId": "[ProcessInstanceID]",
  "processName": "[ProcessName]",
  "status": "Completed",
  "folio": "[Folio]",
  "activityName": "Notify External System",
  "comment": "[ApprovalComment]",
  "dataFields": {
    "Requester": "[Originator]",
    "Outcome": "[Outcome]"
  }
}
```

Replace bracketed tokens with your designer’s expression / data field syntax.

---

## 7. Forms and SmartForms (optional)

- Bind a **Dropdown / Text box** for City on a SmartForm.
- On form load or button click, execute the Weather SmartObject and display `Summary` and `TemperatureC`.
- Keep the Bearer token **only** on the server-side Rest Service instance — never embed the API key in browser JavaScript.

---

## 8. Network and security checklist

| Item | Guidance |
|------|----------|
| Connectivity | K2 server must resolve and reach the API host (firewall, NSG, proxy). |
| TLS | Prefer HTTPS; install trusted certificates on K2 hosts if using private CA. |
| CORS | Not required for server-side K2 Rest calls (browser CORS only). |
| Auth failures | `401` usually means missing/wrong Bearer token in the service instance. |
| Payload size | Keep `dataFields` small; avoid attaching large documents in the status POST. |
| Idempotency | This demo stores every POST; production APIs may key on `processInstanceId` + `status`. |
| Secrets | Rotate `ApiKey` / client secrets periodically; update the K2 service instance header. |

---

## 9. Troubleshooting

| Symptom | Likely cause | Fix |
|---------|--------------|-----|
| `401 Unauthorized` | Missing or wrong Bearer token | Check `Authorization` header on the Rest Service instance |
| `404 Not Found` | Wrong base URI or relative path | Base URI should be host only; method path `/api/weather` |
| `400 Bad Request` on POST | Missing required fields | Ensure `processInstanceId`, `processName`, `status` are mapped |
| Timeout | Network / DNS / TLS | Test with `curl` from the K2 server |
| Empty SmartObject result | JSON property name mismatch | Align property names/casing with the API JSON |
| Works in Swagger, fails in K2 | Header not applied to instance | Re-save auth headers; regenerate SmartObjects if needed |

**Server-side verification**

```bash
# Should succeed
curl -s -o /dev/null -w "%{http_code}\n" \
  https://api.contoso.com/api/weather \
  -H "Authorization: Bearer your-long-random-secret"

# Should return 401
curl -s -o /dev/null -w "%{http_code}\n" \
  https://api.contoso.com/api/weather
```

---

## 10. End-to-end acceptance scenario

1. Start or deploy the API with a known API key.
2. Register Rest Service + SmartObjects in K2.
3. Start a test workflow that:
   - Reads weather for a city into data fields.
   - Completes an approval.
   - Posts status `Completed` to `/api/workflow/status`.
4. Call `GET /api/workflow/status` (with Bearer token) and confirm the K2 instance appears.
5. Confirm weather values appear on the form or in an email step.

---

## 11. Production hardening suggestions

- Replace the in-memory `WorkflowStatusStore` with SQL Server / Cosmos DB / etc.
- Move secrets to Azure Key Vault, Kubernetes secrets, or environment variables.
- Add request logging / Application Insights correlated by `processInstanceId`.
- Consider mutual TLS or IP allow-listing between K2 and the API in addition to Bearer auth.
- Version the API (`/api/v1/...`) before publishing many SmartObjects.

---

## Quick reference — API contract for K2 builders

**GET** `/api/weather?city={city}&days={days}`  
Header: `Authorization: Bearer {token}`  
Returns: array of `{ date, temperatureC, temperatureF, summary, city }`

**POST** `/api/workflow/status`  
Header: `Authorization: Bearer {token}`  
Body: `{ processInstanceId, processName, status, folio?, activityName?, comment?, statusChangedAt?, dataFields? }`  
Returns: `201` with stored confirmation including `id` and `receivedAt`
