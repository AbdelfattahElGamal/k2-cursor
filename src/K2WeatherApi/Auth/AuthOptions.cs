namespace K2WeatherApi.Auth;

public class AuthOptions
{
    public const string SectionName = "Authentication";

    /// <summary>
    /// Static API key accepted as: Authorization: Bearer {ApiKey}
    /// Preferred for simple K2 REST broker configurations.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>JWT signing secret (min 32 characters).</summary>
    public string JwtSecret { get; set; } = string.Empty;

    public string JwtIssuer { get; set; } = "K2WeatherApi";
    public string JwtAudience { get; set; } = "K2";
    public int TokenExpirationMinutes { get; set; } = 60;

    /// <summary>Client credentials used by POST /api/auth/token.</summary>
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
}
