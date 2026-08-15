using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Models;

namespace RedisStringTutorial.Api.Services;

public interface IFeatureConfigService
{
    Task<bool> BootstrapPaymentTimeoutAsync(int timeoutSeconds, CancellationToken cancellationToken = default);

    Task<PaymentConfig> GetPaymentTimeoutAsync(CancellationToken cancellationToken = default);

    Task SetPaymentTimeoutAsync(int timeoutSeconds, TimeSpan? ttl = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// Hot operational knobs. A STRING number is cheaper than a HASH when there is one value
/// and SET NX lets every instance race to seed a default exactly once.
/// </summary>
public sealed class FeatureConfigService : IFeatureConfigService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public FeatureConfigService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public Task<bool> BootstrapPaymentTimeoutAsync(int timeoutSeconds, CancellationToken cancellationToken = default) =>
        _redis.SetIfNotExistsAsync(_keys.PaymentTimeout(), timeoutSeconds, cancellationToken: cancellationToken);

    public async Task<PaymentConfig> GetPaymentTimeoutAsync(CancellationToken cancellationToken = default)
    {
        var key = _keys.PaymentTimeout();
        var value = await _redis.GetAsync(key, cancellationToken).ConfigureAwait(false);
        var ttl = await _redis.KeyTimeToLiveAsync(key, cancellationToken).ConfigureAwait(false);
        var seconds = value.IsNull ? 30 : (int)value;
        return new PaymentConfig(seconds, ttl);
    }

    public Task SetPaymentTimeoutAsync(int timeoutSeconds, TimeSpan? ttl = null, CancellationToken cancellationToken = default) =>
        _redis.SetAsync(_keys.PaymentTimeout(), timeoutSeconds, ttl, cancellationToken: cancellationToken);
}
