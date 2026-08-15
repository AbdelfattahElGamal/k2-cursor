using StackExchange.Redis;

namespace RedisStringTutorial.Api.Infrastructure.Redis;

/// <summary>
/// Canonical STRING key names used throughout the tutorial.
/// Prefer <c>entity:id:field</c> so related keys sort together in Redis Insight / redis-cli SCAN.
/// </summary>
public sealed class RedisKeys
{
    private readonly string _prefix;

    public RedisKeys(string prefix)
    {
        _prefix = string.IsNullOrWhiteSpace(prefix) ? string.Empty : prefix;
    }

    public RedisKey UserName(long userId) => Prefixed($"user:{userId}:name");

    public RedisKey UserEmail(long userId) => Prefixed($"user:{userId}:email");

    public RedisKey ProductStock(long productId) => Prefixed($"product:{productId}:stock");

    public RedisKey PaymentTimeout() => Prefixed("config:payment:timeout");

    public RedisKey Session(string sessionId) => Prefixed($"session:{sessionId}");

    public RedisKey CustomerCache(long customerId) => Prefixed($"cache:customer:{customerId}");

    public RedisKey RateLimit(string clientId, string windowId) =>
        Prefixed($"ratelimit:{clientId}:{windowId}");

    public RedisKey DailyActiveUsers(DateOnly date) =>
        Prefixed($"analytics:dau:{date:yyyyMMdd}");

    public RedisKey Metrics(string name) => Prefixed($"metrics:{name}");

    public RedisKey Idempotency(string key) => Prefixed($"idempotency:{key}");

    public RedisKey NextId(string entity) => Prefixed($"id:{entity}");

    private RedisKey Prefixed(string key) => _prefix + key;
}
