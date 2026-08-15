using RedisStringTutorial.Api.Infrastructure.Redis;

namespace RedisStringTutorial.Api.Services;

public interface IInventoryService
{
    Task<long> SeedStockAsync(long productId, long units, CancellationToken cancellationToken = default);

    Task<long> ReserveAsync(long productId, long units, CancellationToken cancellationToken = default);

    Task<long> ReleaseAsync(long productId, long units, CancellationToken cancellationToken = default);

    Task<long> GetStockAsync(long productId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Inventory counter. INCR/DECR are atomic and O(1) — the correct primitive for
/// <c>product:{id}:stock</c> under concurrent checkouts. A GET + SET pair is a race.
/// </summary>
public sealed class InventoryService : IInventoryService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public InventoryService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public async Task<long> SeedStockAsync(long productId, long units, CancellationToken cancellationToken = default)
    {
        await _redis.SetAsync(_keys.ProductStock(productId), units, cancellationToken: cancellationToken).ConfigureAwait(false);
        return units;
    }

    public async Task<long> ReserveAsync(long productId, long units, CancellationToken cancellationToken = default)
    {
        if (units <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(units), "Reservation must be positive.");
        }

        var remaining = await _redis.DecrementByAsync(_keys.ProductStock(productId), units, cancellationToken).ConfigureAwait(false);
        if (remaining >= 0)
        {
            return remaining;
        }

        // Compensate the oversell. A Lua script (DECR + guard) is stricter; this keeps the tutorial on STRING commands.
        await _redis.IncrementByAsync(_keys.ProductStock(productId), units, cancellationToken).ConfigureAwait(false);
        throw new InvalidOperationException($"Insufficient stock for product {productId}.");
    }

    public Task<long> ReleaseAsync(long productId, long units, CancellationToken cancellationToken = default)
    {
        if (units <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(units), "Release must be positive.");
        }

        return _redis.IncrementByAsync(_keys.ProductStock(productId), units, cancellationToken);
    }

    public async Task<long> GetStockAsync(long productId, CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetAsync(_keys.ProductStock(productId), cancellationToken).ConfigureAwait(false);
        return value.IsNull ? 0 : (long)value;
    }
}
