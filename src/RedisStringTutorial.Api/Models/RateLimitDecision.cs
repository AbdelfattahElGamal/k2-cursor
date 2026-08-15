namespace RedisStringTutorial.Api.Models;

public sealed record RateLimitDecision(
    string ClientId,
    long CurrentCount,
    int Limit,
    bool Allowed,
    TimeSpan Window);
