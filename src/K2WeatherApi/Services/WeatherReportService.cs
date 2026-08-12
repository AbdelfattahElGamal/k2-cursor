using K2WeatherApi.Models;

namespace K2WeatherApi.Services;

public class WeatherReportService
{
    private static readonly string[] Summaries =
    [
        "Clear", "Partly cloudy", "Cloudy", "Light rain", "Thunderstorm",
        "Windy", "Fog", "Hot", "Cold", "Humid"
    ];

    private static readonly string[] Directions = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];
    private static readonly string[] MoonPhases =
    [
        "New Moon", "Waxing Crescent", "First Quarter", "Waxing Gibbous",
        "Full Moon", "Waning Gibbous", "Last Quarter", "Waning Crescent"
    ];

    private static readonly Dictionary<string, (string Region, string Country, double Lat, double Lon, string Tz)> KnownCities =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Cape Town"] = ("Western Cape", "South Africa", -33.9249, 18.4241, "Africa/Johannesburg"),
            ["Johannesburg"] = ("Gauteng", "South Africa", -26.2041, 28.0473, "Africa/Johannesburg"),
            ["Durban"] = ("KwaZulu-Natal", "South Africa", -29.8587, 31.0218, "Africa/Johannesburg"),
            ["Pretoria"] = ("Gauteng", "South Africa", -25.7479, 28.2293, "Africa/Johannesburg"),
            ["Cairo"] = ("Cairo Governorate", "Egypt", 30.0444, 31.2357, "Africa/Cairo"),
            ["London"] = ("England", "United Kingdom", 51.5074, -0.1278, "Europe/London")
        };

    public WeatherReport Create(string? city, int days)
    {
        days = Math.Clamp(days, 1, 14);
        var resolvedCity = string.IsNullOrWhiteSpace(city) ? "Johannesburg" : city.Trim();
        var meta = KnownCities.TryGetValue(resolvedCity, out var known)
            ? known
            : ("Unknown", "Unknown", 0, 0, "UTC");

        var celsius = Random.Shared.Next(-5, 35);
        var humidity = Random.Shared.Next(30, 95);
        var windKph = Random.Shared.Next(5, 45);
        var summary = Summaries[Random.Shared.Next(Summaries.Length)];
        var code = summary.ToLowerInvariant().Replace(' ', '_');

        var forecastDays = Enumerable.Range(0, days).Select(offset =>
        {
            var minC = Random.Shared.Next(-5, 20);
            var maxC = minC + Random.Shared.Next(3, 15);
            var daySummary = Summaries[Random.Shared.Next(Summaries.Length)];
            return new ForecastDay
            {
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(offset)),
                Temperature = new DailyTemperature
                {
                    MinCelsius = minC,
                    MaxCelsius = maxC,
                    MinFahrenheit = ToFahrenheit(minC),
                    MaxFahrenheit = ToFahrenheit(maxC)
                },
                Condition = new WeatherCondition
                {
                    Code = daySummary.ToLowerInvariant().Replace(' ', '_'),
                    Summary = daySummary,
                    Icon = $"https://cdn.example.com/icons/{daySummary.ToLowerInvariant().Replace(' ', '-')}.png"
                },
                Precipitation = new PrecipitationInfo
                {
                    ProbabilityPercent = Random.Shared.Next(0, 100),
                    AmountMm = Math.Round(Random.Shared.NextDouble() * 12, 1)
                },
                Astronomy = new AstronomyInfo
                {
                    Sunrise = "06:42",
                    Sunset = "18:15",
                    MoonPhase = MoonPhases[Random.Shared.Next(MoonPhases.Length)]
                }
            };
        }).ToList();

        var alerts = new List<WeatherAlert>();
        if (windKph > 35 || humidity > 85)
        {
            alerts.Add(new WeatherAlert
            {
                Severity = windKph > 35 ? "Severe" : "Moderate",
                Title = windKph > 35 ? "High Wind Advisory" : "High Humidity Advisory",
                Description = windKph > 35
                    ? "Strong gusts expected; secure outdoor equipment."
                    : "Elevated humidity may affect outdoor work comfort.",
                StartsAt = DateTimeOffset.UtcNow,
                EndsAt = DateTimeOffset.UtcNow.AddHours(12)
            });
        }

        return new WeatherReport
        {
            RequestId = Guid.NewGuid().ToString("N"),
            RetrievedAt = DateTimeOffset.UtcNow,
            Location = new LocationInfo
            {
                City = resolvedCity,
                Region = meta.Region,
                Country = meta.Country,
                Timezone = meta.Tz,
                Coordinates = new GeoCoordinates
                {
                    Latitude = meta.Lat,
                    Longitude = meta.Lon
                }
            },
            Current = new CurrentConditions
            {
                Temperature = new TemperatureReading
                {
                    Celsius = celsius,
                    Fahrenheit = ToFahrenheit(celsius)
                },
                FeelsLike = new TemperatureReading
                {
                    Celsius = celsius - 1,
                    Fahrenheit = ToFahrenheit(celsius - 1)
                },
                HumidityPercent = humidity,
                Condition = new WeatherCondition
                {
                    Code = code,
                    Summary = summary,
                    Icon = $"https://cdn.example.com/icons/{code.Replace('_', '-')}.png"
                },
                Wind = new WindInfo
                {
                    SpeedKph = windKph,
                    SpeedMph = Math.Round(windKph * 0.621371, 1),
                    Direction = Directions[Random.Shared.Next(Directions.Length)],
                    GustKph = windKph + Random.Shared.Next(5, 20)
                },
                Pressure = new PressureInfo
                {
                    HPa = Random.Shared.Next(990, 1030),
                    Inches = Math.Round(Random.Shared.Next(990, 1030) / 33.8639, 2)
                },
                VisibilityKm = Math.Round(Random.Shared.NextDouble() * 8 + 2, 1),
                UvIndex = Random.Shared.Next(0, 11),
                ObservedAt = DateTimeOffset.UtcNow.AddMinutes(-Random.Shared.Next(5, 40))
            },
            Forecast = new ForecastInfo { Days = forecastDays },
            Alerts = alerts,
            AirQuality = new AirQualityInfo
            {
                Index = Random.Shared.Next(10, 160),
                Category = "Good",
                Pollutants = new PollutantLevels
                {
                    Pm25 = Math.Round(Random.Shared.NextDouble() * 40, 1),
                    Pm10 = Math.Round(Random.Shared.NextDouble() * 60, 1),
                    Ozone = Math.Round(Random.Shared.NextDouble() * 80, 1)
                }
            },
            Source = new WeatherSource()
        }.Also(report =>
        {
            report.AirQuality.Category = report.AirQuality.Index switch
            {
                < 50 => "Good",
                < 100 => "Moderate",
                < 150 => "Unhealthy for Sensitive Groups",
                _ => "Unhealthy"
            };
        });
    }

    private static double ToFahrenheit(double celsius) => Math.Round(32 + (celsius / 0.5556), 1);
}

internal static class ObjectExtensions
{
    public static T Also<T>(this T value, Action<T> action)
    {
        action(value);
        return value;
    }
}
