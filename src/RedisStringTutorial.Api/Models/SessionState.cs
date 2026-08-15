namespace RedisStringTutorial.Api.Models;

/// <summary>
/// Opaque session document stored as JSON at <c>session:{id}</c> with a sliding TTL.
/// </summary>
public sealed record SessionState(
    string SessionId,
    long UserId,
    string Role,
    DateTimeOffset IssuedAt,
    IReadOnlyDictionary<string, string> Claims);
