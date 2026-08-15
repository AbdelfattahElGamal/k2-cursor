using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Models;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/config/payment/timeout")]
[Tags("Config (SET / SETNX / GET)")]
public sealed class ConfigController : ControllerBase
{
    private readonly IFeatureConfigService _config;

    public ConfigController(IFeatureConfigService config)
    {
        _config = config;
    }

    [HttpGet]
    public Task<PaymentConfig> Get(CancellationToken cancellationToken) =>
        _config.GetPaymentTimeoutAsync(cancellationToken);

    [HttpPut]
    public async Task<IActionResult> Set([FromQuery] int timeoutSeconds, [FromQuery] int? ttlSeconds, CancellationToken cancellationToken)
    {
        var ttl = ttlSeconds is > 0 ? TimeSpan.FromSeconds(ttlSeconds.Value) : (TimeSpan?)null;
        await _config.SetPaymentTimeoutAsync(timeoutSeconds, ttl, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>SETNX — every instance can call this on startup; only the first write wins.</summary>
    [HttpPost("bootstrap")]
    public async Task<IActionResult> Bootstrap([FromQuery] int timeoutSeconds = 30, CancellationToken cancellationToken = default)
    {
        var created = await _config.BootstrapPaymentTimeoutAsync(timeoutSeconds, cancellationToken).ConfigureAwait(false);
        return created ? Ok(new { created = true, timeoutSeconds }) : Ok(new { created = false });
    }
}
