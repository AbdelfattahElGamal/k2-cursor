using RedisStringTutorial.Api.Configuration;
using RedisStringTutorial.Api.Infrastructure.Redis;
using RedisStringTutorial.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new()
    {
        Title = "Redis STRING tutorial API",
        Version = "v1",
        Description = "Hands-on ASP.NET Core API for every important Redis STRING command."
    });
});

builder.Services.Configure<RedisOptions>(builder.Configuration.GetSection(RedisOptions.SectionName));
builder.Services.AddSingleton<RedisConnection>();
builder.Services.AddSingleton(sp =>
{
    var options = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisOptions>>().Value;
    return new RedisKeys(options.KeyPrefix);
});
builder.Services.AddSingleton<IRedisStringCommands, RedisStringCommands>();
builder.Services.AddSingleton<StringLabService>();
builder.Services.AddSingleton<ICacheService, CacheService>();
builder.Services.AddSingleton<ISessionService, SessionService>();
builder.Services.AddSingleton<IInventoryService, InventoryService>();
builder.Services.AddSingleton<IUserProfileService, UserProfileService>();
builder.Services.AddSingleton<IFeatureConfigService, FeatureConfigService>();
builder.Services.AddSingleton<IRateLimitService, RateLimitService>();
builder.Services.AddSingleton<IBitmapAnalyticsService, BitmapAnalyticsService>();

builder.Services.AddHealthChecks()
    .AddCheck<RedisHealthCheck>("redis");

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.MapControllers();
app.MapHealthChecks("/health");

app.Run();
