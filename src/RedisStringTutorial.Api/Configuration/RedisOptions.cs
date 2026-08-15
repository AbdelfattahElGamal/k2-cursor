namespace RedisStringTutorial.Api.Configuration;

/// <summary>
/// Connection settings for the shared <see cref="StackExchange.Redis.ConnectionMultiplexer"/>.
/// Register once and reuse for the lifetime of the process — never create a multiplexer per request.
/// </summary>
public sealed class RedisOptions
{
    public const string SectionName = "Redis";

    /// <summary>
    /// StackExchange.Redis configuration string, e.g. <c>localhost:6379,abortConnect=false</c>.
    /// </summary>
    public string ConnectionString { get; set; } = "localhost:6379";

    /// <summary>
    /// Logical Redis database index (0–15 on a default Redis server).
    /// </summary>
    public int Database { get; set; }

    /// <summary>
    /// Optional key prefix so tutorial keys never collide with other apps on a shared Redis.
    /// </summary>
    public string KeyPrefix { get; set; } = "tutorial:";
}
