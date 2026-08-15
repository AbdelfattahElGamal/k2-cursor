using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/products/{productId:long}/stock")]
[Tags("Inventory (INCR / INCRBY / DECR / DECRBY)")]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryService _inventory;

    public InventoryController(IInventoryService inventory)
    {
        _inventory = inventory;
    }

    [HttpGet]
    public async Task<ActionResult<long>> Get(long productId, CancellationToken cancellationToken) =>
        Ok(await _inventory.GetStockAsync(productId, cancellationToken).ConfigureAwait(false));

    /// <summary>SET the integer stock counter. Prefer this for seeding, not for concurrent mutations.</summary>
    [HttpPut]
    public async Task<ActionResult<long>> Seed(long productId, [FromQuery] long units, CancellationToken cancellationToken) =>
        Ok(await _inventory.SeedStockAsync(productId, units, cancellationToken).ConfigureAwait(false));

    /// <summary>DECRBY — atomic reservation. Never GET stock then SET stock-1 under concurrency.</summary>
    [HttpPost("reserve")]
    public async Task<IActionResult> Reserve(long productId, [FromQuery] long units = 1, CancellationToken cancellationToken = default)
    {
        try
        {
            var remaining = await _inventory.ReserveAsync(productId, units, cancellationToken).ConfigureAwait(false);
            return Ok(new { productId, remaining });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }

    /// <summary>INCRBY — return units after a cancelled checkout.</summary>
    [HttpPost("release")]
    public async Task<ActionResult<object>> Release(
        long productId,
        [FromQuery] long units = 1,
        CancellationToken cancellationToken = default)
    {
        var remaining = await _inventory.ReleaseAsync(productId, units, cancellationToken).ConfigureAwait(false);
        return Ok(new { productId, remaining });
    }
}
