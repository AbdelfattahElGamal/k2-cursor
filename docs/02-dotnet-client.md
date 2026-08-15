# 2. StackExchange.Redis in ASP.NET Core

This chapter maps Redis concepts onto the .NET client you will actually ship.

## 2.1 ConnectionMultiplexer is the connection pool

`ConnectionMultiplexer` is not "a connection". It is a **process-wide multiplexer**:

- It maintains a small number of TCP sockets to each Redis endpoint.
- It pipelines many outstanding commands over those sockets.
- It reconnects, retries handshake, and discovers replicas/sentinels.
- It is thread-safe.

**Create one per process (or per distinct Redis cluster).** Register it as a singleton. Never do this:

```csharp
// Wrong — a new connection pool on every HTTP request
await using var mux = await ConnectionMultiplexer.ConnectAsync("localhost");
var db = mux.GetDatabase();
```

That pattern exhausts ephemeral ports, blows Redis `connected_clients`, and adds tens of milliseconds of handshake to every call.

This tutorial owns the multiplexer in `RedisConnection`, registered as a singleton in `Program.cs`.

```csharp
builder.Services.AddSingleton<RedisConnection>();
```

Configuration that matters in production:

| Option | Why |
| --- | --- |
| `abortConnect=false` | App starts even if Redis is briefly down; commands fail later, not at boot |
| `connectRetry` / `connectTimeout` | Bounded startup |
| `asyncTimeout` | Prevents a hung request from waiting forever |
| `keepAlive` | Detects idle NAT/load-balancer drops |
| `ReconnectRetryPolicy` | Backs off instead of reconnect storms |

Subscribe to `ConnectionFailed` and `ConnectionRestored` and log them. That is how you notice a failover before users do.

## 2.2 IDatabase is a cheap handle

```csharp
IDatabase db = multiplexer.GetDatabase(db: 0);
```

`IDatabase` does **not** represent a leased connection. It is a lightweight object that remembers:

- which multiplexer to use
- which logical database index (`SELECT` 0–15 on standalone Redis)
- optional key prefix behavior

Calling `GetDatabase()` per operation is cheap. Caching the handle on a singleton service is also fine. This tutorial caches it inside `RedisStringCommands`.

Do not wrap `IDatabase` in a `using` block. You do not dispose it; you dispose the multiplexer at process shutdown.

## 2.3 RedisKey

`RedisKey` is the typed key. It converts implicitly from `string` and `byte[]`.

```csharp
RedisKey key = "tutorial:user:1001:name";
```

Use a dedicated `RedisKeys` class (as this repo does) instead of concatenating strings in controllers. Benefits:

- one place to change the prefix
- compile-time discovery of every key shape
- no `userId.ToString()` typos scattered across the app

On Cluster, two keys used together in `MGET` / `MSET` / `BITOP` must hash to the same slot. Putting the shared part in `{braces}` is the Redis hash-tag convention:

```text
tutorial:{user:1001}:name
tutorial:{user:1001}:email
```

## 2.4 RedisValue

`RedisValue` is the typed STRING payload. It is a discriminated union-like struct:

| Source | Conversion |
| --- | --- |
| `string` | UTF-8 bytes |
| `int` / `long` | Decimal integer, INCR-compatible |
| `double` | Decimal float, INCRBYFLOAT-compatible |
| `byte[]` | Raw binary |
| `bool` | `"1"` / `"0"` in some conversions — prefer explicit bits via `StringSetBit` |

Reading:

```csharp
RedisValue value = await db.StringGetAsync(key);

if (value.IsNull) { /* miss or expired */ }

string? text = value;          // null if IsNull
long stock = (long)value;      // throws if not integer-like
byte[]? raw = value;           // binary
```

**Null vs empty:** `IsNull` means the key does not exist. `IsNullOrEmpty` also treats `""` as empty. A missing cache entry and an explicitly stored empty string are different; choose the check that matches the domain.

`RedisValue` can box numbers efficiently. Prefer `StringIncrementAsync` over `Get` + parse + `Set` even when the client API makes both look easy.

## 2.5 RedisResult

`RedisResult` is the loosely typed response from `IDatabase.Execute` / `ExecuteAsync`. Use it when StackExchange.Redis has no first-class helper.

This tutorial uses it for `BITFIELD` and `BITFIELD_RO`:

```csharp
RedisResult result = await db.ExecuteAsync(
    "BITFIELD",
    key, "INCRBY", "u32", "#0", 1, "INCRBY", "u32", "#1", 5);
```

`RedisResult` may be:

- a bulk string
- an integer
- an array of `RedisResult` (BITFIELD returns one integer per subcommand)
- an error (thrown as `RedisServerException` by the client)

Inspect `Resp2Type` (or cast) before assuming a shape. Never `ToString()` an array and parse it.

`ExecuteAsync` is also how you adopt a new Redis 7 command the day it ships, without waiting for a typed helper.

## 2.6 Connection pooling and reuse — the rules

1. **One multiplexer per Redis logical deployment per process.**
2. **Many `IDatabase` uses, zero extra TCP connections.** Throughput comes from pipelining, not from a pool of multiplexers.
3. **Do not open a multiplexer in a `using` inside a controller.**
4. **Do not create a multiplexer per tenant** unless tenants have isolated Redis servers. A prefix is cheaper.
5. **ASP.NET Core DI:** singleton multiplexer, singleton command wrapper, singleton domain services. These types are thread-safe.
6. **Scoped services may depend on the singleton multiplexer.** The reverse is forbidden.
7. **CancellationToken:** `WaitAsync(token)` cancels the HTTP await. Redis still finishes the in-flight command. That is correct — you cannot un-INCR a rate limit because the browser disconnected.
8. **Dispose at shutdown.** `IHost` will dispose the singleton `RedisConnection`, which disposes the multiplexer and closes sockets cleanly.

## 2.7 async / await and threads

Always use the `*Async` methods in ASP.NET Core. The sync methods block a thread-pool thread on a network round trip.

```csharp
// Yes
var value = await db.StringGetAsync(key);

// No — blocks a request thread
var value = db.StringGet(key);
```

StackExchange.Redis completions are efficient; you do not need a custom `TaskScheduler`. `ConfigureAwait(false)` in library-style services avoids capturing the request context. Either style is acceptable in modern ASP.NET Core.

## 2.8 Health checks

A multiplexer that was created with `abortConnect=false` can be "constructed" while Redis is down. Expose `/health` and `PING`.

This repo maps `RedisHealthCheck` to `GET /health`. Kubernetes (or your load balancer) should fail the pod if PING does not return.

## 2.9 Recommended DI graph

```text
IOptions<RedisOptions>          singleton config
        │
        ▼
RedisConnection                 singleton, owns ConnectionMultiplexer
        │
        ▼
IRedisStringCommands            singleton, holds IDatabase
        │
        ├── CacheService
        ├── SessionService
        ├── InventoryService
        ├── UserProfileService
        ├── FeatureConfigService
        ├── RateLimitService
        └── BitmapAnalyticsService
```

Controllers depend on the domain services, not on `IDatabase`. That keeps Redis commands testable and keeps key names out of HTTP handlers.
