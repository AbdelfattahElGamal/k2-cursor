using K2WeatherApi.Models;
using K2WeatherApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace K2WeatherApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WorkflowController : ControllerBase
{
    private readonly WorkflowStatusStore _store;
    private readonly ILogger<WorkflowController> _logger;

    public WorkflowController(WorkflowStatusStore store, ILogger<WorkflowController> logger)
    {
        _store = store;
        _logger = logger;
    }

    /// <summary>
    /// Receives workflow status updates posted from K2 (e.g. Rest Service / SmartObject call).
    /// </summary>
    [HttpPost("status")]
    [ProducesResponseType(typeof(WorkflowStatusResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<WorkflowStatusResponse> PostStatus([FromBody] WorkflowStatusRequest request)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var saved = _store.Add(request);

        _logger.LogInformation(
            "Received K2 workflow status. Process={ProcessName}, Instance={InstanceId}, Status={Status}, Folio={Folio}",
            saved.ProcessName,
            saved.ProcessInstanceId,
            saved.Status,
            saved.Folio);

        return CreatedAtAction(nameof(GetStatusById), new { id = saved.Id }, saved);
    }

    /// <summary>
    /// Lists all received workflow status updates (demo / troubleshooting).
    /// </summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(IEnumerable<WorkflowStatusResponse>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<WorkflowStatusResponse>> GetStatuses() => Ok(_store.GetAll());

    /// <summary>
    /// Gets a single stored workflow status update by id.
    /// </summary>
    [HttpGet("status/{id:guid}")]
    [ProducesResponseType(typeof(WorkflowStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<WorkflowStatusResponse> GetStatusById(Guid id)
    {
        var item = _store.GetById(id);
        return item is null ? NotFound() : Ok(item);
    }
}
