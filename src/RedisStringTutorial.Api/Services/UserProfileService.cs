using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Models;
using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

public interface IUserProfileService
{
    Task WriteAsync(UserProfileFields profile, CancellationToken cancellationToken = default);

    Task<bool> TryClaimAsync(UserProfileFields profile, CancellationToken cancellationToken = default);

    Task<UserProfileFields> ReadAsync(long userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Two related STRINGs read with MGET and written with MSET.
/// Choose this over one JSON blob when fields are independently cached or uniquely claimed.
/// </summary>
public sealed class UserProfileService : IUserProfileService
{
    private readonly IRedisStringCommands _redis;
    private readonly RedisKeys _keys;

    public UserProfileService(IRedisStringCommands redis, RedisKeys keys)
    {
        _redis = redis;
        _keys = keys;
    }

    public Task WriteAsync(UserProfileFields profile, CancellationToken cancellationToken = default) =>
        _redis.MultiSetAsync(Pairs(profile), cancellationToken);

    public Task<bool> TryClaimAsync(UserProfileFields profile, CancellationToken cancellationToken = default) =>
        _redis.MultiSetIfNotExistsAsync(Pairs(profile), cancellationToken);

    public async Task<UserProfileFields> ReadAsync(long userId, CancellationToken cancellationToken = default)
    {
        var values = await _redis.MultiGetAsync(
                [_keys.UserName(userId), _keys.UserEmail(userId)],
                cancellationToken)
            .ConfigureAwait(false);

        return new UserProfileFields(
            userId,
            values[0].IsNullOrEmpty ? null : (string?)values[0],
            values[1].IsNullOrEmpty ? null : (string?)values[1]);
    }

    private KeyValuePair<RedisKey, RedisValue>[] Pairs(UserProfileFields profile) =>
    [
        new(_keys.UserName(profile.UserId), profile.Name ?? RedisValue.EmptyString),
        new(_keys.UserEmail(profile.UserId), profile.Email ?? RedisValue.EmptyString)
    ];
}
