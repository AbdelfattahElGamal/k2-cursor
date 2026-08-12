using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using K2WeatherApi.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace K2WeatherApi.Controllers;

/// <summary>
/// Development-only helper that issues Keycloak-shaped JWTs when a live Keycloak is unavailable.
/// Production K2 must obtain tokens from Keycloak's token endpoint — not from this API.
/// </summary>
[ApiController]
[Route("api/dev")]
public class DevAuthController : ControllerBase
{
    private readonly AuthOptions _options;
    private readonly IHostEnvironment _environment;

    public DevAuthController(IOptions<AuthOptions> options, IHostEnvironment environment)
    {
        _options = options.Value;
        _environment = environment;
    }

    /// <summary>
    /// Issues a development JWT that mimics a Keycloak access token (same issuer/audience claims).
    /// Disabled unless Development + AllowDevelopmentSigningKey.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult CreateDevelopmentToken()
    {
        var kc = _options.Keycloak;
        if (!_environment.IsDevelopment() || !kc.AllowDevelopmentSigningKey)
        {
            return NotFound(new
            {
                message = "Development token endpoint is disabled. Obtain tokens from Keycloak.",
                keycloakTokenUrl = $"{kc.Authority.TrimEnd('/')}/protocol/openid-connect/token"
            });
        }

        if (string.IsNullOrWhiteSpace(kc.DevelopmentSigningKey) || kc.DevelopmentSigningKey.Length < 32)
        {
            return BadRequest(new { message = "Authentication:Keycloak:DevelopmentSigningKey must be at least 32 characters." });
        }

        var expires = DateTime.UtcNow.AddHours(1);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, "k2-service-account"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("preferred_username", "service-account-k2-rest-client"),
            new("azp", kc.K2ClientId),
            new("scope", "openid profile k2-weather-api"),
            new("client_id", kc.K2ClientId)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(kc.DevelopmentSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: string.IsNullOrWhiteSpace(kc.Authority) ? kc.DevelopmentIssuer : kc.Authority.TrimEnd('/'),
            audience: kc.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        return Ok(new
        {
            access_token = new JwtSecurityTokenHandler().WriteToken(token),
            token_type = "Bearer",
            expires_in = 3600,
            note = "DEV ONLY — production K2 must call Keycloak /protocol/openid-connect/token"
        });
    }
}
