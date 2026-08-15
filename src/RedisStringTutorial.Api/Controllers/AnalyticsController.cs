using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/analytics")]
[Tags("Bitmaps (SETBIT / GETBIT / BITCOUNT / BITPOS / BITOP / BITFIELD)")]
public sealed class AnalyticsController : ControllerBase
{
    private readonly IBitmapAnalyticsService _analytics;

    public AnalyticsController(IBitmapAnalyticsService analytics)
    {
        _analytics = analytics;
    }

    /// <summary>SETBIT userId = 1 on that day's DAU bitmap.</summary>
    [HttpPost("dau/{date}/users/{userId:long}")]
    public async Task<IActionResult> MarkActive(DateOnly date, long userId, CancellationToken cancellationToken)
    {
        var wasAlreadyActive = await _analytics.MarkActiveAsync(date, userId, cancellationToken).ConfigureAwait(false);
        return Ok(new { date, userId, wasAlreadyActive });
    }

    /// <summary>GETBIT — was this user active on that day?</summary>
    [HttpGet("dau/{date}/users/{userId:long}")]
    public async Task<ActionResult<bool>> WasActive(DateOnly date, long userId, CancellationToken cancellationToken) =>
        Ok(await _analytics.WasActiveAsync(date, userId, cancellationToken).ConfigureAwait(false));

    /// <summary>BITCOUNT — unique actives that day. O(N) in the bitmap size, not in user count if ids are dense.</summary>
    [HttpGet("dau/{date}/count")]
    public async Task<ActionResult<long>> Count(DateOnly date, CancellationToken cancellationToken) =>
        Ok(await _analytics.CountActiveAsync(date, cancellationToken).ConfigureAwait(false));

    /// <summary>BITPOS — first user id whose bit is set.</summary>
    [HttpGet("dau/{date}/first")]
    public async Task<ActionResult<long>> First(DateOnly date, CancellationToken cancellationToken) =>
        Ok(await _analytics.FirstActiveUserIdAsync(date, cancellationToken).ConfigureAwait(false));

    /// <summary>BITOP AND — users active on both days. Result is another STRING bitmap.</summary>
    [HttpPost("dau/intersect")]
    public async Task<ActionResult<long>> Intersect(
        [FromQuery] DateOnly left,
        [FromQuery] DateOnly right,
        [FromQuery] string destination = "dau-overlap",
        CancellationToken cancellationToken = default) =>
        Ok(await _analytics.IntersectDaysAsync(left, right, destination, cancellationToken).ConfigureAwait(false));

    /// <summary>BITFIELD INCRBY — two packed unsigned 32-bit counters in one STRING.</summary>
    [HttpPost("metrics/{name}")]
    public async Task<ActionResult<IReadOnlyList<long>>> IncrementMetrics(
        string name,
        [FromQuery] long views = 1,
        [FromQuery] long clicks = 0,
        CancellationToken cancellationToken = default) =>
        Ok(await _analytics.IncrementPackedCountersAsync(name, views, clicks, cancellationToken).ConfigureAwait(false));

    /// <summary>BITFIELD_RO GET — replica-safe read of packed counters.</summary>
    [HttpGet("metrics/{name}")]
    public async Task<ActionResult<IReadOnlyList<long>>> ReadMetrics(string name, CancellationToken cancellationToken) =>
        Ok(await _analytics.ReadPackedCountersAsync(name, cancellationToken).ConfigureAwait(false));
}
