using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Models;

namespace RedisStringTutorial.Api.Services;

public interface IRateLimitService
{
    Task<RateLimitDecision> HitAsync(string clientId, int limit, TimeSpan window, CancellationToken cancellationToken = default);

    Task<long> NextIdAsync(string entity, CancellationToken cancellationToken = default);
}

/// <summary>
/// Fixed-window rate limiter and ID generator, both built on INCR.
/// Missing keys are treated as 0, so the first INCR both creates and increments.
/// </summary>
public sealed class RateLimitService : IRateLimitService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public RateLimitService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public async Task<RateLimitDecision> HitAsync(
        string clientId,
        int limit,
        TimeSpan window,
        CancellationToken cancellationToken = default)
    {
        var windowId = AlignWindow(DateTimeOffset.UtcNow, window);
        var key = _keys.RateLimit(clientId, windowId);
        var count = await _redis.IncrementAsync(key, cancellationToken).ConfigureAwait(false);

        if (count == 1)
        {
            await _redis.KeyExpireAsync(key, window, cancellationToken).ConfigureAwait(false);
        }

        return new RateLimitDecision(clientId, count, limit, count <= limit, window);
    }

    public Task<long> NextIdAsync(string entity, CancellationToken cancellationToken = default) =>
        _redis.IncrementAsync(_keys.NextId(entity), cancellationToken);

    private static string AlignWindow(DateTimeOffset now, TimeSpan window)
    {
        var ticks = window.Ticks <= 0 ? TimeSpan.FromMinutes(1).Ticks : window.Ticks;
        var aligned = new DateTimeOffset((now.UtcTicks / ticks) * ticks, TimeSpan.Zero);
        return aligned.ToUnixTimeSeconds().ToString();
    }
}
