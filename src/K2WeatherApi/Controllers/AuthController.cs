using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using K2WeatherApi.Auth;
using K2WeatherApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace K2WeatherApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AuthOptions _options;

    public AuthController(IOptions<AuthOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>
    /// Issues a JWT bearer token using client credentials.
    /// Use this when K2 (or another client) needs a short-lived token instead of the static API key.
    /// </summary>
    [HttpPost("token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<TokenResponse> CreateToken([FromBody] TokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(_options.ClientId) ||
            string.IsNullOrWhiteSpace(_options.ClientSecret) ||
            !string.Equals(request.ClientId, _options.ClientId, StringComparison.Ordinal) ||
            !string.Equals(request.ClientSecret, _options.ClientSecret, StringComparison.Ordinal))
        {
            return Unauthorized(new { message = "Invalid client credentials." });
        }

        var expires = DateTime.UtcNow.AddMinutes(_options.TokenExpirationMinutes);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, request.ClientId),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.Name, request.ClientId)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.JwtSecret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: _options.JwtIssuer,
            audience: _options.JwtAudience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(token);

        return Ok(new TokenResponse
        {
            AccessToken = accessToken,
            TokenType = "Bearer",
            ExpiresIn = _options.TokenExpirationMinutes * 60
        });
    }
}
