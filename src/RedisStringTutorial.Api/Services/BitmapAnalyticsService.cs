using RedisStringTutorial.Api.Infrastructure.Redis;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

public interface IBitmapAnalyticsService
{
    Task<bool> MarkActiveAsync(DateOnly date, long userId, CancellationToken cancellationToken = default);

    Task<bool> WasActiveAsync(DateOnly date, long userId, CancellationToken cancellationToken = default);

    Task<long> CountActiveAsync(DateOnly date, CancellationToken cancellationToken = default);

    Task<long> FirstActiveUserIdAsync(DateOnly date, CancellationToken cancellationToken = default);

    Task<long> IntersectDaysAsync(DateOnly left, DateOnly right, string destinationName, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<long>> IncrementPackedCountersAsync(
        string metricName,
        long views,
        long clicks,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<long>> ReadPackedCountersAsync(string metricName, CancellationToken cancellationToken = default);
}

/// <summary>
/// STRING-as-bitmap and BITFIELD packed integers.
/// A 1-bit-per-user-id bitmap is far cheaper than a SET of user ids for DAU-style flags.
/// </summary>
public sealed class BitmapAnalyticsService : IBitmapAnalyticsService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public BitmapAnalyticsService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public Task<bool> MarkActiveAsync(DateOnly date, long userId, CancellationToken cancellationToken = default) =>
        _redis.SetBitAsync(_keys.DailyActiveUsers(date), userId, true, cancellationToken);

    public Task<bool> WasActiveAsync(DateOnly date, long userId, CancellationToken cancellationToken = default) =>
        _redis.GetBitAsync(_keys.DailyActiveUsers(date), userId, cancellationToken);

    public Task<long> CountActiveAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        _redis.BitCountAsync(_keys.DailyActiveUsers(date), cancellationToken: cancellationToken);

    public Task<long> FirstActiveUserIdAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        _redis.BitPosAsync(_keys.DailyActiveUsers(date), true, cancellationToken: cancellationToken);

    public Task<long> IntersectDaysAsync(
        DateOnly left,
        DateOnly right,
        string destinationName,
        CancellationToken cancellationToken = default) =>
        _redis.BitOpAsync(
            Bitwise.And,
            _keys.Metrics(destinationName),
            [_keys.DailyActiveUsers(left), _keys.DailyActiveUsers(right)],
            cancellationToken);

    public async Task<IReadOnlyList<long>> IncrementPackedCountersAsync(
        string metricName,
        long views,
        long clicks,
        CancellationToken cancellationToken = default)
    {
        var result = await _redis.BitFieldAsync(
                _keys.Metrics(metricName),
                ["INCRBY", "u32", "#0", views, "INCRBY", "u32", "#1", clicks],
                cancellationToken)
            .ConfigureAwait(false);

        return ReadIntegers(result);
    }

    public async Task<IReadOnlyList<long>> ReadPackedCountersAsync(
        string metricName,
        CancellationToken cancellationToken = default)
    {
        var result = await _redis.BitFieldReadOnlyAsync(
                _keys.Metrics(metricName),
                ["GET", "u32", "#0", "GET", "u32", "#1"],
                cancellationToken)
            .ConfigureAwait(false);

        return ReadIntegers(result);
    }

    private static IReadOnlyList<long> ReadIntegers(RedisResult result)
    {
        if (result.IsNull || result.Resp2Type != ResultType.Array)
        {
            return [];
        }

        return [.. ((RedisResult[])result!).Select(item => item.IsNull ? 0 : (long)item)];
    }
}
