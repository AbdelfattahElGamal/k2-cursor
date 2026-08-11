using System.IdentityModel.Tokens.Jwt;
using System.Text;
using K2WeatherApi.Auth;
using K2WeatherApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()
    ?? new AuthOptions();
var keycloak = authOptions.Keycloak;

var hasAuthority = !string.IsNullOrWhiteSpace(keycloak.Authority);
var useDevSigning = builder.Environment.IsDevelopment() && keycloak.AllowDevelopmentSigningKey;

if (!hasAuthority && !useDevSigning)
{
    throw new InvalidOperationException(
        "Configure Authentication:Keycloak:Authority (Keycloak realm URL), " +
        "or enable AllowDevelopmentSigningKey for local Development smoke tests.");
}

if (useDevSigning &&
    (string.IsNullOrWhiteSpace(keycloak.DevelopmentSigningKey) || keycloak.DevelopmentSigningKey.Length < 32))
{
    throw new InvalidOperationException(
        "Authentication:Keycloak:DevelopmentSigningKey must be at least 32 characters when AllowDevelopmentSigningKey is true.");
}

builder.Services.AddSingleton<WeatherReportService>();
builder.Services.AddSingleton<WorkflowStatusStore>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "K2 Weather API",
        Version = "v1",
        Description =
            "Complex nested weather JSON for K2 SmartForms (method chaining). " +
            "Validates Bearer JWTs issued by Keycloak. Also accepts workflow status POSTs from K2."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT (Keycloak)",
        In = ParameterLocation.Header,
        Description = "Paste a Keycloak access token (or Development token from POST /api/dev/token)."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;
        options.SaveToken = true;
        options.MapInboundClaims = false;
        options.IncludeErrorDetails = builder.Environment.IsDevelopment();

        if (hasAuthority)
        {
            // Production / integration path: validate JWTs using Keycloak realm metadata + JWKS.
            options.Authority = keycloak.Authority.TrimEnd('/');
            if (!string.IsNullOrWhiteSpace(keycloak.MetadataAddress))
            {
                options.MetadataAddress = keycloak.MetadataAddress;
            }
        }

        options.TokenValidationParameters = CreateTokenValidationParameters(keycloak, hasAuthority, useDevSigning);

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("KeycloakJwt");
                logger.LogWarning(context.Exception, "JWT validation failed");
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapGet("/health", () => Results.Ok(new
{
    status = "Healthy",
    authMode = hasAuthority ? "Keycloak" : "DevelopmentSigningKey",
    authority = hasAuthority ? keycloak.Authority : keycloak.DevelopmentIssuer,
    audience = keycloak.Audience,
    k2ClientId = keycloak.K2ClientId
}));

app.Run();

static TokenValidationParameters CreateTokenValidationParameters(
    KeycloakOptions keycloak,
    bool hasAuthority,
    bool useDevSigning)
{
    var validIssuers = new List<string>();
    if (hasAuthority)
    {
        validIssuers.Add(keycloak.Authority.TrimEnd('/'));
    }

    if (useDevSigning && !string.IsNullOrWhiteSpace(keycloak.DevelopmentIssuer))
    {
        validIssuers.Add(keycloak.DevelopmentIssuer.TrimEnd('/'));
    }

    var parameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuers = validIssuers,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ClockSkew = TimeSpan.FromMinutes(2),
        NameClaimType = "preferred_username",
        RoleClaimType = "roles",
        // Keycloak often sets aud=account and places the client id in azp — custom validator below.
        ValidateAudience = true,
        AudienceValidator = (audiences, securityToken, _) =>
            AudienceIsValid(audiences, securityToken, keycloak)
    };

    if (useDevSigning)
    {
        parameters.IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(keycloak.DevelopmentSigningKey));
    }

    // When Authority is set, the JwtBearer handler also loads Keycloak signing keys via metadata.
    // DevelopmentSigningKey remains available for local Keycloak-shaped tokens during Development.

    return parameters;
}

static bool AudienceIsValid(
    IEnumerable<string>? audiences,
    SecurityToken securityToken,
    KeycloakOptions keycloak)
{
    var audienceList = audiences?.ToList() ?? new List<string>();
    if (audienceList.Contains(keycloak.Audience, StringComparer.Ordinal))
    {
        return true;
    }

    if (securityToken is not JwtSecurityToken jwt)
    {
        return false;
    }

    // Accept tokens minted for the K2 confidential client (azp / client_id).
    var azp = jwt.Claims.FirstOrDefault(c => c.Type is "azp" or "client_id")?.Value;
    if (!string.IsNullOrEmpty(azp) &&
        (string.Equals(azp, keycloak.Audience, StringComparison.Ordinal) ||
         string.Equals(azp, keycloak.K2ClientId, StringComparison.Ordinal)))
    {
        return true;
    }

    return false;
}

public partial class Program;
