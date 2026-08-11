namespace K2WeatherApi.Models;

public class WorkflowStatusResponse
{
    public Guid Id { get; set; }
    public string ProcessInstanceId { get; set; } = string.Empty;
    public string ProcessName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Folio { get; set; }
    public string? ActivityName { get; set; }
    public string? Comment { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public Dictionary<string, string>? DataFields { get; set; }
    public string Message { get; set; } = "Workflow status received successfully.";
}
