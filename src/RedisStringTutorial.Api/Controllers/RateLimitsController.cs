using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Models;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api")]
[Tags("Counters (INCR / INCRBYFLOAT)")]
public sealed class RateLimitsController : ControllerBase
{
    private readonly IRateLimitService _rateLimits;
    private readonly IRedisStringCommands _redis;

    public RateLimitsController(IRateLimitService rateLimits, IRedisStringCommands redis)
    {
        _rateLimits = rateLimits;
        _redis = redis;
    }

    /// <summary>INCR + EXPIRE fixed-window limiter. First increment also sets the window TTL.</summary>
    [HttpPost("rate-limits/{clientId}")]
    public async Task<ActionResult<RateLimitDecision>> Hit(
        string clientId,
        [FromQuery] int limit = 10,
        [FromQuery] int windowSeconds = 60,
        CancellationToken cancellationToken = default)
    {
        var decision = await _rateLimits
            .HitAsync(clientId, limit, TimeSpan.FromSeconds(windowSeconds), cancellationToken)
            .ConfigureAwait(false);
        return decision.Allowed ? Ok(decision) : StatusCode(StatusCodes.Status429TooManyRequests, decision);
    }

    /// <summary>INCR as a process-wide unique ID generator (order numbers, short codes).</summary>
    [HttpPost("ids/{entity}")]
    public async Task<ActionResult<long>> NextId(string entity, CancellationToken cancellationToken) =>
        Ok(await _rateLimits.NextIdAsync(entity, cancellationToken).ConfigureAwait(false));

    /// <summary>INCRBYFLOAT for fractional counters such as wallet holds or score deltas.</summary>
    [HttpPost("balances/{accountId}")]
    public async Task<ActionResult<double>> AdjustBalance(
        string accountId,
        [FromQuery] double delta,
        CancellationToken cancellationToken)
    {
        var value = await _redis.IncrementByFloatAsync($"tutorial:balance:{accountId}", delta, cancellationToken).ConfigureAwait(false);
        return Ok(value);
    }
}
