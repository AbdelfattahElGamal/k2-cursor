# K2 + Keycloak + Complex Weather API — Complete Integration Guide

This guide explains the full solution: a **complex nested weather JSON** API, **Keycloak-issued Bearer tokens** consumed by **K2**, token **validation** inside the ASP.NET Core API, and **method chaining** to populate a **SmartForm**.

It also teaches the **K2 theory** behind every artifact you configure.

---

## Table of contents

1. [Solution architecture](#1-solution-architecture)
2. [K2 theory — concepts explained](#2-k2-theory--concepts-explained) (includes [SmartObject references](#213-smartobject-references-detailed))
3. [Complex weather contract](#3-complex-weather-contract)
4. [Keycloak setup (identity server)](#4-keycloak-setup-identity-server)
5. [Weather API — validate Keycloak JWTs](#5-weather-api--validate-keycloak-jwts)
6. [K2 step-by-step — Rest Service & OAuth](#6-k2-step-by-step--rest-service--oauth)
7. [K2 step-by-step — SmartObjects for nested JSON](#7-k2-step-by-step--smartobjects-for-nested-json)
8. [Method chaining to fill a SmartForm](#8-method-chaining-to-fill-a-smartform)
9. [Workflow status callback](#9-workflow-status-callback)
10. [End-to-end acceptance test](#10-end-to-end-acceptance-test)
11. [Troubleshooting](#11-troubleshooting)

**Worked example:** [SmartObject Reference detailed example](SMARTOBJECT-REFERENCE-EXAMPLE.md) — full Outdoor Work Weather Gate process with field mappings, form bindings, and lifecycle.

---

## 1. Solution architecture

### 1.1 What problem we solve

| Need | How this solution addresses it |
|------|--------------------------------|
| K2 must not store long-lived static API keys for the weather API | K2 obtains a short-lived **access token** from **Keycloak** using **client credentials** |
| The weather API must trust only Keycloak | API validates JWT **issuer**, **signature (JWKS)**, **lifetime**, and **audience / azp** |
| Weather payload is rich (nested objects & lists) | API returns one **WeatherReport** root with nested `location`, `current`, `forecast`, `alerts`, `airQuality` |
| SmartForm must show nested fields | K2 uses **SmartObject associations** + **method chaining** to load children and bind controls |

### 1.2 Architecture diagram

```mermaid
flowchart LR
  subgraph Users
    U[End user browser]
  end

  subgraph K2_Platform["K2 Five / Nintex K2"]
    SF[SmartForm]
    WF[Workflow]
    SO[SmartObjects]
    RS[Rest Service Instance]
    BR[Rest Service Broker / Service Type]
  end

  subgraph Identity["Keycloak Identity Provider"]
    KC[Realm: k2]
    TOK["/protocol/openid-connect/token"]
    CERTS["/protocol/openid-connect/certs JWKS"]
  end

  subgraph API["ASP.NET Core Weather API"]
    AUTH[JWT Bearer middleware]
    WX["GET /api/weather"]
    ST["POST /api/workflow/status"]
  end

  U --> SF
  SF --> SO
  WF --> SO
  SO --> RS
  RS --> BR

  BR -->|"1. client_credentials"| TOK
  KC --> TOK
  TOK -->|"2. access_token JWT"| BR
  BR -->|"3. Authorization: Bearer JWT"| WX
  BR -->|"3. Authorization: Bearer JWT"| ST

  AUTH -->|"4. fetch signing keys"| CERTS
  AUTH --> WX
  AUTH --> ST

  WX -->|"5. nested WeatherReport JSON"| BR
  BR --> SO
  SO -->|"6. method chaining"| SF
```

### 1.3 Sequence — weather load on SmartForm

```mermaid
sequenceDiagram
  autonumber
  actor User
  participant Form as K2 SmartForm
  participant SO as SmartObjects
  participant Rest as K2 Rest Service
  participant KC as Keycloak
  participant API as Weather API

  User->>Form: Open form / click Load Weather
  Form->>SO: Execute GetWeatherReport(city)
  SO->>Rest: Invoke REST method
  Rest->>KC: POST token (client_id + client_secret, grant_type=client_credentials)
  KC-->>Rest: access_token (JWT)
  Rest->>API: GET /api/weather?city=Cape Town<br/>Authorization: Bearer {JWT}
  API->>KC: Validate via JWKS / OpenID metadata (cached)
  API-->>Rest: 200 WeatherReport (nested JSON)
  Rest-->>SO: Map JSON → SmartObject properties / associations
  SO->>SO: Method chain Load Location, Current, ForecastDays, Alerts...
  SO-->>Form: Bind controls (labels, list views)
  Form-->>User: Show nested weather on the form
```

### 1.4 Trust boundaries

1. **Keycloak** is the only token issuer K2 and the API trust for production.
2. **K2 Rest Service** stores the Keycloak **client secret** (not the weather API secret).
3. **Weather API** never mints production tokens; it only **validates** Keycloak JWTs.
4. **SmartForms** never hold client secrets in the browser — server-side brokers call Keycloak and the API.

---

## 2. K2 theory — concepts explained

Read this section before clicking through Management / Designer. Each term maps to a concrete step later.

### 2.1 K2 platform layers

| Layer | Theory | Why it matters here |
|-------|--------|---------------------|
| **K2 Server** | Runtime that executes workflows, SmartObject calls, and brokers | Must reach Keycloak and the Weather API over HTTPS |
| **K2 Management** | Admin UI for service types, instances, SmartObjects, permissions | Where you register Rest + OAuth and generate SmartObjects |
| **K2 Designer** | Authoring tool for workflows and SmartForms | Where you build method chains and bind form controls |
| **K2 Workspace / Runtime forms** | End-user site that hosts SmartForms and worklist | Where users see the weather-filled form |

### 2.2 Service Type (Broker)

A **Service Type** (often called a **broker**) is a pluggable adapter that teaches K2 how to talk to an external technology (SQL, AD, REST, Mail, etc.).

- The **Rest Service** service type knows HTTP verbs, URLs, headers, and JSON/XML serialization.
- You rarely write broker code; you **configure** it.

**Theory takeaway:** Brokers translate “SmartObject method execute” into “HTTP GET with Bearer token.”

### 2.3 Service Instance

A **Service Instance** is a configured copy of a service type pointing at a **specific system**.

Examples:

- Rest instance `K2WeatherApi` → `https://weather-api.contoso.com/`
- Same service type could have another instance for a different API

**Configuration stored on the instance typically includes:**

- Base URL
- Authentication mode (None / Static / OAuth 2.0 / custom headers)
- Timeouts, serialization settings

**Theory takeaway:** Instance = “which system” + “how to authenticate.” Methods = “which operations.”

### 2.4 Service Object vs SmartObject

| Concept | Meaning |
|---------|---------|
| **Service Object** | Native shape exposed by the broker (raw REST methods discovered or defined) |
| **SmartObject** | Business-facing abstraction over one or more service objects / methods |

SmartObjects add:

- Friendly property names
- Method bindings (`Load`, `List`, `Create`, `Execute`, …)
- Associations to other SmartObjects
- Security (who can execute which method)

**Theory takeaway:** Workflows and SmartForms should call **SmartObjects**, not raw service objects, so you can remount brokers without redesigning forms.

### 2.5 SmartObject methods

Methods are operations, not just CRUD:

| Method type | Typical use |
|-------------|-------------|
| **Load** | Read one item by key |
| **List** | Return multiple items |
| **Create / Save / Delete** | Persist |
| **Execute** | Arbitrary operation (common for REST GET/POST) |

For REST:

- `GET /api/weather` → often an **Execute** or **List** method returning a complex type
- `POST /api/workflow/status` → **Create** or **Execute**

### 2.6 Properties, complex types, and associations

Flat properties (`City`, `TemperatureC`) are easy. Nested JSON requires one of:

1. **Flattening** in the broker (not ideal for deep trees)
2. **Complex property types** on a SmartObject
3. **Associations** — parent SmartObject related to child SmartObjects (`WeatherReport` → `Location`, `CurrentConditions`, `ForecastDay` list)

**Associations** are the K2-native way to model nested objects and arrays for forms and method chaining.

### 2.7 Method chaining

**Method chaining** means: the output (or selected properties) of one SmartObject method becomes the input to the next method — automatically — so the form/workflow does not manually copy every field.

Classic pattern on a SmartForm:

1. Execute `WeatherReport.GetByCity(city)`
2. Chain → `Location.Load` (from association)
3. Chain → `CurrentConditions.Load`
4. Chain → `ForecastDays.List`
5. Chain → `Alerts.List`
6. Controls are bound to each SmartObject’s properties

**Theory takeaway:** Method chaining is how K2 hydrates a **graph** of SmartObjects from one user action, which is exactly what nested JSON needs.

### 2.8 SmartForms

A **SmartForm** is a UI definition bound to SmartObjects:

- **Controls** bind to SmartObject properties
- **Rules** (If / then) run on events (Form Initialize, Button Click, …)
- Rules invoke SmartObject methods and can define **method chains**
- **List Views** bind to list methods (forecast days, alerts)
- **Views** are reusable sections; **Forms** compose views

**Theory takeaway:** The form never calls Keycloak or HTTP directly; rules call SmartObjects; brokers do I/O.

### 2.9 Workflows (processes)

A **workflow** is a process definition with activities (steps), outcomes, and data fields.

| Concept | Theory |
|---------|--------|
| **Process** | The definition |
| **Process Instance** | One running case |
| **Folio** | Business reference shown to users |
| **Data Fields** | Process memory (text, number, SmartObject references, …) |
| **Server Event** | Runs on the server (e.g. SmartObject execute) without a user |
| **Client Event** | User task (form / worklist) |
| **Line / Outcome** | Path taken after an activity |

Weather load can be a **Server Event** before a user task, or a **form rule** when the user opens the form.

### 2.10 Data fields vs SmartObject fields

- **Process data fields** store values for the life of an instance.
- **SmartObject fields** are live reads/writes against systems.

Pattern used here:

- Form textbox `City` → input to GetWeatherReport
- Nested results stay on SmartObjects bound to controls (or copy selected values into process data fields if the workflow must decide later, e.g. `TemperatureC > 30`)

### 2.11 Security in K2

| Layer | Control |
|-------|---------|
| SmartObject permissions | Who may execute methods |
| Form / process rights | Who may start or open |
| Broker credentials | Service account / OAuth client secret |

For this solution, the critical secret is the **Keycloak client secret** on the Rest Service Instance (or OAuth configuration), protected by K2 admins — not embedded in SmartForms.

### 2.12 Rest + OAuth 2.0 in K2 (theory)

OAuth 2.0 **Client Credentials** grant:

1. Client authenticates to the authorization server (Keycloak) with `client_id` + `client_secret`
2. Receives `access_token`
3. Calls the resource server (Weather API) with `Authorization: Bearer {access_token}`

K2 Rest brokers that support OAuth can:

- Request tokens
- Cache until expiry
- Attach Bearer headers on each REST call

That is mandatory for this architecture — **do not** paste a static weather API key into K2.

### 2.13 SmartObject references (detailed)

A **SmartObject reference** is a typed pointer to a SmartObject instance (its identity / key properties), not a full copy of every property value. K2 uses references so workflows and forms can **keep pointing at the same business object** across activities, rules, and associations without re-fetching or duplicating large payloads.

Think of it like an object reference in code:

```text
// Conceptual — not C#
WeatherReport report = GetByCity("Cape Town");  // loads data
WeatherReport ref = report;                     // reference to same instance
string city = ref.Location.City;                // read through the reference
```

In K2 you create a process (or form) **data field** whose type is **SmartObject** / **SmartObject Reference**, then assign it after a Load/Execute.

#### Why references exist

| Without references | With references |
|--------------------|-----------------|
| Copy `RequestId`, `City`, `TempC`, … into many Text data fields | Store one `WeatherReportRef` and read nested properties when needed |
| Easy to get out of sync after another Load | One pointer; reload updates the same logical object |
| Hard to pass nested graphs between activities | Pass the parent reference; children stay reachable via associations |

> **Full worked example:** see [SMARTOBJECT-REFERENCE-EXAMPLE.md](SMARTOBJECT-REFERENCE-EXAMPLE.md) for a complete Outdoor Work Weather Gate process (data fields, SE mappings, SmartForm bindings, list views, status POST, checklist).

#### Three places you meet “references”

1. **Process data field (SmartObject Reference)** — workflow memory holds a pointer to `SO Weather Report`.
2. **Form data source / control binding** — controls bind through a SmartObject reference on the form.
3. **Association reference** — parent SmartObject holds references to child SmartObjects (`Location`, `Current`, list of `ForecastDay`).

---

#### Example A — Workflow data field reference

**Setup**

| Data field | Type |
|------------|------|
| `City` | Text |
| `WeatherReportRef` | SmartObject Reference → `SO Weather Report` |
| `DecisionTempC` | Number (optional copy for line rules) |

**Server Event 1 — Load weather**

1. Execute `SO Weather Report.GetByCity`
   - Input: `City` ← `City` data field
2. **Assign to reference:** set `WeatherReportRef` ← returned SmartObject (the reference assignment)

**Server Event 2 — later in the process (no second HTTP call required if data is still in context)**

- Read `WeatherReportRef.Current.Temperature.Celsius`
- Or copy into `DecisionTempC` for a simpler line rule: `DecisionTempC >= 30`

**Client Event — SmartForm**

- Form parameter / data field: `WeatherReportRef`
- Controls bind to:
  - `WeatherReportRef.Location.City`
  - `WeatherReportRef.Current.Condition.Summary`
  - List view: `WeatherReportRef.ForecastDays`

```text
[Start]
   │  City = "Cape Town"
   ▼
[Server Event: GetByCity] ──► WeatherReportRef  (SmartObject Reference)
   │
   ▼
[Server Event: Evaluate heat policy]
   │  use WeatherReportRef.Current.Temperature.Celsius
   ▼
[Client Event: Review Weather Form]
      binds controls to WeatherReportRef.*
```

**Mapping example (conceptual)**

| Target | Source |
|--------|--------|
| `WeatherReportRef` (SO Reference) | Result of `GetByCity` |
| `DecisionTempC` | `WeatherReportRef` → `Current` → `Temperature` → `Celsius` |

---

#### Example B — Form-only reference (no workflow yet)

On the SmartForm:

1. Add data source `SO Weather Report` (this is the form’s SmartObject reference).
2. Button rule:

```text
Execute GetByCity(txtCity, txtDays)
  └─ result populates the form's Weather Report reference
Then chain:
  Load Location      (via association on the same reference)
  Load Current
  List ForecastDays
  List Alerts
  Load AirQuality
```

3. Control bindings use the **same form reference**:

| Control | Binding through reference |
|---------|--------------------------|
| `lblCity` | `SO Weather Report` → `Location` → `City` |
| `lblTempC` | `SO Weather Report` → `Current` → `Temperature` → `Celsius` |
| `lblSummary` | `SO Weather Report` → `Current` → `Condition` → `Summary` |
| Forecast List View | `SO Weather Report` → `ForecastDays` (list association) |

You do **not** create separate unbound SmartObjects for each label; you navigate properties **through the reference**.

---

#### Example C — Parent reference + child association references

After `GetByCity` returns nested JSON, K2 can materialize:

```text
WeatherReportRef                    ← parent SmartObject reference
  ├── .Location        → LocationRef     (1:1 association reference)
  │     └── .Coordinates → GeoRef
  ├── .Current         → CurrentRef
  │     ├── .Temperature → TempRef
  │     ├── .FeelsLike   → FeelsLikeRef
  │     ├── .Condition   → ConditionRef
  │     └── .Wind        → WindRef
  ├── .ForecastDays[]  → collection of ForecastDayRef
  ├── .Alerts[]        → collection of AlertRef
  └── .AirQuality      → AirQualityRef
        └── .Pollutants → PollutantRef
```

**Reading values**

| Business need | Expression through references |
|---------------|-------------------------------|
| Country | `WeatherReportRef.Location.Country` |
| Wind direction | `WeatherReportRef.Current.Wind.Direction` |
| Tomorrow’s max °C | First row of `WeatherReportRef.ForecastDays` → `Temperature.MaxCelsius` |
| AQI category | `WeatherReportRef.AirQuality.Category` |
| PM2.5 | `WeatherReportRef.AirQuality.Pollutants.Pm25` |

**Method chaining with references**

```text
1) Execute GetByCity → assigns WeatherReportRef
2) Load association Location     using WeatherReportRef as parent
3) Load association Current      using WeatherReportRef as parent
4) List association ForecastDays using WeatherReportRef as parent
```

Each step uses the **parent reference** as the join key / context. That is what “parsing” nested JSON looks like in K2: not handwritten JSON parsing, but **reference + association Load/List**.

---

#### Example D — Passing a reference into a subprocess / another form

1. Parent process has `WeatherReportRef`.
2. Start subprocess / open secondary form with input parameter `WeatherReportRef` (SmartObject Reference).
3. Child form binds to the **same** reference — user sees the same weather graph without calling the API again.

```text
Parent process WeatherReportRef ──(pass by reference)──► Child form WeatherReportRef
```

If you only pass `RequestId` (Text), the child must **Load** again (another REST call). Prefer passing the SmartObject reference when the instance is already loaded.

---

#### Example E — Reference vs copying scalar fields

**Anti-pattern (everything as Text/Number):**

```text
df_RequestId, df_City, df_Region, df_TempC, df_TempF, df_Humidity, df_Summary, ...
```

Breaks as soon as nested fields grow (wind, alerts, forecast list).

**Preferred:**

```text
df_City            (Text)                  // user input
WeatherReportRef   (SmartObject Reference) // full nested result
df_TempC           (Number, optional)      // only if a line rule needs a simple scalar
```

Copy scalars **only** when a workflow condition cannot easily navigate the reference.

---

#### Example F — Workflow status POST using references

When posting status back to the API, you often mix **system fields** with values from a weather reference:

| API body field | Source |
|----------------|--------|
| `processInstanceId` | System process instance ID |
| `folio` | Folio |
| `status` | Outcome |
| `dataFields.City` | `WeatherReportRef.Location.City` |
| `dataFields.TempC` | `WeatherReportRef.Current.Temperature.Celsius` |
| `dataFields.Aqi` | `WeatherReportRef.AirQuality.Index` |

Here the SmartObject reference is the **read model** for building the JSON payload.

---

#### Practical rules

1. **Create the reference data field** before the activity that Loads/Executes the SmartObject.
2. **Assign the method result to the reference** (do not only map one property and discard the instance).
3. **Bind forms and later steps to the reference**; use associations for nested objects/lists.
4. **Pass references** between forms/activities when you need the same object; pass keys only when you intentionally want a fresh Load.
5. **Lists** (`ForecastDays`, `Alerts`) are referenced as a collection on the parent — bind List Views to that association, not to a single scalar field.

#### Quick glossary

| Term | Meaning |
|------|---------|
| SmartObject Reference | Typed pointer to one SmartObject instance |
| Association | Declared relationship; yields child references from a parent reference |
| Method chaining | Sequential Load/List/Execute using prior reference outputs as inputs |
| Key property | Identity field(s) the reference uses (e.g. `RequestId`) to Load again if needed |

---

## 3. Complex weather contract

### 3.1 Endpoint

```http
GET /api/weather?city=Cape%20Town&days=3
Authorization: Bearer {keycloak_access_token}
```

Also: `GET /api/weather/{city}?days=3`

### 3.2 Nested JSON shape (abbreviated)

```json
{
  "requestId": "a1b2c3...",
  "retrievedAt": "2026-08-11T17:00:00Z",
  "location": {
    "city": "Cape Town",
    "region": "Western Cape",
    "country": "South Africa",
    "coordinates": { "latitude": -33.9249, "longitude": 18.4241 },
    "timezone": "Africa/Johannesburg"
  },
  "current": {
    "temperature": { "celsius": 22, "fahrenheit": 71.6 },
    "feelsLike": { "celsius": 21, "fahrenheit": 69.8 },
    "humidityPercent": 65,
    "condition": { "code": "partly_cloudy", "summary": "Partly cloudy", "icon": "https://..." },
    "wind": { "speedKph": 18, "speedMph": 11.2, "direction": "SE", "gustKph": 28 },
    "pressure": { "hPa": 1013, "inches": 29.91 },
    "visibilityKm": 10,
    "uvIndex": 6,
    "observedAt": "2026-08-11T16:40:00Z"
  },
  "forecast": {
    "days": [
      {
        "date": "2026-08-12",
        "temperature": { "minCelsius": 14, "maxCelsius": 24, "minFahrenheit": 57.2, "maxFahrenheit": 75.2 },
        "condition": { "code": "cloudy", "summary": "Cloudy", "icon": "https://..." },
        "precipitation": { "probabilityPercent": 20, "amountMm": 0.5 },
        "astronomy": { "sunrise": "06:42", "sunset": "18:15", "moonPhase": "Waxing Crescent" }
      }
    ]
  },
  "alerts": [
    {
      "severity": "Moderate",
      "title": "High Humidity Advisory",
      "description": "Elevated humidity may affect outdoor work comfort.",
      "startsAt": "2026-08-11T17:00:00Z",
      "endsAt": "2026-08-12T05:00:00Z"
    }
  ],
  "airQuality": {
    "index": 42,
    "category": "Good",
    "pollutants": { "pm25": 12.1, "pm10": 20.5, "ozone": 30.0 }
  },
  "source": {
    "provider": "K2WeatherApi",
    "attribution": "Demo nested weather payload for K2 SmartForms"
  }
}
```

### 3.3 How nesting maps to SmartObjects

| JSON path | SmartObject (suggested name) | Cardinality |
|-----------|------------------------------|-------------|
| `$` | `SO Weather Report` | 1 |
| `$.location` | `SO Weather Location` | 1 |
| `$.location.coordinates` | `SO Geo Coordinates` | 1 |
| `$.current` | `SO Current Conditions` | 1 |
| `$.current.temperature` | `SO Temperature Reading` | 1 (also reused for feelsLike) |
| `$.current.condition` | `SO Weather Condition` | 1 |
| `$.current.wind` | `SO Wind Info` | 1 |
| `$.forecast.days[]` | `SO Forecast Day` | many |
| `$.alerts[]` | `SO Weather Alert` | many |
| `$.airQuality` | `SO Air Quality` | 1 |
| `$.airQuality.pollutants` | `SO Pollutant Levels` | 1 |

Root associations:

```
SO Weather Report
  ├── Location        → SO Weather Location
  │     └── Coordinates → SO Geo Coordinates
  ├── Current         → SO Current Conditions
  │     ├── Temperature / FeelsLike → SO Temperature Reading
  │     ├── Condition → SO Weather Condition
  │     ├── Wind → SO Wind Info
  │     └── Pressure → SO Pressure Info
  ├── ForecastDays    → SO Forecast Day (list)
  ├── Alerts          → SO Weather Alert (list)
  ├── AirQuality      → SO Air Quality
  └── Source          → SO Weather Source
```

---

## 4. Keycloak setup (identity server)

K2 **must** obtain Bearer tokens from Keycloak. The Weather API **validates** those tokens.

### 4.1 Components to create in Keycloak

| Artifact | Value (example) | Purpose |
|----------|-----------------|---------|
| Realm | `k2` | Isolation boundary for clients & users |
| Confidential client | `k2-rest-client` | Used by K2 Rest Service (client credentials) |
| Client secret | (generated) | Stored only in K2 service instance / secret store |
| Audience client / mapper | `k2-weather-api` | Appears in JWT `aud` so the API accepts the token |
| Service account | enabled on `k2-rest-client` | Required for client credentials grant |

### 4.2 Step-by-step — Keycloak Admin Console

1. Open Keycloak Admin Console → create realm **`k2`** (or import `keycloak/k2-realm.json`).
2. **Clients → Create client**
   - Client ID: `k2-rest-client`
   - Client authentication: **On** (confidential)
   - Authentication flow: disable Standard Flow; enable **Service accounts roles**
3. **Credentials** tab → copy **Client secret**.
4. **Client scopes / Protocol mappers** → add **Audience** mapper:
   - Included Client Audience: `k2-weather-api`
   - Add to access token: **On**
5. Create client `k2-weather-api` as a resource indicator (public is fine; it mainly exists for audience mapping), or rely on the audience mapper alone.
6. Note the realm issuer URL:

```text
https://keycloak.contoso.com/realms/k2
```

OpenID metadata:

```text
https://keycloak.contoso.com/realms/k2/.well-known/openid-configuration
```

Token endpoint:

```text
https://keycloak.contoso.com/realms/k2/protocol/openid-connect/token
```

### 4.3 Test token issuance (from a jump host)

```bash
curl -s -X POST "https://keycloak.contoso.com/realms/k2/protocol/openid-connect/token" \
  -H "Content-Type: application/x-www-form-urlencoded" \
  -d "grant_type=client_credentials" \
  -d "client_id=k2-rest-client" \
  -d "client_secret=YOUR_SECRET" | jq .
```

Confirm the access token payload (`jq -R 'split(".") | .[1] | @base64d | fromjson'`) contains:

- `iss` = `https://keycloak.contoso.com/realms/k2`
- `aud` includes `k2-weather-api` **or** `azp` = `k2-rest-client`
- `exp` in the future

### 4.4 Local Keycloak (optional)

```bash
docker compose -f docker-compose.keycloak.yml up -d
```

Then point the API `Authentication:Keycloak:Authority` to `http://localhost:8080/realms/k2` and set `RequireHttpsMetadata` to `false` for local HTTP.

---

## 5. Weather API — validate Keycloak JWTs

### 5.1 Configuration

Production `appsettings` (or environment variables):

```json
{
  "Authentication": {
    "Keycloak": {
      "Authority": "https://keycloak.contoso.com/realms/k2",
      "Audience": "k2-weather-api",
      "K2ClientId": "k2-rest-client",
      "RequireHttpsMetadata": true
    }
  }
}
```

Environment variable form:

```bash
Authentication__Keycloak__Authority=https://keycloak.contoso.com/realms/k2
Authentication__Keycloak__Audience=k2-weather-api
Authentication__Keycloak__K2ClientId=k2-rest-client
```

### 5.2 What the API validates

| Check | Source |
|-------|--------|
| Signature | Keycloak JWKS (`/protocol/openid-connect/certs`) via OpenID metadata |
| Issuer (`iss`) | Must equal Authority realm URL |
| Lifetime (`exp` / `nbf`) | Token not expired |
| Audience | `aud` contains `k2-weather-api` **or** `azp`/`client_id` matches K2 client |

On success, controllers run (`[Authorize]`). On failure → **401**.

### 5.3 Development smoke testing without Keycloak

`appsettings.Development.json` enables `AllowDevelopmentSigningKey` and `POST /api/dev/token` issues a **Keycloak-shaped** JWT for local curls only.

**Production K2 must never call `/api/dev/token`.** K2 must call Keycloak.

---

## 6. K2 step-by-step — Rest Service & OAuth

### Step A — Prerequisites

1. Weather API deployed on HTTPS.
2. Keycloak realm/clients ready; client secret available.
3. From the **K2 server**, verify DNS/TLS to Keycloak and the API (`Test-NetConnection` / `curl`).

### Step B — Register / open Rest Service Type

1. Open **K2 Management**.
2. Go to **Integration → Service Types** (wording varies by version).
3. Ensure **Rest Service** is registered. If missing, install/register the Rest broker per your K2 version docs.

### Step C — Create Service Instance

1. **Integration → Service Instances → New**.
2. Service Type: **Rest Service**.
3. Display Name: `Weather API (Keycloak)`.
4. System Name: `WeatherApiKeycloak`.
5. Base URL: `https://weather-api.contoso.com/` (no method path).

### Step D — Force OAuth 2.0 Client Credentials against Keycloak

Exact UI labels vary by K2 Five version. Goal: **every** call to the Weather API must first obtain a Keycloak token.

Configure authentication on the instance:

| Setting | Value |
|---------|-------|
| Auth type | OAuth 2.0 / OAuth Client Credentials |
| Token URL | `https://keycloak.contoso.com/realms/k2/protocol/openid-connect/token` |
| Client ID | `k2-rest-client` |
| Client Secret | *(from Keycloak)* |
| Scope | (optional) leave empty or as required by your realm |
| Token placement | Authorization header, Bearer |

If your Rest broker version only supports **static headers**, you **cannot** meet the “force Keycloak” requirement with a pasted JWT (it expires). Prefer:

- Built-in OAuth on the Rest instance, or
- A small **token broker / gateway** in front of the API, or
- K2 **OAuth resource** / authentication broker features available in your build

**Do not** configure a static long-lived weather API key for this solution.

### Step E — Define REST methods

#### Method: GetWeatherReport

| Field | Value |
|-------|-------|
| HTTP verb | GET |
| Relative URL | `/api/weather` |
| Query | `city` (string), `days` (int) |
| Response | JSON object (complex) |

#### Method: GetWeatherReportByCity

| Field | Value |
|-------|-------|
| HTTP verb | GET |
| Relative URL | `/api/weather/{city}` |
| Path | `city` |
| Query | `days` |

#### Method: PostWorkflowStatus

| Field | Value |
|-------|-------|
| HTTP verb | POST |
| Relative URL | `/api/workflow/status` |
| Body | JSON from SmartObject properties |

### Step F — Import OpenAPI (optional)

If your broker supports Swagger import:

```text
https://weather-api.contoso.com/swagger/v1/swagger.json
```

Then still attach **Keycloak OAuth** at the instance level.

### Step G — Test from Management

Use the instance test tool to call `GetWeatherReport` with `city=Cape Town`.

- **401** → token URL/secret/audience mismatch
- **200** + nested JSON → proceed to SmartObjects

---

## 7. K2 step-by-step — SmartObjects for nested JSON

### Step H — Generate or design SmartObjects

1. From the service instance, **Generate SmartObjects** (or create manually).
2. Create the parent: **`SO Weather Report`**.
3. Create children listed in [§3.3](#33-how-nesting-maps-to-smartobjects).
4. On the parent, add **associations**:
   - One-to-one: Location, Current, AirQuality, Source
   - One-to-many: ForecastDays, Alerts

### Step I — Map JSON paths to properties

Example mappings for `SO Current Conditions`:

| SmartObject property | JSON path |
|----------------------|-----------|
| HumidityPercent | `current.humidityPercent` |
| UvIndex | `current.uvIndex` |
| VisibilityKm | `current.visibilityKm` |
| ObservedAt | `current.observedAt` |

Example for `SO Temperature Reading` (bound twice — temperature & feelsLike):

| Property | JSON path (temperature) |
|----------|-------------------------|
| Celsius | `current.temperature.celsius` |
| Fahrenheit | `current.temperature.fahrenheit` |

For list types (`SO Forecast Day`):

| Property | JSON path |
|----------|-----------|
| Date | `forecast.days[].date` |
| MinCelsius | `forecast.days[].temperature.minCelsius` |
| MaxCelsius | `forecast.days[].temperature.maxCelsius` |
| Summary | `forecast.days[].condition.summary` |
| PrecipProbability | `forecast.days[].precipitation.probabilityPercent` |
| Sunrise | `forecast.days[].astronomy.sunrise` |

Broker JSONPath / property mapping UIs differ; the principle is: **each nested object becomes a SmartObject; arrays become list methods.**

### Step J — Parent Execute method

On `SO Weather Report`:

- Method **GetByCity** (Execute)
- Inputs: `City`, `Days`
- On success, K2 should populate the parent and make associated children loadable

Some Rest brokers auto-build a single “complex” SmartObject. If nested children are not auto-associated, create **Load** methods on children that accept `RequestId` (or another correlation key) — or use **method chaining** with property mapping from the parent execute result into child Load inputs.

Practical pattern when the broker returns one big JSON object into one SmartObject with **complex properties**:

- Prefer exposing nested sections as **associated SmartObjects** for clean form binding
- If stuck with one SmartObject, use **dot notation / complex property paths** in control bindings where supported

---

## 8. Method chaining to fill a SmartForm

This is the core UX pattern.

### 8.1 Form layout (suggested)

| Area | Controls | Bound SmartObject |
|------|----------|-------------------|
| Header | City textbox, Days textbox, **Load Weather** button | Inputs only |
| Location | City, Region, Country, Lat, Lon, Timezone labels | `SO Weather Location` / coordinates |
| Current | Temp C/F, Feels like, Humidity, Summary, Wind, UV | `SO Current Conditions` (+ children) |
| Forecast | List View | `SO Forecast Day` |
| Alerts | List View | `SO Weather Alert` |
| Air quality | Index, Category, PM2.5, PM10, Ozone | `SO Air Quality` |

### 8.2 Step-by-step — create the SmartForm

1. Open **K2 Designer** → **New SmartForm** (or View + Form).
2. Add controls as in the table above.
3. Add SmartObject data sources:
   - `SO Weather Report`
   - `SO Weather Location`
   - `SO Current Conditions`
   - `SO Forecast Day`
   - `SO Weather Alert`
   - `SO Air Quality`
4. Bind labels/list views to the corresponding properties.

### 8.3 Step-by-step — rule with method chaining

Create a rule on **Load Weather** (Button Click) **or** **Form Initialize**:

**Rule name:** `Load Nested Weather`

**Actions (order matters):**

1. **Execute** `SO Weather Report` → method `GetByCity`
   - Map input `City` ← Form control `txtCity`
   - Map input `Days` ← Form control `txtDays`
2. **Configure method chaining / subsequent methods** (wording: “Add method”, “Chain”, “Then execute”):

| # | SmartObject | Method | Input mapping from previous result |
|---|-------------|--------|------------------------------------|
| 2 | `SO Weather Location` | Load | `RequestId` ← Report.RequestId **or** map complex `Location` object if broker pushes association automatically |
| 3 | `SO Current Conditions` | Load | Same correlation / association |
| 4 | `SO Forecast Day` | List | Filter by `RequestId` / association |
| 5 | `SO Weather Alert` | List | Filter by `RequestId` / association |
| 6 | `SO Air Quality` | Load | Association from report |

3. **Then** (optional) show a success message.

**Theory:** One user click → one chained rule → parent REST call (Keycloak token acquired by broker) → child SmartObjects hydrated → bound controls refresh.

### 8.4 Visual chain

```text
[Button: Load Weather]
        │
        ▼
GetByCity(city, days)     ── REST + Keycloak Bearer ──►  Weather API
        │
        ├──► Load Location ──────────► lblCity, lblCountry, lblLat, lblLon
        ├──► Load Current ───────────► lblTempC, lblHumidity, lblSummary, lblWind
        ├──► List ForecastDays ──────► ListView Forecast
        ├──► List Alerts ────────────► ListView Alerts
        └──► Load AirQuality ────────► lblAqi, lblAqiCategory, lblPm25
```

### 8.5 If your K2 build auto-populates associations

Some Rest + SmartObject generators populate child associations when the parent Execute returns nested JSON. In that case:

1. Still execute **only** `GetByCity` on the parent.
2. Method chain **Load** on each association (no extra HTTP calls if data is already in the SmartObject graph).
3. Bind controls to associated property paths.

If each Load triggers another HTTP call, redesign so **one** REST method returns the full tree and children are **in-memory associations** — preferred for performance.

### 8.6 Binding examples

| Control | Binding |
|---------|---------|
| `lblTempC` | `SO Current Conditions.Temperature.Celsius` (or flattened `TemperatureCelsius`) |
| `lblSummary` | `SO Current Conditions.Condition.Summary` |
| Forecast List View | Data source `SO Forecast Day`; columns Date, MinCelsius, MaxCelsius, Summary |
| Alerts List View | Data source `SO Weather Alert`; columns Severity, Title, EndsAt |

### 8.7 Workflow alternative (Server Event chain)

Instead of a form button:

1. Process data field `City`
2. Server Event activity: execute `SO Weather Report.GetByCity`
3. Following Server Events or a single multi-method Server Event: chain Loads/Lists
4. Copy `Current.Temperature.Celsius` into process data field `TempC` for line rules
5. Client Event shows the SmartForm already populated from SmartObject / data fields

---

## 9. Workflow status callback

### 9.1 Purpose

After approval (or on complete), K2 posts status to the API using the **same Keycloak Bearer** mechanism.

```http
POST /api/workflow/status
Authorization: Bearer {keycloak_access_token}
Content-Type: application/json
```

### 9.2 Step-by-step

1. SmartObject `SO Workflow Status` → method `PostStatus` (Create/Execute).
2. In the workflow, after the approval activity, add a **Server Event**.
3. Execute `PostStatus` with mappings:

| API field | K2 source |
|-----------|-----------|
| processInstanceId | System: Process Instance ID |
| processName | Process name / constant |
| status | Outcome or literal `Completed` |
| folio | Folio |
| activityName | Activity name |
| comment | Approver comment data field |

4. On HTTP failure, route to an error activity / retry.

---

## 10. End-to-end acceptance test

| # | Action | Expected |
|---|--------|----------|
| 1 | Client credentials against Keycloak | `access_token` returned |
| 2 | `GET /api/weather` with that token | `200` + nested JSON |
| 3 | Same GET without token | `401` |
| 4 | K2 Rest test method GetWeatherReport | `200` (broker fetches Keycloak token) |
| 5 | SmartForm Load Weather for Cape Town | Location, current, forecast list, AQI populated |
| 6 | Complete test workflow | `POST /api/workflow/status` stored; visible via `GET /api/workflow/status` |

---

## 11. Troubleshooting

| Symptom | Likely cause | Fix |
|---------|--------------|-----|
| K2 401 from API | Token missing/invalid | Verify OAuth token URL, client secret, audience mapper |
| API 401 while curl with Keycloak token works | Audience mismatch | Ensure `aud`=`k2-weather-api` or `azp`=`k2-rest-client`; align API settings |
| Token request fails from K2 | Network/TLS to Keycloak | Fix DNS, proxy, certificate trust on K2 server |
| Nested fields empty on form | No association / chain | Add associations; chain Load/List after parent Execute; fix JSON path maps |
| Forecast List View empty | Array not mapped to list method | Map `forecast.days[]` to `SO Forecast Day` List |
| Works in Swagger with `/api/dev/token` but not from K2 | K2 still using static header or wrong token URL | Force Keycloak client credentials on Rest instance |
| Clock skew 401 | Server time drift | Sync NTP on K2, Keycloak, API hosts |

---

## Quick reference

| Item | Value |
|------|-------|
| Keycloak token URL | `{Authority}/protocol/openid-connect/token` |
| Grant | `client_credentials` |
| K2 client | `k2-rest-client` |
| API audience | `k2-weather-api` |
| Weather GET | `/api/weather?city={city}&days={days}` |
| Status POST | `/api/workflow/status` |
| Form pattern | Parent Execute → chained Load/List → bind controls |

For local API-only smoke tests without Keycloak, see README (`POST /api/dev/token` in Development). **Production K2 always uses Keycloak.**
