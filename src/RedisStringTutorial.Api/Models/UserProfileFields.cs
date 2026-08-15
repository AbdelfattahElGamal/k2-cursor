namespace RedisStringTutorial.Api.Models;

/// <summary>
/// Profile fields stored as independent STRINGs (<c>user:{id}:name</c>, <c>user:{id}:email</c>)
/// so they can be read with MGET and written with MSET without parsing JSON.
/// </summary>
public sealed record UserProfileFields(long UserId, string? Name, string? Email);
