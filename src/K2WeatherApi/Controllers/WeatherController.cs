using K2WeatherApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace K2WeatherApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WeatherController : ControllerBase
{
    private static readonly string[] Summaries =
    [
        "Freezing", "Bracing", "Chilly", "Cool", "Mild",
        "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    ];

    /// <summary>
    /// Returns a multi-day weather forecast. Called by K2 to retrieve weather info.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<WeatherForecast>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<IEnumerable<WeatherForecast>> Get(
        [FromQuery] string? city = null,
        [FromQuery] int days = 5)
    {
        days = Math.Clamp(days, 1, 14);
        var resolvedCity = string.IsNullOrWhiteSpace(city) ? "Johannesburg" : city.Trim();

        var forecast = Enumerable.Range(1, days).Select(index => new WeatherForecast
        {
            Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(index)),
            TemperatureC = Random.Shared.Next(-5, 35),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)],
            City = resolvedCity
        });

        return Ok(forecast);
    }

    /// <summary>
    /// Returns weather for a single city on the current day.
    /// </summary>
    [HttpGet("{city}")]
    [ProducesResponseType(typeof(WeatherForecast), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<WeatherForecast> GetByCity(string city)
    {
        var forecast = new WeatherForecast
        {
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            TemperatureC = Random.Shared.Next(-5, 35),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)],
            City = city
        };

        return Ok(forecast);
    }
}
