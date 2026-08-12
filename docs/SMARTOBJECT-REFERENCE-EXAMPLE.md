# SmartObject Reference — Detailed Worked Example

This document is a **complete, click-by-click style example** of using a **SmartObject Reference** with the K2 Weather API nested payload.

**Scenario:** An outdoor-work approval process loads weather for a city, stores one SmartObject Reference, decides if work is safe, shows a SmartForm bound through that reference, then posts workflow status back to the API.

Related reading: [K2-INTEGRATION.md §2.13](K2-INTEGRATION.md#213-smartobject-references-detailed)

---

## 1. Business scenario

**Process name:** `Outdoor Work Weather Gate`

**Folio pattern:** `OW-{ProcessInstanceID}`

**Flow:**

1. Originator enters a **City** and optional **Work Date**.
2. K2 calls `GET /api/weather?city={City}&days=3` (Keycloak Bearer via Rest Service).
3. Result is stored in process data field **`WeatherReportRef`** (SmartObject Reference).
4. Server logic reads temperature / alerts **through the reference**.
5. If temperature ≥ 35°C **or** a Severe alert exists → route to **Safety Review** form.
6. Otherwise → **Auto-Approve Outdoor Work**.
7. On complete → `POST /api/workflow/status` using values read from the same reference.

---

## 2. SmartObjects involved (reminder)

| SmartObject | Role | Key property |
|-------------|------|--------------|
| `SO Weather Report` | Parent / root | `RequestId` |
| `SO Weather Location` | 1:1 child | (via parent `RequestId`) |
| `SO Current Conditions` | 1:1 child | (via parent) |
| `SO Forecast Day` | 1:N child list | Date + parent |
| `SO Weather Alert` | 1:N child list | Title + parent |
| `SO Air Quality` | 1:1 child | (via parent) |
| `SO Workflow Status` | Write-back | (create method) |

**Parent association graph held by the reference:**

```text
WeatherReportRef  (SmartObject Reference → SO Weather Report)
│
├── Location ──────────── SO Weather Location
│     └── Coordinates ─── SO Geo Coordinates
├── Current ───────────── SO Current Conditions
│     ├── Temperature ─── SO Temperature Reading
│     ├── FeelsLike ───── SO Temperature Reading
│     ├── Condition ───── SO Weather Condition
│     ├── Wind ────────── SO Wind Info
│     └── Pressure ────── SO Pressure Info
├── ForecastDays[] ────── SO Forecast Day (list)
├── Alerts[] ──────────── SO Weather Alert (list)
├── AirQuality ────────── SO Air Quality
│     └── Pollutants ──── SO Pollutant Levels
└── Source ────────────── SO Weather Source
```

---

## 3. Process data fields

Create these on the process **before** designing activities.

| Data field name | Data type | SmartObject (if reference) | Purpose |
|-----------------|-----------|----------------------------|---------|
| `City` | Text | — | User input / Start form |
| `ForecastDaysRequested` | Number | — | Default `3` |
| **`WeatherReportRef`** | **SmartObject Reference** | **`SO Weather Report`** | **The main example — holds the loaded report** |
| `DecisionTempC` | Number | — | Scalar copy for simple line rules |
| `HasSevereAlert` | Yes/No | — | Scalar copy for line rules |
| `SafetyDecision` | Text | — | `AutoApproved` / `NeedsReview` / `Rejected` |
| `ReviewerComment` | Text | — | From Safety Review form |

### How to create the SmartObject Reference field (K2 Designer)

1. Open process → **Data Fields**.
2. **Add** → Name: `WeatherReportRef`.
3. Type: **SmartObject** (sometimes labeled **SmartObject Reference**).
4. Browse / select SmartObject: **`SO Weather Report`**.
5. Save.

You now have a typed pointer slot. It is empty until a method result is assigned.

---

## 4. Sample API JSON the reference will represent

After Keycloak-authenticated `GET /api/weather?city=Cape%20Town&days=3`, the API returns something like:

```json
{
  "requestId": "3472e3e8113a499e91e1319225e15cc3",
  "retrievedAt": "2026-08-12T12:00:00Z",
  "location": {
    "city": "Cape Town",
    "region": "Western Cape",
    "country": "South Africa",
    "coordinates": { "latitude": -33.9249, "longitude": 18.4241 },
    "timezone": "Africa/Johannesburg"
  },
  "current": {
    "temperature": { "celsius": 36, "fahrenheit": 96.8 },
    "feelsLike": { "celsius": 38, "fahrenheit": 100.4 },
    "humidityPercent": 42,
    "condition": {
      "code": "hot",
      "summary": "Hot",
      "icon": "https://cdn.example.com/icons/hot.png"
    },
    "wind": {
      "speedKph": 22,
      "speedMph": 13.7,
      "direction": "NW",
      "gustKph": 35
    },
    "pressure": { "hPa": 1010, "inches": 29.83 },
    "visibilityKm": 9.5,
    "uvIndex": 9,
    "observedAt": "2026-08-12T11:40:00Z"
  },
  "forecast": {
    "days": [
      {
        "date": "2026-08-12",
        "temperature": {
          "minCelsius": 22,
          "maxCelsius": 37,
          "minFahrenheit": 71.6,
          "maxFahrenheit": 98.6
        },
        "condition": { "code": "hot", "summary": "Hot", "icon": "..." },
        "precipitation": { "probabilityPercent": 5, "amountMm": 0 },
        "astronomy": { "sunrise": "06:42", "sunset": "18:15", "moonPhase": "Waxing Crescent" }
      },
      {
        "date": "2026-08-13",
        "temperature": {
          "minCelsius": 20,
          "maxCelsius": 33,
          "minFahrenheit": 68.0,
          "maxFahrenheit": 91.4
        },
        "condition": { "code": "clear", "summary": "Clear", "icon": "..." },
        "precipitation": { "probabilityPercent": 10, "amountMm": 0 },
        "astronomy": { "sunrise": "06:41", "sunset": "18:16", "moonPhase": "Waxing Crescent" }
      }
    ]
  },
  "alerts": [
    {
      "severity": "Severe",
      "title": "Extreme Heat Warning",
      "description": "Avoid prolonged outdoor work between 11:00 and 16:00.",
      "startsAt": "2026-08-12T09:00:00Z",
      "endsAt": "2026-08-12T18:00:00Z"
    }
  ],
  "airQuality": {
    "index": 68,
    "category": "Moderate",
    "pollutants": { "pm25": 18.2, "pm10": 31.0, "ozone": 44.5 }
  },
  "source": {
    "provider": "K2WeatherApi",
    "attribution": "Demo nested weather payload for K2 SmartForms"
  }
}
```

After assignment, **`WeatherReportRef` points at this whole graph**. You do not store each JSON field as its own process data field.

---

## 5. Workflow activities (step by step)

```text
[Start Form]
   City, ForecastDaysRequested
        │
        ▼
[SE1: Load Weather Report] ──── assign ──► WeatherReportRef
        │
        ▼
[SE2: Extract Decision Scalars] ──► DecisionTempC, HasSevereAlert
        │
        ▼
   { DecisionTempC >= 35 OR HasSevereAlert = Yes } ?
        │                         │
       Yes                       No
        │                         │
        ▼                         ▼
[CE: Safety Review Form]   [SE3: Auto-Approve]
  (binds WeatherReportRef)        │
        │                         │
        ▼                         │
[SE4: Apply Reviewer Decision]    │
        │                         │
        └──────────┬──────────────┘
                   ▼
        [SE5: Post Workflow Status]
                   ▼
                 [End]
```

`SE` = Server Event · `CE` = Client Event

---

### Step 5.1 — Start Form

| Control | Type | Maps to data field |
|---------|------|--------------------|
| `txtCity` | Text box | `City` |
| `txtDays` | Number | `ForecastDaysRequested` |

On submit → start process instance with those values.

---

### Step 5.2 — SE1: Load Weather Report (assign the reference)

**Activity type:** Server Event → SmartObject method

| Setting | Value |
|---------|-------|
| SmartObject | `SO Weather Report` |
| Method | `GetByCity` (Execute) |
| Input `City` | Process data field `City` |
| Input `Days` | Process data field `ForecastDaysRequested` |

**Critical mapping — assign the SmartObject Reference:**

| Destination | Source |
|-------------|--------|
| **Process data field `WeatherReportRef`** | **Entire method result / returned SmartObject** |

In Designer this often looks like:

- “Return property” / “SmartObject” mapped to `WeatherReportRef`
- Or “Set data field” → `WeatherReportRef` ← `[SO Weather Report]`

**Do not** only map `RequestId` into a Text field and discard the SmartObject — that loses the reference.

**What happens at runtime**

1. Rest Service obtains Keycloak token.
2. Calls Weather API.
3. Broker maps nested JSON into `SO Weather Report` (+ associations).
4. Process now holds `WeatherReportRef` pointing at that instance (`RequestId = 3472e3e8...`).

---

### Step 5.3 — SE2: Extract scalars for line rules (optional but practical)

Some line rules are easier with Number/Yes-No than deep reference paths.

| Destination data field | Source path through the reference |
|------------------------|-----------------------------------|
| `DecisionTempC` | `WeatherReportRef` → `Current` → `Temperature` → `Celsius` |
| `HasSevereAlert` | Expression: any `WeatherReportRef` → `Alerts` where `Severity = "Severe"` → Yes/No |

If your build cannot query the list in an expression, use a small Server Event that lists alerts into a temporary list or sets `HasSevereAlert` in code/rule logic.

**Example values from the sample JSON**

| Field | Value |
|-------|-------|
| `DecisionTempC` | `36` |
| `HasSevereAlert` | `Yes` |

---

### Step 5.4 — Line rule (decision)

```text
IF DecisionTempC >= 35 OR HasSevereAlert = Yes
  THEN go to Safety Review (Client Event)
ELSE
  THEN go to Auto-Approve (Server Event)
```

Equivalent using **only** the reference (if your designer supports it):

```text
IF WeatherReportRef.Current.Temperature.Celsius >= 35
   OR WeatherReportRef.Alerts contains Severity "Severe"
```

---

### Step 5.5 — CE: Safety Review SmartForm (bind through the reference)

#### Form data

| Form field / parameter | Type | Source when opening the task |
|------------------------|------|------------------------------|
| `WeatherReportRef` | SmartObject Reference (`SO Weather Report`) | Process data field `WeatherReportRef` |
| `ReviewerComment` | Text | Process data field `ReviewerComment` (two-way) |
| `SafetyDecision` | Text / Drop-down | Process data field `SafetyDecision` |

Pass **`WeatherReportRef` into the form** (form parameter or shared process data). Do **not** re-call `GetByCity` unless you want a fresh API hit.

#### Control layout and bindings

| UI area | Control name | Control type | Binding (through reference) |
|---------|--------------|--------------|-----------------------------|
| Header | `lblRequestId` | Label | `WeatherReportRef.RequestId` |
| Header | `lblRetrievedAt` | Label | `WeatherReportRef.RetrievedAt` |
| Location | `lblCity` | Label | `WeatherReportRef.Location.City` |
| Location | `lblRegion` | Label | `WeatherReportRef.Location.Region` |
| Location | `lblCountry` | Label | `WeatherReportRef.Location.Country` |
| Location | `lblLat` | Label | `WeatherReportRef.Location.Coordinates.Latitude` |
| Location | `lblLon` | Label | `WeatherReportRef.Location.Coordinates.Longitude` |
| Current | `lblTempC` | Label | `WeatherReportRef.Current.Temperature.Celsius` |
| Current | `lblFeelsC` | Label | `WeatherReportRef.Current.FeelsLike.Celsius` |
| Current | `lblSummary` | Label | `WeatherReportRef.Current.Condition.Summary` |
| Current | `lblHumidity` | Label | `WeatherReportRef.Current.HumidityPercent` |
| Current | `lblWind` | Label | `WeatherReportRef.Current.Wind.SpeedKph` + direction |
| Current | `lblUv` | Label | `WeatherReportRef.Current.UvIndex` |
| Air quality | `lblAqi` | Label | `WeatherReportRef.AirQuality.Index` |
| Air quality | `lblAqiCat` | Label | `WeatherReportRef.AirQuality.Category` |
| Air quality | `lblPm25` | Label | `WeatherReportRef.AirQuality.Pollutants.Pm25` |
| Forecast | `lvForecast` | List View | Data source: `WeatherReportRef.ForecastDays` |
| Alerts | `lvAlerts` | List View | Data source: `WeatherReportRef.Alerts` |
| Decision | `ddDecision` | Drop-down | `SafetyDecision` (`Approve` / `Reject` / `Delay`) |
| Decision | `txtComment` | Text area | `ReviewerComment` |

#### List View columns

**`lvForecast`** (association list on the reference)

| Column | Path on each `SO Forecast Day` |
|--------|--------------------------------|
| Date | `Date` |
| Min °C | `Temperature.MinCelsius` |
| Max °C | `Temperature.MaxCelsius` |
| Summary | `Condition.Summary` |
| Rain % | `Precipitation.ProbabilityPercent` |
| Sunrise | `Astronomy.Sunrise` |

**`lvAlerts`**

| Column | Path on each `SO Weather Alert` |
|--------|--------------------------------|
| Severity | `Severity` |
| Title | `Title` |
| Description | `Description` |
| Ends | `EndsAt` |

#### Form Initialize rule (method chaining on the passed reference)

If associations are not auto-hydrated when the form opens:

```text
On Form Initialize
  If WeatherReportRef is not empty
    Then
      Load association Location     (parent = WeatherReportRef)
      Load association Current      (parent = WeatherReportRef)
      List association ForecastDays (parent = WeatherReportRef)
      List association Alerts       (parent = WeatherReportRef)
      Load association AirQuality   (parent = WeatherReportRef)
```

This is **method chaining from an existing SmartObject Reference** — no new `GetByCity` unless associations require another REST round-trip (prefer in-memory associations from the original response).

#### What the reviewer sees (from sample JSON)

- City: Cape Town  
- Temp: **36°C** (feels like 38°C)  
- Alert list: **Extreme Heat Warning (Severe)**  
- Forecast list: two days  
- AQI: 68 Moderate  

They choose `Delay`, enter a comment, submit.

---

### Step 5.6 — SE5: Post workflow status (read through the reference)

SmartObject: `SO Workflow Status` → method `PostStatus`

| API / SmartObject input | Source |
|-------------------------|--------|
| `ProcessInstanceId` | System → Process Instance ID |
| `ProcessName` | Constant `Outdoor Work Weather Gate` |
| `Status` | `SafetyDecision` (or `Completed` / `Rejected`) |
| `Folio` | System → Folio |
| `ActivityName` | Constant `Post Weather Decision` |
| `Comment` | `ReviewerComment` |
| `DataFields.City` | `WeatherReportRef.Location.City` |
| `DataFields.TempC` | `WeatherReportRef.Current.Temperature.Celsius` |
| `DataFields.Aqi` | `WeatherReportRef.AirQuality.Index` |
| `DataFields.RequestId` | `WeatherReportRef.RequestId` |
| `DataFields.AlertTitle` | First alert title from `WeatherReportRef.Alerts` (if available) |

**Resulting POST body (conceptual):**

```json
{
  "processInstanceId": "10442",
  "processName": "Outdoor Work Weather Gate",
  "status": "Delay",
  "folio": "OW-10442",
  "activityName": "Post Weather Decision",
  "comment": "Postpone rooftop work until after heat warning ends.",
  "dataFields": {
    "City": "Cape Town",
    "TempC": "36",
    "Aqi": "68",
    "RequestId": "3472e3e8113a499e91e1319225e15cc3"
  }
}
```

Same Keycloak Bearer mechanism as the GET.

---

## 6. End-to-end reference lifecycle

```text
Time  Event                         WeatherReportRef state
----  ----------------------------  ------------------------------------------
T0    Process starts                null / empty
T1    SE1 GetByCity completes       points to RequestId 3472e3e8...
                                    associations available for Location/Current/...
T2    SE2 copies scalars            reference unchanged; DecisionTempC=36
T3    Line rule routes to form      reference passed into Client Event
T4    Form Initialize chains Loads  child association refs hydrated for UI
T5    Reviewer submits              reference still same instance
T6    SE5 posts status              reads City/Temp/Aqi via reference
T7    Process ends                  reference discarded with instance
```

---

## 7. Passing the reference to a second form / subprocess

### Same process, second Client Event

Map process data field `WeatherReportRef` → form parameter `WeatherReportRef` again. Both forms see the **same** weather graph.

### Subprocess

| Parent | Child subprocess input |
|--------|------------------------|
| `WeatherReportRef` | Input SmartObject Reference `WeatherReportRef` |

Child can bind `WeatherReportRef.Current.Temperature.Celsius` without calling the API.

### Anti-pattern

Passing only `RequestId` as Text forces the child to:

```text
Load SO Weather Report by RequestId  →  new REST call
```

Use that only when you **want** a refresh.

---

## 8. Side-by-side: scalars vs SmartObject Reference

### Fragile design (no reference)

```text
df_RequestId, df_City, df_Region, df_Country, df_Lat, df_Lon,
df_TempC, df_TempF, df_FeelsC, df_Humidity, df_Summary, df_WindKph,
df_Uv, df_Aqi, df_AqiCategory, df_Pm25, ...
(+ no clean place for forecast rows / alerts)
```

Every new nested field requires a new data field + remapping.

### Reference design (this example)

```text
City                     Text
ForecastDaysRequested    Number
WeatherReportRef         SmartObject Reference → SO Weather Report
DecisionTempC            Number   (optional helper)
HasSevereAlert           Yes/No   (optional helper)
SafetyDecision           Text
ReviewerComment          Text
```

Nested growth (new wind gust, new pollutant) is absorbed by the SmartObject definition, not by exploding process data fields.

---

## 9. Designer checklist (copy/paste)

- [ ] SmartObjects generated for Weather Report + associations
- [ ] Process data field `WeatherReportRef` type = SmartObject → `SO Weather Report`
- [ ] SE1 maps **entire** `GetByCity` result → `WeatherReportRef`
- [ ] SE2 (optional) maps `WeatherReportRef.Current.Temperature.Celsius` → `DecisionTempC`
- [ ] Line rule uses scalars and/or reference paths
- [ ] Client Event form parameter receives `WeatherReportRef`
- [ ] Labels bound with dotted paths through the reference
- [ ] List Views bound to `ForecastDays` and `Alerts` associations
- [ ] Form Initialize chains Load/List on associations if needed
- [ ] SE5 PostStatus reads City/Temp/Aqi from `WeatherReportRef`
- [ ] Rest Service uses Keycloak client credentials (no static API key)

---

## 10. Troubleshooting this example

| Symptom | Cause | Fix |
|---------|-------|-----|
| Form labels empty | Reference not passed into form | Map process `WeatherReportRef` → form parameter |
| Form labels empty but RequestId shows | Associations not loaded | Add Initialize method chain Load/List |
| `WeatherReportRef` always empty after SE1 | Only mapped a single property | Map whole SmartObject result to the reference field |
| Decision always Auto-Approve | `DecisionTempC` never set | Fix SE2 mapping from reference path |
| List View empty | Array not associated | Ensure `forecast.days[]` → `SO Forecast Day` list association |
| Second form shows stale/empty weather | Passed `RequestId` only and Load failed | Pass the SmartObject Reference instead |
| 401 on GetByCity | Keycloak token issue | Fix Rest instance OAuth client credentials |

---

## 11. Quick reference card

| Concept | In this example |
|---------|-----------------|
| SmartObject Reference field | `WeatherReportRef` |
| Assigned when | SE1 `GetByCity` returns |
| Identity key | `RequestId` |
| Nested reads | `WeatherReportRef.Location.City`, `.Current.Temperature.Celsius`, … |
| Lists | `WeatherReportRef.ForecastDays`, `.Alerts` |
| Form binding | Controls → paths on `WeatherReportRef` |
| Method chaining | Initialize Loads using parent = `WeatherReportRef` |
| Write-back | PostStatus dataFields from reference paths |

This is the full pattern: **one reference, navigate the graph, bind the form, decide, post status.**
