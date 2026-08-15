using StackExchange.Redis;

namespace RedisStringTutorial.Api.Services;

public sealed record StringLabWriteRequest(
    string Key,
    string? Text,
    long? Number,
    double? Floating,
    string? Json,
    string? Base64Binary,
    int? TtlSeconds,
    bool OnlyIfNotExists);

public sealed record StringLabReadResult(
    string Key,
    bool Exists,
    string? Kind,
    object? Value,
    long Length,
    TimeSpan? TimeToLive);

/// <summary>
/// Teaching surface for raw STRING shapes: text, integers, floats, JSON, and binary.
/// </summary>
public sealed class StringLabService
{
    private readonly IRedisStringCommands _redis;

    public StringLabService(IRedisStringCommands redis)
    {
        _redis = redis;
    }

    public async Task<bool> WriteAsync(StringLabWriteRequest request, CancellationToken cancellationToken = default)
    {
        var value = ToValue(request);
        var expiry = request.TtlSeconds is > 0 ? TimeSpan.FromSeconds(request.TtlSeconds.Value) : (TimeSpan?)null;
        var when = request.OnlyIfNotExists ? When.NotExists : When.Always;
        return await _redis.SetAsync(request.Key, value, expiry, when, cancellationToken).ConfigureAwait(false);
    }

    public async Task<StringLabReadResult> ReadAsync(string key, CancellationToken cancellationToken = default)
    {
        var value = await _redis.GetAsync(key, cancellationToken).ConfigureAwait(false);
        var length = await _redis.StrLenAsync(key, cancellationToken).ConfigureAwait(false);
        var ttl = await _redis.KeyTimeToLiveAsync(key, cancellationToken).ConfigureAwait(false);

        if (value.IsNull)
        {
            return new StringLabReadResult(key, false, null, null, 0, ttl);
        }

        if (value.TryParse(out long integer))
        {
            return new StringLabReadResult(key, true, "integer", integer, length, ttl);
        }

        if (value.TryParse(out double floating))
        {
            return new StringLabReadResult(key, true, "float", floating, length, ttl);
        }

        var text = (string?)value;
        if (text is not null && text.StartsWith('{') && text.EndsWith('}'))
        {
            return new StringLabReadResult(key, true, "json", text, length, ttl);
        }

        if (value.IsInteger)
        {
            return new StringLabReadResult(key, true, "integer", (long)value, length, ttl);
        }

        return new StringLabReadResult(key, true, "text-or-binary", text ?? Convert.ToBase64String((byte[])value!), length, ttl);
    }

    public Task<long> AppendAsync(string key, string value, CancellationToken cancellationToken = default) =>
        _redis.AppendAsync(key, value, cancellationToken);

    public Task<RedisValue> GetRangeAsync(string key, long start, long end, CancellationToken cancellationToken = default) =>
        _redis.GetRangeAsync(key, start, end, cancellationToken);

    public Task<long> SetRangeAsync(string key, long offset, string value, CancellationToken cancellationToken = default) =>
        _redis.SetRangeAsync(key, offset, value, cancellationToken);

    public Task<RedisValue> GetDeleteAsync(string key, CancellationToken cancellationToken = default) =>
        _redis.GetDeleteAsync(key, cancellationToken);

    public Task<RedisValue> GetExAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default) =>
        _redis.GetExAsync(key, ttl, cancellationToken);

    public Task<RedisValue> GetSetAsync(string key, string value, CancellationToken cancellationToken = default) =>
        _redis.GetSetAsync(key, value, cancellationToken);

    private static RedisValue ToValue(StringLabWriteRequest request)
    {
        if (request.Number is not null)
        {
            return request.Number.Value;
        }

        if (request.Floating is not null)
        {
            return request.Floating.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Json))
        {
            return request.Json;
        }

        if (!string.IsNullOrWhiteSpace(request.Base64Binary))
        {
            return Convert.FromBase64String(request.Base64Binary);
        }

        return request.Text ?? string.Empty;
    }
}
