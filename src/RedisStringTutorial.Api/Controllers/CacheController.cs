using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Models;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/cache/customers")]
[Tags("Cache (SET / GET / GETEX / GETDEL)")]
public sealed class CacheController : ControllerBase
{
    private readonly ICacheService _cache;

    public CacheController(ICacheService cache)
    {
        _cache = cache;
    }

    /// <summary>SET a JSON customer projection with a TTL. Use when the API always reads the whole object.</summary>
    [HttpPut("{customerId:long}")]
    public async Task<IActionResult> Set(
        long customerId,
        [FromBody] CustomerSnapshot body,
        [FromQuery] int ttlSeconds = 300,
        CancellationToken cancellationToken = default)
    {
        var snapshot = body with { Id = customerId, CachedAt = DateTimeOffset.UtcNow };
        await _cache.SetCustomerAsync(snapshot, TimeSpan.FromSeconds(ttlSeconds), cancellationToken).ConfigureAwait(false);
        return Ok(snapshot);
    }

    /// <summary>GET the cached customer. Returns 404 when the key is missing or expired.</summary>
    [HttpGet("{customerId:long}")]
    public async Task<ActionResult<CustomerSnapshot>> Get(long customerId, CancellationToken cancellationToken)
    {
        var customer = await _cache.GetCustomerAsync(customerId, cancellationToken).ConfigureAwait(false);
        return customer is null ? NotFound() : Ok(customer);
    }

    /// <summary>GETEX — read and atomically refresh TTL. Use for hot cache entries you want to keep alive.</summary>
    [HttpGet("{customerId:long}/touch")]
    public async Task<ActionResult<CustomerSnapshot>> Touch(
        long customerId,
        [FromQuery] int ttlSeconds = 300,
        CancellationToken cancellationToken = default)
    {
        var customer = await _cache
            .GetCustomerAndRefreshTtlAsync(customerId, TimeSpan.FromSeconds(ttlSeconds), cancellationToken)
            .ConfigureAwait(false);
        return customer is null ? NotFound() : Ok(customer);
    }

    /// <summary>GETDEL — read-and-delete. Use for one-shot cache busts or consume-once payloads.</summary>
    [HttpDelete("{customerId:long}")]
    public async Task<ActionResult<CustomerSnapshot>> Take(long customerId, CancellationToken cancellationToken)
    {
        var customer = await _cache.TakeCustomerAsync(customerId, cancellationToken).ConfigureAwait(false);
        return customer is null ? NotFound() : Ok(customer);
    }
}
