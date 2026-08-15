# 4. Real-world STRING patterns in ASP.NET Core

This chapter connects the commands to the services in this repository. Each pattern lists the key, the commands, and the failure mode you are avoiding.

## 4.1 Cache-aside customer projection

**Key:** `cache:customer:1001`  
**Commands:** `SET EX`, `GET`, `GETEX`, `GETDEL`  
**Service:** `CacheService`

```text
API request
    │
    ├─ GET cache:customer:1001
    │     hit  → deserialize JSON → return
    │     miss → query SQL / HTTP
    │              └─ SET cache:customer:1001 {json} EX 300
```

**Why STRING:** the handler always needs the whole projection. There is no "update only the email in cache" path — the source of truth is the database. On change, delete or overwrite the whole key.

**Why not HASH:** a HASH of the same fields would require `HGETALL` anyway.

Use `GETEX` only if a *hot* customer should stay cached while traffic continues. Use `GETDEL` when an admin "bust cache" action should also return the last cached copy for an audit log.

## 4.2 Sliding session

**Key:** `session:abc123`  
**Commands:** `SET EX`, `GETEX`, `SET NX EX`, `GETSET`  
**Service:** `SessionService`

Idle timeout is a product requirement: 30 minutes after the last request, the user is signed out.

```csharp
var session = await sessions.TouchAsync(sessionId, TimeSpan.FromMinutes(30), ct);
```

That is `GETEX session:abc123 EX 1800`. One command.

`SET NX` is used at login when the session id is client-visible or generated in a race. If two tabs mint the same id, only one document is stored.

`GETSET` is used on rotation: write the new claims document, receive the old one, persist the old id to a denylist if you need logout-all-devices semantics.

**Failure mode avoided:** `GET` then `EXPIRE` — process crash leaves a session that no longer slides and silently expires mid-browsing, or worse, a `SET` without TTL that never expires.

## 4.3 Inventory

**Key:** `product:1001:stock`  
**Commands:** `SET` (seed), `DECRBY` (reserve), `INCRBY` (release), `GET` (read)  
**Service:** `InventoryService`

Two checkouts must not both take the last unit. `DECRBY` is the primitive.

Redis will happily decrement below zero. The service compensates by incrementing back and returning HTTP 409. A production storefront should replace that compensate step with a Lua script:

```text
local stock = tonumber(redis.call('GET', KEYS[1]) or '0')
if stock < tonumber(ARGV[1]) then return -1 end
return redis.call('DECRBY', KEYS[1], ARGV[1])
```

The tutorial stays on raw STRING commands so you can see the race and the compensation. The *lesson* is: never `GET` stock in C# and `SET` stock-1.

## 4.4 Independent user fields

**Keys:** `user:1001:name`, `user:1001:email`  
**Commands:** `MSET`, `MGET`, `MSETNX`  
**Service:** `UserProfileService`

Use two STRINGs when:

- some callers need only the name
- you want to claim both keys atomically on registration (`MSETNX`)
- you are not querying "all users with this email" from Redis (that needs an index)

`MGET` gives you a consistent pair. `MSET` writes a consistent pair. `MSETNX` is first-registration.

If you later need twenty fields and always load them together, collapse to one JSON STRING or a HASH. Do not create twenty keys out of habit.

## 4.5 Operational config

**Key:** `config:payment:timeout`  
**Commands:** `SET`, `SET NX`, `GET`, `TTL`  
**Service:** `FeatureConfigService`

Every instance can call bootstrap on startup:

```text
SET config:payment:timeout 30 NX
```

Only the first instance writes. Operators later `SET` a new value (optionally with TTL for a temporary override). The API `GET`s on the hot path — a single integer STRING is cheaper than a config HASH when you have one knob.

Do not store secrets this way without encryption and ACL. Redis is not your secret manager.

## 4.6 Fixed-window rate limit

**Key:** `ratelimit:{client}:{windowStart}`  
**Commands:** `INCR`, `EXPIRE`  
**Service:** `RateLimitService`

```text
n = INCR ratelimit:42:1710000000
if n == 1: EXPIRE key 60
if n > limit: 429
```

**Why STRING:** the value *is* the count. A HASH or LIST would be slower and larger.

**Caveats you should know:**

- `INCR` then `EXPIRE` is two commands. If the process dies after INCR on a new key, the counter can live forever. For a tutorial this is acceptable; in production use a Lua script or `SET key 1 EX 60 NX` plus `INCR` with a known TTL via `SET` `KEEPTTL` patterns, or Redis 7 `INCR` + `EXPIRE NX`.
- Fixed windows burst at the boundary. Sliding windows need more keys or a ZSET.

## 4.7 Unique IDs

**Key:** `id:order`  
**Command:** `INCR`

```csharp
long orderId = await rateLimits.NextIdAsync("order", ct);
```

This is the simplest globally unique monotonic id. It is not a UUID. It is not a Snowflake. It **is** perfect for order numbers, invoice sequences, and short codes when you can tolerate Redis being the source of truth for that sequence.

Persist a high-water mark if you cannot afford to restart the sequence after a flush.

## 4.8 Daily active users (bitmap)

**Key:** `analytics:dau:20260815`  
**Commands:** `SETBIT`, `GETBIT`, `BITCOUNT`, `BITPOS`, `BITOP`  
**Service:** `BitmapAnalyticsService`

User `1001` active today:

```text
SETBIT analytics:dau:20260815 1001 1
```

Count:

```text
BITCOUNT analytics:dau:20260815
```

Users active both days:

```text
BITOP AND analytics:dau-overlap analytics:dau:20260815 analytics:dau:20260814
```

**Why STRING:** a SET of 10 million user ids is tens or hundreds of MB. A dense bitmap is ~1.25 MB.

**Requirement:** user ids must be dense non-negative integers. If your ids are GUIDs, allocate a dense integer (another `INCR` key) or do not use bitmaps.

## 4.9 Packed metrics (BITFIELD)

**Key:** `metrics:home`  
**Commands:** `BITFIELD INCRBY`, `BITFIELD_RO GET`

Two `u32` counters in one STRING: views at `#0`, clicks at `#1`.

```text
BITFIELD metrics:home INCRBY u32 #0 1 INCRBY u32 #1 0
BITFIELD_RO metrics:home GET u32 #0 GET u32 #1
```

Use this when you would otherwise keep `metrics:home:views` and `metrics:home:clicks` as two INCR keys and always read both. One key, one RTT, no JSON.

Use `BITFIELD_RO` on replicas. Regular `BITFIELD` is a write.

## 4.10 Binary payloads

The lab endpoint accepts Base64 and stores **raw bytes** in Redis. That is the correct boundary:

- HTTP / JSON: Base64
- Redis STRING: `byte[]`

Do not double-encode. Do not `ToString()` a `RedisValue` that holds binary — you will corrupt it. Use `byte[]` conversion.

## 4.11 Pattern chooser

| ASP.NET feature | Key example | Commands |
| --- | --- | --- |
| Response cache | `cache:customer:1001` | `SET EX`, `GET` |
| Sliding session | `session:abc123` | `SET EX`, `GETEX` |
| One-time token | `nonce:{id}` | `SET EX`, `GETDEL` |
| Stock | `product:1001:stock` | `INCRBY`, `DECRBY` |
| Profile fields | `user:1001:name` | `MGET`, `MSET`, `MSETNX` |
| Config | `config:payment:timeout` | `SET NX`, `GET` |
| Rate limit | `ratelimit:42:window` | `INCR`, `EXPIRE` |
| Order id | `id:order` | `INCR` |
| DAU | `analytics:dau:20260815` | `SETBIT`, `BITCOUNT`, `BITOP` |
| Packed KPIs | `metrics:home` | `BITFIELD`, `BITFIELD_RO` |
