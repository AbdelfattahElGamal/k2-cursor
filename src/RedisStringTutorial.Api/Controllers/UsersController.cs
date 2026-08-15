using Microsoft.AspNetCore.Mvc;
using RedisStringTutorial.Api.Models;
using RedisStringTutorial.Api.Services;

namespace RedisStringTutorial.Api.Controllers;

[ApiController]
[Route("api/users")]
[Tags("User fields (MGET / MSET / MSETNX)")]
public sealed class UsersController : ControllerBase
{
    private readonly IUserProfileService _users;

    public UsersController(IUserProfileService users)
    {
        _users = users;
    }

    /// <summary>MGET user:{id}:name and user:{id}:email in one round trip.</summary>
    [HttpGet("{userId:long}")]
    public async Task<ActionResult<UserProfileFields>> Get(long userId, CancellationToken cancellationToken) =>
        Ok(await _users.ReadAsync(userId, cancellationToken).ConfigureAwait(false));

    /// <summary>MSET both profile fields atomically.</summary>
    [HttpPut("{userId:long}")]
    public async Task<IActionResult> Put(long userId, [FromBody] UserProfileFields body, CancellationToken cancellationToken)
    {
        await _users.WriteAsync(body with { UserId = userId }, cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    /// <summary>MSETNX — claim both keys only if neither exists. Use for first-write-wins registration.</summary>
    [HttpPost("{userId:long}/claim")]
    public async Task<IActionResult> Claim(long userId, [FromBody] UserProfileFields body, CancellationToken cancellationToken)
    {
        var claimed = await _users.TryClaimAsync(body with { UserId = userId }, cancellationToken).ConfigureAwait(false);
        return claimed ? Ok(body with { UserId = userId }) : Conflict(new { message = "Profile keys already exist." });
    }
}
