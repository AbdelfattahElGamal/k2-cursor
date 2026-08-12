using System.ComponentModel.DataAnnotations;

namespace K2WeatherApi.Models;

/// <summary>
/// Payload sent from a K2 workflow when reporting process status.
/// </summary>
public class WorkflowStatusRequest
{
    /// <summary>K2 process (workflow) instance ID.</summary>
    [Required]
    public string ProcessInstanceId { get; set; } = string.Empty;

    /// <summary>Display or system name of the K2 process.</summary>
    [Required]
    public string ProcessName { get; set; } = string.Empty;

    /// <summary>
    /// Current status, e.g. Active, Completed, Error, Running, Stopped.
    /// </summary>
    [Required]
    public string Status { get; set; } = string.Empty;

    /// <summary>Optional folio / reference used in K2.</summary>
    public string? Folio { get; set; }

    /// <summary>Optional activity or step name that produced this update.</summary>
    public string? ActivityName { get; set; }

    /// <summary>Optional free-text comment from the workflow.</summary>
    public string? Comment { get; set; }

    /// <summary>UTC timestamp of the status change (defaults to server time if omitted).</summary>
    public DateTimeOffset? StatusChangedAt { get; set; }

    /// <summary>Optional extra data from K2 data fields.</summary>
    public Dictionary<string, string>? DataFields { get; set; }
}
