namespace K2WeatherApi.Auth;

public class AuthOptions
{
    public const string SectionName = "Authentication";

    public KeycloakOptions Keycloak { get; set; } = new();
}

/// <summary>
/// Keycloak OpenID Connect settings used to validate access tokens issued to K2.
/// </summary>
public class KeycloakOptions
{
    /// <summary>
    /// Realm authority, e.g. https://keycloak.contoso.com/realms/k2
    /// </summary>
    public string Authority { get; set; } = string.Empty;

    /// <summary>
    /// Expected JWT audience (Keycloak client id of this API, or a custom audience mapper value).
    /// </summary>
    public string Audience { get; set; } = "k2-weather-api";

    /// <summary>
    /// Keycloak confidential client used by K2 to obtain tokens (client credentials).
    /// Documented for K2 configuration; the API validates tokens, it does not mint them.
    /// </summary>
    public string K2ClientId { get; set; } = "k2-rest-client";

    /// <summary>
    /// Optional explicit metadata URL. Defaults to {Authority}/.well-known/openid-configuration
    /// </summary>
    public string? MetadataAddress { get; set; }

    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>
    /// When true (Development only), accept locally signed JWTs that mimic Keycloak claims
    /// so the API can be smoke-tested without a live Keycloak. Never enable in production.
    /// </summary>
    public bool AllowDevelopmentSigningKey { get; set; }

    /// <summary>
    /// Symmetric key used only when AllowDevelopmentSigningKey is true (min 32 chars).
    /// </summary>
    public string DevelopmentSigningKey { get; set; } = string.Empty;

    /// <summary>
    /// Issuer claim used for development tokens (should look like a Keycloak realm issuer).
    /// </summary>
    public string DevelopmentIssuer { get; set; } = "http://localhost:8080/realms/k2";
}
