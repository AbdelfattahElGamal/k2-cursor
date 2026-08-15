using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

/// <summary>
/// Production-oriented wrapper around every important Redis STRING command.
/// Each method maps 1:1 to a Redis command so the tutorial and the API stay aligned.
/// </summary>
public interface IRedisStringCommands
{
    Task<bool> SetAsync(
        RedisKey key,
        RedisValue value,
        TimeSpan? expiry = null,
        When when = When.Always,
        CancellationToken cancellationToken = default);

    Task<RedisValue> GetAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<RedisValue> GetDeleteAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<RedisValue> GetExAsync(RedisKey key, TimeSpan expiry, CancellationToken cancellationToken = default);

    Task<RedisValue> GetSetAsync(RedisKey key, RedisValue value, CancellationToken cancellationToken = default);

    Task<bool> SetIfNotExistsAsync(
        RedisKey key,
        RedisValue value,
        TimeSpan? expiry = null,
        CancellationToken cancellationToken = default);

    Task<RedisValue[]> MultiGetAsync(RedisKey[] keys, CancellationToken cancellationToken = default);

    Task MultiSetAsync(
        IReadOnlyList<KeyValuePair<RedisKey, RedisValue>> pairs,
        CancellationToken cancellationToken = default);

    Task<bool> MultiSetIfNotExistsAsync(
        IReadOnlyList<KeyValuePair<RedisKey, RedisValue>> pairs,
        CancellationToken cancellationToken = default);

    Task<long> IncrementAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<long> IncrementByAsync(RedisKey key, long value, CancellationToken cancellationToken = default);

    Task<double> IncrementByFloatAsync(RedisKey key, double value, CancellationToken cancellationToken = default);

    Task<long> DecrementAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<long> DecrementByAsync(RedisKey key, long value, CancellationToken cancellationToken = default);

    Task<long> AppendAsync(RedisKey key, RedisValue value, CancellationToken cancellationToken = default);

    Task<long> StrLenAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<RedisValue> GetRangeAsync(RedisKey key, long start, long end, CancellationToken cancellationToken = default);

    Task<long> SetRangeAsync(RedisKey key, long offset, RedisValue value, CancellationToken cancellationToken = default);

    Task<bool> SetBitAsync(RedisKey key, long offset, bool bit, CancellationToken cancellationToken = default);

    Task<bool> GetBitAsync(RedisKey key, long offset, CancellationToken cancellationToken = default);

    Task<long> BitCountAsync(RedisKey key, long start = 0, long end = -1, CancellationToken cancellationToken = default);

    Task<long> BitPosAsync(RedisKey key, bool bit, long start = 0, long end = -1, CancellationToken cancellationToken = default);

    Task<long> BitOpAsync(
        Bitwise operation,
        RedisKey destination,
        RedisKey[] keys,
        CancellationToken cancellationToken = default);

    Task<RedisResult> BitFieldAsync(RedisKey key, IReadOnlyList<object> arguments, CancellationToken cancellationToken = default);

    Task<RedisResult> BitFieldReadOnlyAsync(RedisKey key, IReadOnlyList<object> arguments, CancellationToken cancellationToken = default);

    Task<bool> KeyExpireAsync(RedisKey key, TimeSpan expiry, CancellationToken cancellationToken = default);

    Task<TimeSpan?> KeyTimeToLiveAsync(RedisKey key, CancellationToken cancellationToken = default);

    Task<bool> KeyDeleteAsync(RedisKey key, CancellationToken cancellationToken = default);
}
