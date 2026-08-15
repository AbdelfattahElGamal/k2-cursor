namespace RedisStringTutorial.Api.Models;

/// <summary>
/// Simple operational config stored as a STRING number at <c>config:payment:timeout</c>.
/// </summary>
public sealed record PaymentConfig(int TimeoutSeconds, TimeSpan? TimeToLive);
