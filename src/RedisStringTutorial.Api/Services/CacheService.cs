using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Models;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

public interface ICacheService
{
    Task SetCustomerAsync(CustomerSnapshot customer, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<CustomerSnapshot?> GetCustomerAsync(long customerId, CancellationToken cancellationToken = default);

    Task<CustomerSnapshot?> GetCustomerAndRefreshTtlAsync(long customerId, TimeSpan ttl, CancellationToken cancellationToken = default);

    Task<CustomerSnapshot?> TakeCustomerAsync(long customerId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Cache-aside pattern using a JSON STRING. Use STRING here because the API always
/// reads or writes the whole customer projection — never a single nested field.
/// </summary>
public sealed class CacheService : ICacheService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public CacheService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public Task SetCustomerAsync(CustomerSnapshot customer, TimeSpan ttl, CancellationToken cancellationToken = default) =>
        _redis.SetAsync(_keys.CustomerCache(customer.Id), JsonRedisSerializer.Serialize(customer), ttl, cancellationToken: cancellationToken);

    public async Task<CustomerSnapshot?> GetCustomerAsync(long customerId, CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetAsync(_keys.CustomerCache(customerId), cancellationToken).ConfigureAwait(false);
        return Parse(value);
    }

    public async Task<CustomerSnapshot?> GetCustomerAndRefreshTtlAsync(
        long customerId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetExAsync(_keys.CustomerCache(customerId), ttl, cancellationToken).ConfigureAwait(false);
        return Parse(value);
    }

    public async Task<CustomerSnapshot?> TakeCustomerAsync(long customerId, CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetDeleteAsync(_keys.CustomerCache(customerId), cancellationToken).ConfigureAwait(false);
        return Parse(value);
    }

    private static CustomerSnapshot? Parse(RedisValue value) =>
        value.IsNullOrEmpty ? null : JsonRedisSerializer.Deserialize<CustomerSnapshot>(value!);
}
