using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Infrastructure.Redis;

public sealed class RedisHealthCheck : IHealthCheck
{
    private readonly RedisConnection _connection;

    public RedisHealthCheck(RedisConnection connection)
    {
        _connection = connection;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var pong = await _connection.GetDatabase()
                .PingAsync()
                .WaitAsync(cancellationToken)
                .ConfigureAwait(false);

            return HealthCheckResult.Healthy($"PONG in {pong.TotalMilliseconds:F1} ms");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis PING failed.", ex);
        }
    }
}
