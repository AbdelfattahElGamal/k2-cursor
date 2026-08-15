# Expert Redis STRING tutorial for .NET

A hands-on tutorial that teaches the Redis **STRING** data structure from first principles through production ASP.NET Core patterns.

You will run a real Web API against Redis 7, issue every important STRING command through StackExchange.Redis, and learn **when** and **why** each command belongs in a .NET backend — not only how the syntax looks.

| Stack | Version |
| --- | --- |
| C# / ASP.NET Core | .NET 8 (compatible with 9 and 10) |
| Redis | 7.4 via Docker |
| Client | StackExchange.Redis 3.x |
| Style | DI, `async`/`await`, `CancellationToken`, singleton multiplexer |

## What you will learn

1. What a Redis STRING really is (binary-safe bytes, not a .NET `string`)
2. When STRING is the right type — and when it is a mistake
3. How `ConnectionMultiplexer`, `IDatabase`, `RedisKey`, `RedisValue`, and `RedisResult` fit together
4. Every important STRING command, mapped to a real endpoint
5. Production patterns: cache-aside, sliding sessions, inventory, rate limits, bitmaps, packed counters

## Tutorial chapters

| Chapter | File |
| --- | --- |
| 1. STRING fundamentals | [docs/01-string-fundamentals.md](docs/01-string-fundamentals.md) |
| 2. StackExchange.Redis + DI | [docs/02-dotnet-client.md](docs/02-dotnet-client.md) |
| 3. Command reference (SET → BITFIELD_RO) | [docs/03-string-commands.md](docs/03-string-commands.md) |
| 4. Real-world .NET patterns | [docs/04-real-world-patterns.md](docs/04-real-world-patterns.md) |

Read chapter 1 before starting the API. The code is intentionally thin; the chapters explain the design choices.

## Quick start

```bash
docker compose up -d
dotnet run --project src/RedisStringTutorial.Api
```

Open Swagger at [http://localhost:5046/swagger](http://localhost:5046/swagger) and health at [http://localhost:5046/health](http://localhost:5046/health).

Redis is published on `localhost:6379`. All tutorial keys are prefixed with `tutorial:` so they will not collide with other data on a shared instance.

```bash
docker exec -it redis-string-tutorial redis-cli
GET tutorial:user:1001:name
TTL tutorial:session:abc123
```

## Mental model in one page

A Redis STRING is a **binary-safe blob up to 512 MB**. Redis does not parse your JSON, your UTF-8, or your protobuf. Commands interpret those bytes as:

- opaque text / JSON / binary (`SET` / `GET` / `GETEX` / `GETDEL` / `GETSET`)
- a 64-bit integer (`INCR` / `DECR` / `INCRBY` / `DECRBY`)
- a float (`INCRBYFLOAT`)
- a bit array (`SETBIT` / `GETBIT` / `BITCOUNT` / `BITPOS` / `BITOP`)
- packed integers (`BITFIELD` / `BITFIELD_RO`)

Redis executes commands **one at a time** on the main thread. `INCR` is atomic. `GET` then `SET` from C# is not.

```text
user:1001:name              text field          GET / SET / MGET / MSET
user:1001:email             text field          MGET / MSET / MSETNX
product:1001:stock          integer             INCRBY / DECRBY
config:payment:timeout      integer config      SET NX / GET
session:abc123              JSON + TTL          SET EX / GETEX / GETSET
cache:customer:1001         JSON + TTL          SET EX / GET / GETDEL
```

**Use STRING** when the value is one document or one number you look up by exact key.

**Do not use STRING** when you need to query by field, mutate one nested property, store a collection, or grow a value toward megabytes. Those jobs belong to HASH, SET, ZSET, STREAM, RedisJSON, or your primary database.

Full discussion: [docs/01-string-fundamentals.md](docs/01-string-fundamentals.md).

## Architecture

```text
HTTP controllers
        │
 domain services (cache, session, inventory, users, config, rate limit, bitmaps)
        │
 IRedisStringCommands          one method per Redis STRING command
        │
 RedisConnection               singleton ConnectionMultiplexer (the pool)
        │
 Redis 7  (docker compose)
```

Rules this project follows:

- **One** `ConnectionMultiplexer` for the process. It *is* the connection pool.
- `IDatabase` is a cheap handle, not a leased connection.
- Domain services are singletons and thread-safe.
- `CancellationToken` is honored with `WaitAsync`. Cancelling a request does not undo an `INCR` already sent to Redis.
- Keys are built in `RedisKeys` — never concatenated inside controllers.

Details: [docs/02-dotnet-client.md](docs/02-dotnet-client.md).

## Walk the API

The following sequence hits every command family. Use Swagger or curl.

### 1. Text, numbers, JSON, binary — `SET` / `GET` / `STRLEN` / TTL

```http
PUT /api/lab/strings
{ "key": "tutorial:user:1001:name", "text": "Ada Lovelace" }

PUT /api/lab/strings
{ "key": "tutorial:demo:json", "json": "{\"id\":1001,\"tier\":\"gold\"}", "ttlSeconds": 120 }

GET /api/lab/strings/tutorial:user:1001:name
```

### 2. Cache-aside — `SET EX` / `GET` / `GETEX` / `GETDEL`

```http
PUT /api/cache/customers/1001?ttlSeconds=300
{ "name": "Ada", "email": "ada@example.com", "tier": "gold" }

GET /api/cache/customers/1001
GET /api/cache/customers/1001/touch?ttlSeconds=300
DELETE /api/cache/customers/1001
```

### 3. Sliding session — `SET NX` / `GETEX` / `GETSET`

```http
POST /api/sessions/abc123/exclusive?idleSeconds=1800
{ "userId": 1001, "role": "member", "claims": { "plan": "pro" } }

GET /api/sessions/abc123?idleSeconds=1800
```

### 4. Inventory — `INCR` / `INCRBY` / `DECR` / `DECRBY`

```http
PUT  /api/products/1001/stock?units=250
POST /api/products/1001/stock/reserve?units=3
POST /api/products/1001/stock/release?units=1
GET  /api/products/1001/stock
```

### 5. Profile fields — `MSET` / `MGET` / `MSETNX`

```http
POST /api/users/1001/claim
{ "name": "Ada Lovelace", "email": "ada@example.com" }

GET /api/users/1001
```

### 6. Config — `SET` / `SETNX` / `GET`

```http
POST /api/config/payment/timeout/bootstrap?timeoutSeconds=30
GET  /api/config/payment/timeout
```

### 7. Rate limit and IDs — `INCR` / `INCRBYFLOAT`

```http
POST /api/rate-limits/42?limit=10&windowSeconds=60
POST /api/ids/order
POST /api/balances/acct-1?delta=1.25
```

### 8. Bitmaps and packed ints — `SETBIT` / `BITCOUNT` / `BITOP` / `BITFIELD` / `BITFIELD_RO`

```http
POST /api/analytics/dau/2026-08-15/users/1001
GET  /api/analytics/dau/2026-08-15/count
POST /api/analytics/dau/intersect?left=2026-08-15&right=2026-08-14
POST /api/analytics/metrics/home?views=1&clicks=1
GET  /api/analytics/metrics/home
```

### 9. Slices and consume-once — `APPEND` / `GETRANGE` / `SETRANGE` / `GETDEL` / `GETSET`

```http
POST /api/lab/strings/tutorial:note/append
"hello"

GET  /api/lab/strings/tutorial:note/range?start=0&end=4
POST /api/lab/strings/tutorial:note/getset
"replaced"

POST /api/lab/strings/tutorial:note/getdel
```

Command-by-command theory: [docs/03-string-commands.md](docs/03-string-commands.md).  
Why these endpoints exist: [docs/04-real-world-patterns.md](docs/04-real-world-patterns.md).

## Project layout

```text
docker-compose.yml                          Redis 7.4
docs/                                       tutorial chapters
src/RedisStringTutorial.Api/
  Program.cs                                DI + health + Swagger
  Configuration/RedisOptions.cs
  Infrastructure/Redis/
    RedisConnection.cs                      ConnectionMultiplexer owner
    RedisKeys.cs                            user:1001:name and friends
    RedisHealthCheck.cs
  Services/
    IRedisStringCommands.cs                 every STRING command
    CacheService.cs                         cache:customer:{id}
    SessionService.cs                       session:{id}
    InventoryService.cs                     product:{id}:stock
    UserProfileService.cs                   user:{id}:name / email
    FeatureConfigService.cs                 config:payment:timeout
    RateLimitService.cs                     INCR windows + ID sequences
    BitmapAnalyticsService.cs               SETBIT / BITOP / BITFIELD
    StringLabService.cs                     raw text / json / binary lab
  Controllers/                              one area per pattern
```

## Configuration

`src/RedisStringTutorial.Api/appsettings.json`:

```json
{
  "Redis": {
    "ConnectionString": "localhost:6379,abortConnect=false,connectRetry=3,connectTimeout=5000",
    "Database": 0,
    "KeyPrefix": "tutorial:"
  }
}
```

Override with environment variables in any hosting environment:

```text
Redis__ConnectionString=redis:6379,abortConnect=false
Redis__KeyPrefix=tutorial:
```

## Production notes worth stealing

1. Register `ConnectionMultiplexer` as a singleton. A multiplexer per request will take down Redis.
2. Put TTL on `SET`, not as a follow-up `EXPIRE`, unless you have a reason.
3. Sliding sessions are `GETEX`, not `GET` + `EXPIRE`.
4. Counters are `INCR`/`DECR`, not `GET` + `SET`.
5. `SET NX EX` is a lock or idempotency key. `SETNX` + `EXPIRE` is a lock that can live forever.
6. Bitmaps need dense integer ids. GUIDs as bit offsets will allocate enormous STRINGs.
7. `INCRBYFLOAT` is not a ledger. Store money as integer cents.
8. `APPEND` is not a log. Use STREAM or a logging product.
9. Bound O(N) commands (`BITCOUNT`, `BITOP`, `GETRANGE` on large values).
10. Cancelled HTTP requests must not be expected to roll back Redis. Design increments and locks to be safe if the client disappears.

## License

This tutorial is part of the repository and intended for learning and adaptation in your own services.
