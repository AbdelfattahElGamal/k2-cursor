using K2WeatherApi.Models;
using K2WeatherApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace K2WeatherApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WeatherController : ControllerBase
{
    private readonly WeatherReportService _weather;

    public WeatherController(WeatherReportService weather)
    {
        _weather = weather;
    }

    /// <summary>
    /// Returns a complex nested weather report for K2 SmartObject method chaining / SmartForms.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(WeatherReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<WeatherReport> Get(
        [FromQuery] string? city = null,
        [FromQuery] int days = 5)
    {
        return Ok(_weather.Create(city, days));
    }

    /// <summary>
    /// Same nested weather report for a path-bound city name.
    /// </summary>
    [HttpGet("{city}")]
    [ProducesResponseType(typeof(WeatherReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<WeatherReport> GetByCity(string city, [FromQuery] int days = 5)
    {
        return Ok(_weather.Create(city, days));
    }
}
