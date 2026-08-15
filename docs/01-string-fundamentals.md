# 1. Redis STRING fundamentals

This chapter is the mental model. Read it before copying commands. STRING is Redis's simplest type and also the one most often used incorrectly.

## 1.1 What a Redis STRING actually is

A Redis STRING is a **binary-safe blob** addressed by a key. Redis does not treat it as a .NET `string`. It does not assume UTF-8. It does not parse JSON. It stores raw bytes.

That means all of the following are valid STRING values:

| Payload | Example key | Why it is still a STRING |
| --- | --- | --- |
| Text | `user:1001:name` → `Ada Lovelace` | UTF-8 bytes |
| Integer | `product:1001:stock` → `42` | Decimal ASCII that INCR can parse |
| Float | `config:payment:timeout` → `2.5` | Decimal ASCII that INCRBYFLOAT can parse |
| JSON | `cache:customer:1001` | Serialized document, opaque to Redis |
| Binary | `session:abc123` token bytes, thumbnails, protobuf | Any byte sequence, including `\0` |

**Binary-safe** means the value may contain any byte, including nulls. You can store a PNG, a `Guid` as 16 bytes, or a `Memory<byte>` from `System.Text.Json` without escaping.

In StackExchange.Redis this is `RedisValue`. It can be created from `string`, `int`, `long`, `double`, `byte[]`, `ReadOnlyMemory<byte>`, and `ReadOnlySequence<byte>`.

```csharp
RedisValue name = "Ada Lovelace";
RedisValue stock = 250;
RedisValue json = """{"id":1001,"tier":"gold"}""";
RedisValue raw = Convert.FromBase64String("AQIDBA==");
```

## 1.2 Maximum size

A single STRING may be **up to 512 MB**.

That is a hard Redis limit, not a recommendation. In a .NET API you should stay far below it:

- Cache entries: kilobytes to a few hundred kilobytes.
- Session documents: small JSON, typically under 16 KB.
- Bitmaps: size is `maxOffset / 8` bytes. A bit at offset 10_000_000 allocates about 1.25 MB.
- `APPEND` / `SETRANGE` on a multi-megabyte value are **O(N)** memory copies on the Redis server.

If a value is growing toward megabytes, STRING is usually the wrong type — or you are using the wrong application design.

## 1.3 Text, numbers, JSON, and binary

Redis has one STRING type. Commands interpret those bytes differently.

### Text

`SET user:1001:name "Ada Lovelace"` stores UTF-8. `GET` returns the same bytes. .NET should encode and decode with UTF-8 (StackExchange.Redis does this for `string` conversions).

Use a dedicated key per field when:

- you read fields independently
- you want `MGET` without parsing JSON
- the field is a uniqueness claim (`user:1001:email`)

### Numbers

If the bytes are a base-10 integer, `INCR`, `DECR`, `INCRBY`, and `DECRBY` treat the STRING as a 64-bit signed integer.

If the bytes are a decimal number, `INCRBYFLOAT` treats it as a floating-point value (Redis uses a long double internally and writes a canonical string back).

```text
SET product:1001:stock 250     # integer STRING
INCRBY product:1001:stock -3   # 247 — atomic, no race
```

If the value is not a number, increment commands return `ERR value is not an integer or out of range`. Do not `INCR` a JSON blob.

### Serialized JSON

Redis does not know it is JSON. `GET cache:customer:1001` returns the whole document. Partial updates require `GET` → deserialize → mutate → `SET` in .NET, which is **not atomic** unless you add a lock, a version field, or a Lua script.

Use a JSON STRING when the API always reads or writes the **entire** object:

- cache-aside projections
- session documents
- rendered fragments
- idempotent request payloads

Do **not** use a JSON STRING when you frequently change one nested field. That is a HASH or RedisJSON problem.

### Binary data

```csharp
await db.StringSetAsync("tutorial:avatar:1001", jpegBytes, TimeSpan.FromHours(1));
byte[]? jpeg = await db.StringGetAsync("tutorial:avatar:1001");
```

Prefer binary over Base64 inside Redis. Base64 wastes ~33% memory and CPU. If you must expose binary over HTTP, encode at the API boundary, not in the cache.

## 1.4 TTL and expiration

STRING values (like every Redis key) may have a time to live.

| Command | Effect |
| --- | --- |
| `SET key value EX 300` | Write and expire in 300 seconds |
| `SET key value PX 2500` | Expire in 2500 milliseconds |
| `SET key value KEEPTTL` | Overwrite value, keep existing TTL |
| `GETEX key EX 300` | Read and **reset** TTL atomically |
| `EXPIRE key 300` | Set TTL on an existing key |
| `TTL key` | Remaining seconds, or `-1` / `-2` |

**Why TTL exists in real .NET systems**

- Cache entries must die even if the app forgets to evict them.
- Sessions need idle timeouts.
- Rate-limit windows must disappear.
- Idempotency keys should outlive retries, then vanish.
- Feature-flag overrides should be temporary.

**Rules that prevent production incidents**

1. Set TTL at write time (`SET` with expiry). A later `EXPIRE` is a second round trip and can be forgotten after a crash.
2. Use `GETEX` for sliding sessions. `GET` + `EXPIRE` is two commands; a crash between them leaves a session that never slides.
3. Remember that `SET` **replaces** the TTL unless you pass `KEEPTTL`. A refresh that does `SET` without expiry turns a 30-minute session into an immortal key.
4. Redis expires keys lazily and on a background cycle. A key may sit in memory briefly after TTL. Do not rely on expiry as a business transaction.

## 1.5 Atomic operations

Redis executes one command at a time on a given key (more precisely: the server is single-threaded for command execution — see below). Therefore:

```text
INCR page:views
```

is atomic. One hundred ASP.NET instances can call it concurrently and the counter will be exact.

These are **not** atomic as a group:

```csharp
var stock = (int)await db.StringGetAsync(key);   // command 1
await db.StringSetAsync(key, stock - 1);         // command 2
```

Two checkouts can both read `1` and both write `0`. That is the classic lost-update bug. The STRING-native fix is `DECR` / `DECRBY`, or `SET key value NX`, or a Lua script that checks and writes in one server-side program.

Atomic STRING primitives you should reach for first:

| Need | Command |
| --- | --- |
| Counter | `INCR` / `INCRBY` / `DECR` / `DECRBY` |
| Write only if missing | `SET NX` (`SETNX`) |
| Write only if present | `SET XX` |
| Swap and return old | `GETSET` or `SET` + `GET` |
| Read and delete | `GETDEL` |
| Read and refresh TTL | `GETEX` |
| Multi-key write | `MSET` / `MSETNX` |

`MSET` is atomic across the listed keys. `MGET` is atomic across the listed keys. They are still not a MULTI/EXEC transaction with your later SQL write.

## 1.6 Single-threaded command execution

Redis 7 still executes commands on a single main thread (I/O may use more threads; `I/O threading` does not make two `INCR`s interleave on one key).

Consequences for .NET developers:

- You do **not** need a mutex around `INCR`. The server already serializes it.
- A slow command blocks other commands on that instance. `GETRANGE` on a 100 MB STRING, `BITOP` on huge bitmaps, and `KEYS *` are availability bugs.
- Pipelining and multiplexing (what `ConnectionMultiplexer` does) increase throughput because they reduce network idle time, not because Redis runs your commands in parallel on one key.
- Horizontal scaling is done with replicas (reads) and Cluster (shards), not by opening more TCP connections from one app.

## 1.7 O(1) vs O(N)

Big-O is measured in **bytes of the STRING**, not in "number of keys in the database".

| Command | Complexity | Practical meaning |
| --- | --- | --- |
| `GET` / `SET` | O(1) for small values; cost grows with value size | Fine for KB documents; avoid multi-MB blobs |
| `INCR*` / `DECR*` | O(1) | Ideal counters |
| `SETNX` / `GETDEL` / `GETEX` / `GETSET` | O(1) | Same as GET/SET |
| `MGET` / `MSET` | O(N) in **number of keys** | One RTT for many small keys is a win |
| `STRLEN` | O(1) | Cheap |
| `APPEND` | O(N) to grow/reallocate | Fine for small growth; dangerous for large logs |
| `GETRANGE` / `SETRANGE` | O(N) for the touched range / new size | Use on modest strings |
| `SETBIT` / `GETBIT` | O(1) | Bitmap flags |
| `BITCOUNT` / `BITPOS` | O(N) | Full-key scan of the bitmap |
| `BITOP` | O(N) | Allocates a new STRING of the longest input |
| `BITFIELD` | O(1) per subcommand on a packed integer | Excellent for small packed counters |

**Rule:** if a command is O(N) in the value size, bound the value size. A DAU bitmap of user ids `0..10_000_000` is ~1.25 MB and `BITCOUNT` is acceptable. A bitmap of raw `long` user ids in the billions is a memory incident.

## 1.8 When STRING is the correct data structure

Use STRING when the value is **one opaque thing** or **one number**, and you access it by exact key.

Canonical keys from this tutorial:

```text
user:1001:name              # independent text field
user:1001:email             # independent text field
product:1001:stock          # atomic integer
config:payment:timeout      # single operational knob
session:abc123              # JSON document + TTL
cache:customer:1001         # cache-aside JSON + TTL
```

Other excellent STRING jobs:

- Rate-limit counters (`INCR` + TTL)
- Unique ID sequences (`INCR`)
- Idempotency keys (`SET NX EX`)
- Distributed locks (`SET lock:order:99 token NX EX 30`)
- Presence / DAU bitmaps (`SETBIT`)
- Packed counters (`BITFIELD`)
- One-time tokens (`GETDEL`)
- Sliding sessions (`GETEX`)

## 1.9 When STRING should NOT be used

| You need… | Do not use STRING | Use instead |
| --- | --- | --- |
| Query by field (`tier = gold`) | JSON blob you scan in .NET | HASH + secondary index, RedisJSON + RedisQuery, or your database |
| Frequently update one field of a large object | GET/deserialize/SET | HASH or RedisJSON |
| A collection of items | Concatenated JSON array | LIST, SET, ZSET, STREAM |
| Uniqueness of many members | One giant CSV STRING | SET |
| Ranked leaderboards | Home-grown string scores | ZSET |
| Time-ordered events | `APPEND` a log | STREAM |
| Relations / graphs | Encoded pointers | SET / application DB |
| Values approaching tens of MB | One STRING | Object store + cache a pointer, or split keys |
| Multi-field atomic compare-and-set with business rules | Hope `MSET` is enough | Lua, `MULTI/EXEC`, or Redis 7 functions |

A useful test: **if you have to parse the value to decide the next write, STRING is getting uncomfortable.** Counters and whole-document cache-aside still pass that test. A JSON shopping cart you mutate item-by-item does not.

## 1.10 Key naming

Treat keys as a public contract.

```text
{prefix}:{entity}:{id}:{field}
```

Examples:

```text
tutorial:user:1001:name
tutorial:product:1001:stock
tutorial:config:payment:timeout
tutorial:session:abc123
tutorial:cache:customer:1001
```

Why this shape:

- `SCAN tutorial:user:1001:*` finds one user's STRING fields.
- Related keys sort together in Redis Insight.
- A prefix (`tutorial:`) lets many apps share one Redis without collisions.
- Avoid spaces, unbounded user input, and keys that grow forever (`cache:search:{rawQuery}`).

Hash tags (`{user:1001}:name`) matter only on Redis Cluster, where multi-key commands (`MGET`, `MSET`, `BITOP`) require the same slot. This tutorial uses a single-node Docker Redis; the code still keeps related fields under a shared entity id so Cluster migration stays possible.
