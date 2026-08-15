namespace RedisStringTutorial.Api.Models;

/// <summary>
/// Cached customer projection stored as a single JSON STRING at <c>cache:customer:{id}</c>.
/// </summary>
public sealed record CustomerSnapshot(
    long Id,
    string Name,
    string Email,
    string Tier,
    DateTimeOffset CachedAt);
