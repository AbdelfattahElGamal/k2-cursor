namespace K2WeatherApi.Models;

/// <summary>
/// Top-level complex weather report returned to K2.
/// Nested objects are designed for SmartObject associations and method chaining.
/// </summary>
public class WeatherReport
{
    public string RequestId { get; set; } = string.Empty;
    public DateTimeOffset RetrievedAt { get; set; }
    public LocationInfo Location { get; set; } = new();
    public CurrentConditions Current { get; set; } = new();
    public ForecastInfo Forecast { get; set; } = new();
    public IReadOnlyList<WeatherAlert> Alerts { get; set; } = Array.Empty<WeatherAlert>();
    public AirQualityInfo AirQuality { get; set; } = new();
    public WeatherSource Source { get; set; } = new();
}

public class LocationInfo
{
    public string City { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public GeoCoordinates Coordinates { get; set; } = new();
    public string Timezone { get; set; } = string.Empty;
}

public class GeoCoordinates
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public class CurrentConditions
{
    public TemperatureReading Temperature { get; set; } = new();
    public TemperatureReading FeelsLike { get; set; } = new();
    public int HumidityPercent { get; set; }
    public WeatherCondition Condition { get; set; } = new();
    public WindInfo Wind { get; set; } = new();
    public PressureInfo Pressure { get; set; } = new();
    public double VisibilityKm { get; set; }
    public int UvIndex { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
}

public class TemperatureReading
{
    public double Celsius { get; set; }
    public double Fahrenheit { get; set; }
}

public class WeatherCondition
{
    public string Code { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
}

public class WindInfo
{
    public double SpeedKph { get; set; }
    public double SpeedMph { get; set; }
    public string Direction { get; set; } = string.Empty;
    public double GustKph { get; set; }
}

public class PressureInfo
{
    public double HPa { get; set; }
    public double Inches { get; set; }
}

public class ForecastInfo
{
    public IReadOnlyList<ForecastDay> Days { get; set; } = Array.Empty<ForecastDay>();
}

public class ForecastDay
{
    public DateOnly Date { get; set; }
    public DailyTemperature Temperature { get; set; } = new();
    public WeatherCondition Condition { get; set; } = new();
    public PrecipitationInfo Precipitation { get; set; } = new();
    public AstronomyInfo Astronomy { get; set; } = new();
}

public class DailyTemperature
{
    public double MinCelsius { get; set; }
    public double MaxCelsius { get; set; }
    public double MinFahrenheit { get; set; }
    public double MaxFahrenheit { get; set; }
}

public class PrecipitationInfo
{
    public int ProbabilityPercent { get; set; }
    public double AmountMm { get; set; }
}

public class AstronomyInfo
{
    public string Sunrise { get; set; } = string.Empty;
    public string Sunset { get; set; } = string.Empty;
    public string MoonPhase { get; set; } = string.Empty;
}

public class WeatherAlert
{
    public string Severity { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
}

public class AirQualityInfo
{
    public int Index { get; set; }
    public string Category { get; set; } = string.Empty;
    public PollutantLevels Pollutants { get; set; } = new();
}

public class PollutantLevels
{
    public double Pm25 { get; set; }
    public double Pm10 { get; set; }
    public double Ozone { get; set; }
}

public class WeatherSource
{
    public string Provider { get; set; } = "K2WeatherApi";
    public string Attribution { get; set; } = "Demo nested weather payload for K2 SmartForms";
}
