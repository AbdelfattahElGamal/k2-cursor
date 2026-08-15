using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Models;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

public interface ISessionService
{
    Task CreateAsync(SessionState session, TimeSpan idleTimeout, CancellationToken cancellationToken = default);

    Task<SessionState?> TouchAsync(string sessionId, TimeSpan idleTimeout, CancellationToken cancellationToken = default);

    Task<SessionState?> RotateAsync(string sessionId, SessionState replacement, TimeSpan idleTimeout, CancellationToken cancellationToken = default);

    Task<bool> TryCreateExclusiveAsync(SessionState session, TimeSpan idleTimeout, CancellationToken cancellationToken = default);
}

/// <summary>
/// Session store. GETEX gives a sliding TTL in one atomic command — never GET then EXPIRE.
/// SET NX is used when a session id must be unique (login race / stolen-id protection).
/// </summary>
public sealed class SessionService : ISessionService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public SessionService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public Task CreateAsync(SessionState session, TimeSpan idleTimeout, CancellationToken cancellationToken = default) =>
        _redis.SetAsync(_keys.Session(session.SessionId), JsonRedisSerializer.Serialize(session), idleTimeout, cancellationToken: cancellationToken);

    public async Task<SessionState?> TouchAsync(string sessionId, TimeSpan idleTimeout, CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetExAsync(_keys.Session(sessionId), idleTimeout, cancellationToken).ConfigureAwait(false);
        return Parse(value);
    }

    public async Task<SessionState?> RotateAsync(
        string sessionId,
        SessionState replacement,
        TimeSpan idleTimeout,
        CancellationToken cancellationToken = default)
    {
        var previous = await _redis.GetSetAsync(
                _keys.Session(sessionId),
                JsonRedisSerializer.Serialize(replacement),
                cancellationToken)
            .ConfigureAwait(false);

        await _redis.KeyExpireAsync(_keys.Session(sessionId), idleTimeout, cancellationToken).ConfigureAwait(false);
        return Parse(previous);
    }

    public Task<bool> TryCreateExclusiveAsync(
        SessionState session,
        TimeSpan idleTimeout,
        CancellationToken cancellationToken = default) =>
        _redis.SetIfNotExistsAsync(
            _keys.Session(session.SessionId),
            JsonRedisSerializer.Serialize(session),
            idleTimeout,
            cancellationToken);

    private static SessionState? Parse(RedisValue value) =>
        value.IsNullOrEmpty ? null : JsonRedisSerializer.Deserialize<SessionState>(value!);
}
