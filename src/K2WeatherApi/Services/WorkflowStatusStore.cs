using System.Collections.Concurrent;
using K2WeatherApi.Models;

namespace K2WeatherApi.Services;

/// <summary>
/// In-memory store for demo purposes. Replace with a database in production.
/// </summary>
public class WorkflowStatusStore
{
    private readonly ConcurrentDictionary<Guid, WorkflowStatusResponse> _items = new();

    public WorkflowStatusResponse Add(WorkflowStatusRequest request)
    {
        var response = new WorkflowStatusResponse
        {
            Id = Guid.NewGuid(),
            ProcessInstanceId = request.ProcessInstanceId,
            ProcessName = request.ProcessName,
            Status = request.Status,
            Folio = request.Folio,
            ActivityName = request.ActivityName,
            Comment = request.Comment,
            StatusChangedAt = request.StatusChangedAt ?? DateTimeOffset.UtcNow,
            ReceivedAt = DateTimeOffset.UtcNow,
            DataFields = request.DataFields
        };

        _items[response.Id] = response;
        return response;
    }

    public IReadOnlyCollection<WorkflowStatusResponse> GetAll() =>
        _items.Values.OrderByDescending(x => x.ReceivedAt).ToList();

    public WorkflowStatusResponse? GetById(Guid id) =>
        _items.TryGetValue(id, out var item) ? item : null;
}
