using Microsoft.Extensions.Options;
using RedisStringTutorial.Api.Configuration;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Infrastructure.Redis;

/// <summary>
/// Owns the process-wide <see cref="ConnectionMultiplexer"/>.
/// The multiplexer is the connection pool: it multiplexes thousands of outstanding
/// commands over a small number of TCP sockets. Create it once, share it everywhere.
/// </summary>
public sealed class RedisConnection : IDisposable, IAsyncDisposable
{
    private readonly ConnectionMultiplexer _multiplexer;
    private readonly int _database;
    private readonly ILogger<RedisConnection> _logger;

    public RedisConnection(IOptions<RedisOptions> options, ILogger<RedisConnection> logger)
    {
        _logger = logger;
        var settings = options.Value;
        _database = settings.Database;

        var config = ConfigurationOptions.Parse(settings.ConnectionString);
        config.AbortOnConnectFail = false;
        config.ConnectRetry = 3;
        config.ConnectTimeout = 5_000;
        config.AsyncTimeout = 5_000;
        config.KeepAlive = 60;
        config.ReconnectRetryPolicy = new ExponentialRetry(5000);

        _multiplexer = ConnectionMultiplexer.Connect(config);
        _multiplexer.ConnectionFailed += OnConnectionFailed;
        _multiplexer.ConnectionRestored += OnConnectionRestored;
        _multiplexer.ErrorMessage += OnErrorMessage;

        logger.LogInformation(
            "Redis multiplexer connected. Endpoints: {Endpoints}. Database: {Database}.",
            string.Join(", ", _multiplexer.GetEndPoints().Select(e => e.ToString())),
            _database);
    }

    /// <summary>
    /// The shared multiplexer. Inject this when you need servers, subscribers, or profiling.
    /// </summary>
    public IConnectionMultiplexer Multiplexer => _multiplexer;

    /// <summary>
    /// <see cref="IDatabase"/> is a cheap, stateless handle — not a leased connection.
    /// Calling <c>GetDatabase()</c> per operation is fine; caching the handle is also fine.
    /// </summary>
    public IDatabase GetDatabase() => _multiplexer.GetDatabase(_database);

    public void Dispose()
    {
        Detach();
        _multiplexer.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        Detach();
        await _multiplexer.DisposeAsync().ConfigureAwait(false);
    }

    private void Detach()
    {
        _multiplexer.ConnectionFailed -= OnConnectionFailed;
        _multiplexer.ConnectionRestored -= OnConnectionRestored;
        _multiplexer.ErrorMessage -= OnErrorMessage;
    }

    private void OnConnectionFailed(object? sender, ConnectionFailedEventArgs e) =>
        _logger.LogWarning(e.Exception, "Redis connection failed ({FailureType}) at {EndPoint}.", e.FailureType, e.EndPoint);

    private void OnConnectionRestored(object? sender, ConnectionFailedEventArgs e) =>
        _logger.LogInformation("Redis connection restored at {EndPoint}.", e.EndPoint);

    private void OnErrorMessage(object? sender, RedisErrorEventArgs e) =>
        _logger.LogWarning("Redis server error from {EndPoint}: {Message}", e.EndPoint, e.Message);
}
