using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Services;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/lab/strings")]
[Tags("STRING lab (all commands)")]
public sealed class StringsLabController : ControllerBase
{
    private readonly StringLabService _lab;
    private readonly IRedisStringCommands _redis;

    public StringsLabController(StringLabService lab, IRedisStringCommands redis)
    {
        _lab = lab;
        _redis = redis;
    }

    /// <summary>SET text, integer, float, JSON, or base64 binary. Optional TTL and SET NX.</summary>
    [HttpPut]
    public async Task<IActionResult> Set([FromBody] StringLabWriteRequest request, CancellationToken cancellationToken)
    {
        var written = await _lab.WriteAsync(request, cancellationToken).ConfigureAwait(false);
        return written ? Ok(new { written = true }) : Conflict(new { written = false, reason = "SET NX rejected an existing key." });
    }

    /// <summary>GET plus STRLEN and TTL. Demonstrates how RedisValue is interpreted in .NET.</summary>
    [HttpGet("{key}")]
    public Task<StringLabReadResult> Get(string key, CancellationToken cancellationToken) =>
        _lab.ReadAsync(key, cancellationToken);

    [HttpPost("{key}/append")]
    public async Task<ActionResult<long>> Append(string key, [FromBody] string value, CancellationToken cancellationToken) =>
        Ok(await _lab.AppendAsync(key, value, cancellationToken).ConfigureAwait(false));

    [HttpGet("{key}/range")]
    public async Task<ActionResult<string?>> GetRange(
        string key,
        [FromQuery] long start,
        [FromQuery] long end,
        CancellationToken cancellationToken)
    {
        var slice = await _lab.GetRangeAsync(key, start, end, cancellationToken).ConfigureAwait(false);
        return Ok((string?)slice);
    }

    [HttpPost("{key}/range")]
    public async Task<ActionResult<long>> SetRange(
        string key,
        [FromQuery] long offset,
        [FromBody] string value,
        CancellationToken cancellationToken) =>
        Ok(await _lab.SetRangeAsync(key, offset, value, cancellationToken).ConfigureAwait(false));

    [HttpPost("{key}/getdel")]
    public async Task<ActionResult<string?>> GetDelete(string key, CancellationToken cancellationToken)
    {
        var value = await _lab.GetDeleteAsync(key, cancellationToken).ConfigureAwait(false);
        return value.IsNull ? NotFound() : Ok((string?)value);
    }

    [HttpPost("{key}/getex")]
    public async Task<ActionResult<string?>> GetEx(string key, [FromQuery] int ttlSeconds, CancellationToken cancellationToken)
    {
        var value = await _lab.GetExAsync(key, TimeSpan.FromSeconds(ttlSeconds), cancellationToken).ConfigureAwait(false);
        return value.IsNull ? NotFound() : Ok((string?)value);
    }

    [HttpPost("{key}/getset")]
    public async Task<ActionResult<string?>> GetSet(string key, [FromBody] string value, CancellationToken cancellationToken)
    {
        var previous = await _lab.GetSetAsync(key, value, cancellationToken).ConfigureAwait(false);
        return Ok((string?)previous);
    }

    /// <summary>Raw BITFIELD via RedisResult — useful when StackExchange.Redis has no typed helper.</summary>
    [HttpPost("{key}/bitfield")]
    public async Task<ActionResult<object>> BitField(
        string key,
        [FromBody] string[] arguments,
        CancellationToken cancellationToken)
    {
        var result = await _redis.BitFieldAsync(key, arguments, cancellationToken).ConfigureAwait(false);
        return Ok(Format(result));
    }

    private static object? Format(RedisResult result)
    {
        if (result.IsNull)
        {
            return null;
        }

        return result.Resp2Type switch
        {
            ResultType.Array => ((RedisResult[])result!).Select(Format).ToArray(),
            ResultType.Integer => (long)result,
            ResultType.SimpleString or ResultType.BulkString => (string?)result,
            _ => result.ToString()
        };
    }
}
