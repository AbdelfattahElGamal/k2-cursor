using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Models;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/sessions")]
[Tags("Sessions (SET NX / GETEX / GETSET)")]
public sealed class SessionsController : ControllerBase
{
    private readonly ISessionService _sessions;

    public SessionsController(ISessionService sessions)
    {
        _sessions = sessions;
    }

    /// <summary>SET a session JSON blob with an idle TTL.</summary>
    [HttpPut("{sessionId}")]
    public async Task<IActionResult> Create(
        string sessionId,
        [FromBody] SessionState body,
        [FromQuery] int idleSeconds = 1800,
        CancellationToken cancellationToken = default)
    {
        var session = body with { SessionId = sessionId, IssuedAt = DateTimeOffset.UtcNow };
        await _sessions.CreateAsync(session, TimeSpan.FromSeconds(idleSeconds), cancellationToken).ConfigureAwait(false);
        return Ok(session);
    }

    /// <summary>SET NX — create only if the session id is unused. Use to prevent two logins claiming the same id.</summary>
    [HttpPost("{sessionId}/exclusive")]
    public async Task<IActionResult> CreateExclusive(
        string sessionId,
        [FromBody] SessionState body,
        [FromQuery] int idleSeconds = 1800,
        CancellationToken cancellationToken = default)
    {
        var session = body with { SessionId = sessionId, IssuedAt = DateTimeOffset.UtcNow };
        var created = await _sessions
            .TryCreateExclusiveAsync(session, TimeSpan.FromSeconds(idleSeconds), cancellationToken)
            .ConfigureAwait(false);
        return created ? Ok(session) : Conflict(new { message = "Session id already exists." });
    }

    /// <summary>GETEX sliding expiration. This is the correct way to implement idle timeouts.</summary>
    [HttpGet("{sessionId}")]
    public async Task<ActionResult<SessionState>> Touch(
        string sessionId,
        [FromQuery] int idleSeconds = 1800,
        CancellationToken cancellationToken = default)
    {
        var session = await _sessions
            .TouchAsync(sessionId, TimeSpan.FromSeconds(idleSeconds), cancellationToken)
            .ConfigureAwait(false);
        return session is null ? NotFound() : Ok(session);
    }

    /// <summary>GETSET — atomically replace the session and return the previous document (token rotation).</summary>
    [HttpPost("{sessionId}/rotate")]
    public async Task<IActionResult> Rotate(
        string sessionId,
        [FromBody] SessionState replacement,
        [FromQuery] int idleSeconds = 1800,
        CancellationToken cancellationToken = default)
    {
        var next = replacement with { SessionId = sessionId, IssuedAt = DateTimeOffset.UtcNow };
        var previous = await _sessions
            .RotateAsync(sessionId, next, TimeSpan.FromSeconds(idleSeconds), cancellationToken)
            .ConfigureAwait(false);
        return Ok(new { previous, current = next });
    }
}
