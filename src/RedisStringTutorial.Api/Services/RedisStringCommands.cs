using RedisStringTutorial.Api.Infrastructure.Redis;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

/// <summary>
/// Thin async adapter over <see cref="IDatabase"/> STRING operations.
/// <para>
/// StackExchange.Redis commands already in flight cannot be aborted on the server.
/// <see cref="Task.WaitAsync(CancellationToken)"/> unblocks the ASP.NET request when the
/// caller cancels; the multiplexer still completes the Redis round-trip.
/// </para>
/// </summary>
public sealed class RedisStringCommands : IRedisStringCommands
{
    private readonly IDatabase _db;

    public RedisStringCommands(RedisConnection connection)
    {
        _db = connection.GetDatabase();
    }

    public Task<bool> SetAsync(
        RedisKey key,
        RedisValue value,
        TimeSpan? expiry = null,
        When when = When.Always,
        CancellationToken cancellationToken = default) =>
        Await(_db.StringSetAsync(key, value, expiry, when: when), cancellationToken);

    public Task<RedisValue> GetAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetAsync(key), cancellationToken);

    public Task<RedisValue> GetDeleteAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetDeleteAsync(key), cancellationToken);

    public Task<RedisValue> GetExAsync(RedisKey key, TimeSpan expiry, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetSetExpiryAsync(key, expiry), cancellationToken);

    public Task<RedisValue> GetSetAsync(RedisKey key, RedisValue value, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetSetAsync(key, value), cancellationToken);

    public Task<bool> SetIfNotExistsAsync(
        RedisKey key,
        RedisValue value,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default) =>
        Await(_db.StringSetAsync(key, value, expiry, when: When.NotExists), cancellationToken);

    public Task<RedisValue[]> MultiGetAsync(RedisKey[] keys, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetAsync(keys), cancellationToken);

    public async Task MultiSetAsync(
        IReadOnlyList<KeyValuePair<RedisKey, RedisValue>> pairs,
        CancellationToken cancellationToken = default)
    {
        await Await(_db.StringSetAsync(pairs.ToArray()), cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> MultiSetIfNotExistsAsync(
        IReadOnlyList<KeyValuePair<RedisKey, RedisValue>> pairs,
        CancellationToken cancellationToken = default) =>
        Await(_db.StringSetAsync(pairs.ToArray(), When.NotExists), cancellationToken);

    public Task<long> IncrementAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.StringIncrementAsync(key), cancellationToken);

    public Task<long> IncrementByAsync(RedisKey key, long value, CancellationToken cancellationToken = default) =>
        Await(_db.StringIncrementAsync(key, value), cancellationToken);

    public Task<double> IncrementByFloatAsync(RedisKey key, double value, CancellationToken cancellationToken = default) =>
        Await(_db.StringIncrementAsync(key, value), cancellationToken);

    public Task<long> DecrementAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.StringDecrementAsync(key), cancellationToken);

    public Task<long> DecrementByAsync(RedisKey key, long value, CancellationToken cancellationToken = default) =>
        Await(_db.StringDecrementAsync(key, value), cancellationToken);

    public Task<long> AppendAsync(RedisKey key, RedisValue value, CancellationToken cancellationToken = default) =>
        Await(_db.StringAppendAsync(key, value), cancellationToken);

    public Task<long> StrLenAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.StringLengthAsync(key), cancellationToken);

    public Task<RedisValue> GetRangeAsync(RedisKey key, long start, long end, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetRangeAsync(key, start, end), cancellationToken);

    public async Task<long> SetRangeAsync(RedisKey key, long offset, RedisValue value, CancellationToken cancellationToken = default)
    {
        var length = await Await(_db.StringSetRangeAsync(key, offset, value), cancellationToken).ConfigureAwait(false);
        return (long)length;
    }

    public Task<bool> SetBitAsync(RedisKey key, long offset, bool bit, CancellationToken cancellationToken = default) =>
        Await(_db.StringSetBitAsync(key, offset, bit), cancellationToken);

    public Task<bool> GetBitAsync(RedisKey key, long offset, CancellationToken cancellationToken = default) =>
        Await(_db.StringGetBitAsync(key, offset), cancellationToken);

    public Task<long> BitCountAsync(RedisKey key, long start = 0, long end = -1, CancellationToken cancellationToken = default) =>
        Await(_db.StringBitCountAsync(key, start, end), cancellationToken);

    public Task<long> BitPosAsync(RedisKey key, bool bit, long start = 0, long end = -1, CancellationToken cancellationToken = default) =>
        Await(_db.StringBitPositionAsync(key, bit, start, end), cancellationToken);

    public Task<long> BitOpAsync(
        Bitwise operation,
        RedisKey destination,
        RedisKey[] keys,
        CancellationToken cancellationToken = default) =>
        Await(_db.StringBitOperationAsync(operation, destination, keys), cancellationToken);

    public Task<RedisResult> BitFieldAsync(
        RedisKey key,
        IReadOnlyList<object> arguments,
        CancellationToken cancellationToken = default)
    {
        var args = new List<object>(arguments.Count + 1) { key };
        args.AddRange(arguments);
        return Await(_db.ExecuteAsync("BITFIELD", args), cancellationToken);
    }

    public Task<RedisResult> BitFieldReadOnlyAsync(
        RedisKey key,
        IReadOnlyList<object> arguments,
        CancellationToken cancellationToken = default)
    {
        var args = new List<object>(arguments.Count + 1) { key };
        args.AddRange(arguments);
        return Await(_db.ExecuteAsync("BITFIELD_RO", args), cancellationToken);
    }

    public Task<bool> KeyExpireAsync(RedisKey key, TimeSpan expiry, CancellationToken cancellationToken = default) =>
        Await(_db.KeyExpireAsync(key, expiry), cancellationToken);

    public Task<TimeSpan?> KeyTimeToLiveAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.KeyTimeToLiveAsync(key), cancellationToken);

    public Task<bool> KeyDeleteAsync(RedisKey key, CancellationToken cancellationToken = default) =>
        Await(_db.KeyDeleteAsync(key), cancellationToken);

    private static async Task<T> Await<T>(Task<T> task, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await task.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
