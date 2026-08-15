# 3. Redis STRING command reference

Every command below is implemented in `IRedisStringCommands` and exercised by the API. Complexity assumes a typical small value unless noted.

Legend:

- **When** — the .NET situation that should trigger this command
- **Why** — the property you are buying (atomicity, RTT, TTL, memory)
- **Avoid** — the usual misuse

---

## SET

```text
SET key value [NX | XX] [EX seconds | PX milliseconds | EXAT | PXAT | KEEPTTL] [GET]
```

```csharp
await db.StringSetAsync(key, value, TimeSpan.FromMinutes(5));
await db.StringSetAsync(key, value, TimeSpan.FromMinutes(5), When.NotExists); // SET NX
```

**When:** writing a cache entry, session, config knob, lock, or idempotency key.

**Why:** one command sets bytes and optional TTL. `NX` / `XX` make the write conditional without a race.

**Avoid:** `SET` without TTL on cache keys. `SET` on an existing key **clears** the old TTL unless you pass `KEEPTTL`.

---

## GET

```text
GET key
```

```csharp
RedisValue value = await db.StringGetAsync(key);
if (value.IsNull) { /* miss */ }
```

**When:** cache-aside read, config read, loading a session you will not slide (rare).

**Why:** O(1) exact-key lookup. This is the default read.

**Avoid:** using GET to implement `GET-then-mutate`. Use `INCR`, `GETSET`, `GETDEL`, or `GETEX` instead.

---

## GETDEL

```text
GETDEL key
```

```csharp
RedisValue once = await db.StringGetDeleteAsync(key);
```

**When:** consume-once values — nonce, one-time download token, "show this flash message once", drain a staging payload.

**Why:** read and delete are one atomic command. Two clients cannot both observe the value.

**Avoid:** ordinary cache reads. You would evict on every hit.

---

## GETEX

```text
GETEX key EX seconds
```

```csharp
RedisValue session = await db.StringGetSetExpiryAsync(key, TimeSpan.FromMinutes(30));
```

**When:** sliding-expiration sessions and "keep this hot object alive" caches.

**Why:** GET + expire in one round trip. No window where the value is read but TTL is not refreshed.

**Avoid:** fixed-TTL caches (CDN fragments, product pages). Sliding them can pin stale data forever.

---

## GETSET

```text
GETSET key value
```

```csharp
RedisValue previous = await db.StringGetSetAsync(key, nextValue);
```

Redis 6.2+ also offers `SET key value GET`, which can combine with `EX` / `NX`. StackExchange.Redis `StringGetSetAsync` maps to the classic command.

**When:** rotating a session document or swapping a generation token and you need the previous value for audit or cleanup.

**Why:** atomic swap. The previous value cannot be lost to a concurrent writer in the same way a GET/SET pair can.

**Avoid:** incrementing numbers. Use `INCR`. GETSET on a counter is how lost updates return.

Note: `GETSET` does not set a TTL. Follow it with `EXPIRE` or prefer `SET key value EX 1800 GET` via `ExecuteAsync` if you need both.

---

## SETNX

```text
SETNX key value
```

Modern form: `SET key value NX [EX seconds]`.

```csharp
bool created = await db.StringSetAsync(key, value, expiry, When.NotExists);
```

**When:** first-write-wins — bootstrap `config:payment:timeout`, create a unique session id, take a lock, store an idempotency key.

**Why:** the "does it exist?" check and the write cannot interleave.

**Avoid:** `SETNX` + a later `EXPIRE` for locks. If the process dies between them, the lock never expires. Always use `SET NX EX`.

---

## MGET

```text
MGET key1 key2 ...
```

```csharp
RedisValue[] values = await db.StringGetAsync(new RedisKey[]
{
    "tutorial:user:1001:name",
    "tutorial:user:1001:email"
});
```

**When:** you stored related fields as separate STRINGs (`user:1001:name`, `user:1001:email`) and need them together.

**Why:** one network round trip instead of N. Atomic snapshot of those keys.

**Avoid:** MGET of hundreds of large JSON blobs. You will spike memory on both sides. Batch.

On Cluster, all keys must live in the same slot (use hash tags) or the client must split the command.

---

## MSET

```text
MSET key1 value1 key2 value2 ...
```

```csharp
await db.StringSetAsync(new KeyValuePair<RedisKey, RedisValue>[]
{
    new("tutorial:user:1001:name", "Ada"),
    new("tutorial:user:1001:email", "ada@example.com")
});
```

**When:** write several related STRING fields together (name + email).

**Why:** atomic multi-key write. Readers doing `MGET` never see name updated and email stale from this write.

**Avoid:** treating MSET as a distributed transaction with SQL. It is atomic in Redis only.

MSET cannot set per-key TTLs. If each field needs a TTL, use a pipeline of `SET EX` or store one JSON STRING.

---

## MSETNX

```text
MSETNX key1 value1 key2 value2 ...
```

```csharp
bool claimed = await db.StringSetAsync(pairs, When.NotExists);
```

**When:** claim a *group* of keys only if **none** of them exist — reserve `user:1001:name` and `user:1001:email` on first registration.

**Why:** all-or-nothing. If either key exists, nothing is written.

**Avoid:** updates. MSETNX is for reservation, not mutation.

---

## INCR

```text
INCR key
```

```csharp
long n = await db.StringIncrementAsync(key);
```

If the key is missing, Redis treats it as `0`, then increments to `1`.

**When:** rate-limit hits, page views, unique IDs (`id:order`), anything that only goes up by one.

**Why:** atomic, O(1), no read/modify/write in .NET.

**Avoid:** incrementing JSON. Avoid using INCR as a lock.

---

## INCRBY

```text
INCRBY key increment
```

```csharp
long stock = await db.StringIncrementAsync(key, 5);
```

**When:** add N units (restock, batch events, credit a quota).

**Why:** same atomicity as INCR, any 64-bit delta (positive or negative).

---

## INCRBYFLOAT

```text
INCRBYFLOAT key increment
```

```csharp
double balance = await db.StringIncrementAsync(key, 1.25);
```

**When:** fractional counters — scores, approximate balances, measured quantities.

**Why:** atomic float add. Redis rewrites a canonical decimal string.

**Avoid:** money that must be exact to the cent. Use integer cents with `INCRBY`, or your database. Binary floating point is the wrong ledger.

---

## DECR / DECRBY

```text
DECR key
DECRBY key decrement
```

```csharp
long remaining = await db.StringDecrementAsync(stockKey, units);
```

**When:** inventory reservation, remaining quota, countdown latches.

**Why:** the safe form of "read stock, subtract, write stock".

**Avoid:** assuming Redis will stop at zero. `DECR` will go negative. Guard in Lua, or compensate (this tutorial's `InventoryService` increments back and fails the request).

---

## APPEND

```text
APPEND key value
```

```csharp
long newLength = await db.StringAppendAsync(key, chunk);
```

**When:** building a value incrementally when you do not need random access — small diagnostic buffers, incrementally constructed tokens.

**Why:** atomic concatenation. Creates the key if missing.

**Avoid:** application logs and audit trails. `APPEND` on a growing key is O(N) and a 512 MB foot-gun. Use STREAM or your log stack.

---

## STRLEN

```text
STRLEN key
```

```csharp
long length = await db.StringLengthAsync(key);
```

**When:** decide whether to `GET` the whole value, or `GETRANGE` a slice; metrics; validating a write.

**Why:** O(1). Redis stores the length; it does not scan the bytes.

Missing key → `0`.

---

## GETRANGE

```text
GETRANGE key start end
```

```csharp
RedisValue slice = await db.StringGetRangeAsync(key, 0, 15);
```

Indexes are inclusive. Negative indexes count from the end (`-1` is the last byte).

**When:** fixed-width records, reading a header from a binary blob, paging a large but still reasonable STRING.

**Why:** avoid pulling a large value over the network when you need a prefix.

**Avoid:** implementing a database on top of one giant STRING.

---

## SETRANGE

```text
SETRANGE key offset value
```

```csharp
long newLength = (long)await db.StringSetRangeAsync(key, 4, "XYZ");
```

**When:** patch a fixed-width binary record in place (rare, but O(1-ish) for small patches).

**Why:** mutate bytes without rewriting the whole STRING.

**Avoid:** JSON edits. You will corrupt UTF-8. Zero-fill from offset `0` to a huge offset allocates a giant STRING — a known memory-amplification trick. Bound offsets.

---

## SETBIT / GETBIT

```text
SETBIT key offset value
GETBIT key offset
```

```csharp
await db.StringSetBitAsync(dauKey, userId, true);
bool active = await db.StringGetBitAsync(dauKey, userId);
```

**When:** boolean flags addressed by integer id — daily active users, feature-available bits, "seen this item".

**Why:** one bit per user instead of a SET of ids. 1 million users ≈ 125 KB.

**Avoid:** sparse 64-bit ids (Snowflake). Offset `9_000_000_000_000` allocates an impossible STRING. Map users through a dense integer, or use a SET.

`SETBIT` returns the **previous** bit.

---

## BITCOUNT

```text
BITCOUNT key [start end [BYTE | BIT]]
```

```csharp
long dau = await db.StringBitCountAsync(dauKey);
```

**When:** cardinality of a bitmap ("how many users were active today?").

**Why:** faster than storing a SET and calling `SCARD` when ids are dense.

**Avoid:** calling it on huge bitmaps on the hot path without caching the result. It is O(N) in the bitmap size.

---

## BITPOS

```text
BITPOS key bit [start [end [BYTE | BIT]]]
```

```csharp
long first = await db.StringBitPositionAsync(dauKey, true);
```

**When:** find the first user id that is set (or the first free slot in an allocation bitmap).

**Why:** O(N) scan implemented in C, not in your API loop of GETBIT.

Returns `-1` when the bit is not found (for `1` bits). Searching for `0` in a key that is all ones can return the first bit *after* the stored bytes — read the Redis docs before using it as "first free id".

---

## BITOP

```text
BITOP AND dest key1 key2 ...
BITOP OR dest key1 key2 ...
BITOP XOR dest key1 [key2 ...]
BITOP NOT dest key
```

```csharp
await db.StringBitOperationAsync(
    Bitwise.And,
    destKey,
    new RedisKey[] { day1, day2 });
```

**When:** cohort math — users active on both days (`AND`), either day (`OR`), or a difference (`XOR` / `NOT`).

**Why:** set-algebra on bitmaps without pulling bits into .NET.

**Avoid:** running BITOP on multi-megabyte bitmaps on the main thread of a busy Redis. Do it offline or on a replica-friendly job. Destination is a new STRING; remember to expire it.

---

## BITFIELD

```text
BITFIELD key INCRBY u32 #0 1 INCRBY u32 #1 5 [OVERFLOW WRAP|SAT|FAIL]
BITFIELD key GET u32 #0 SET u32 #1 9
```

```csharp
RedisResult result = await db.ExecuteAsync(
    "BITFIELD", key, "INCRBY", "u32", "#0", 1, "INCRBY", "u32", "#1", 5);
```

**When:** several small integer counters that always travel together (views + clicks, packed telemetry). One key, one RTT, no JSON parse.

**Why:** packed unsigned/signed integers with optional overflow control (`WRAP`, `SAT`, `FAIL`). `#n` is the n-th integer of that width, not a byte offset.

**Avoid:** replacing a HASH of named counters if you need human-readable field names and independent TTLs. BITFIELD is a compact binary layout — document the offsets.

---

## BITFIELD_RO

```text
BITFIELD_RO key GET u32 #0 GET u32 #1
```

```csharp
RedisResult result = await db.ExecuteAsync(
    "BITFIELD_RO", key, "GET", "u32", "#0", "GET", "u32", "#1");
```

**When:** reading packed counters from a **replica**. Replicas reject regular `BITFIELD` because it is classified as a write (even `GET` subcommands historically were).

**Why:** `BITFIELD_RO` is a true read. Safe for `IDatabase` connected with `CommandFlags.DemandReplica` or a replica endpoint.

**Avoid:** mixing INCRBY into this command — it only allows `GET`.

---

## Command chooser

```text
Need a whole document?                     SET / GET
Need it to expire on idle?                 GETEX
Need to consume it once?                   GETDEL
Need the previous value after a swap?      GETSET
Need "write if missing"?                   SET NX
Need several fields, one RTT?              MGET / MSET
Need to reserve several fields?            MSETNX
Need a counter or stock?                   INCR / DECR / INCRBY
Need a fractional counter?                 INCRBYFLOAT
Need to grow text?                         APPEND (small only)
Need a slice?                              GETRANGE / SETRANGE
Need a boolean per integer id?             SETBIT / GETBIT / BITCOUNT
Need cohort intersection?                  BITOP
Need packed integers?                      BITFIELD / BITFIELD_RO
```
