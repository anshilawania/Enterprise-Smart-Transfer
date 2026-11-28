using Microsoft.AspNetCore.Mvc;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Web.Controllers;

[ApiController]
[Route("api/transfer-jobs")]
public class TransferJobsController : ControllerBase
{
    private readonly ITransferJobRepository _repository;
    private readonly ITransferService _transferService;
    private readonly ILogger<TransferJobsController> _logger;

    public TransferJobsController(
        ITransferJobRepository repository,
        ITransferService transferService,
        ILogger<TransferJobsController> logger)
    {
        _repository = repository;
        _transferService = transferService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<List<TransferJob>>> GetTransferJobs()
    {
        try
        {
            var jobs = await _repository.GetAllAsync();
            return Ok(jobs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving transfer jobs");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<TransferJob>> GetTransferJob(Guid id)
    {
        try
        {
            var job = await _repository.GetByIdAsync(id);
            if (job == null)
                return NotFound();

            return Ok(job);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving transfer job {JobId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost]
    public async Task<ActionResult<TransferJob>> CreateTransferJob([FromBody] CreateTransferJobRequest request)
    {
        try
        {
            var job = new TransferJob
            {
                Name = request.Name,
                SourceType = request.SourceType,
                SourceConnectionId = request.SourceConnectionId,
                DestinationConnectionId = request.DestinationConnectionId,
                FilePattern = request.FilePattern ?? string.Empty,
                DestinationFileName = request.DestinationFileName ?? string.Empty,
                ScheduleType = request.ScheduleType,
                CronExpression = request.CronExpression ?? string.Empty,
                IsEnabled = true
            };

            var created = await _repository.CreateAsync(job);
            return CreatedAtAction(nameof(GetTransferJob), new { id = created.Id }, created);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating transfer job");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<TransferJob>> UpdateTransferJob(Guid id, [FromBody] UpdateTransferJobRequest request)
    {
        try
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();

            existing.Name = request.Name;
            existing.SourceType = request.SourceType;
            existing.SourceConnectionId = request.SourceConnectionId;
            existing.DestinationConnectionId = request.DestinationConnectionId;
            existing.FilePattern = request.FilePattern ?? string.Empty;
            existing.DestinationFileName = request.DestinationFileName ?? string.Empty;
            existing.ScheduleType = request.ScheduleType;
            existing.CronExpression = request.CronExpression ?? string.Empty;
            existing.IsEnabled = request.IsEnabled;

            var updated = await _repository.UpdateAsync(existing);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating transfer job {JobId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteTransferJob(Guid id)
    {
        try
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();

            await _repository.DeleteAsync(id);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting transfer job {JobId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("{id}/execute")]
    public async Task<ActionResult<TransferResult>> ExecuteTransferJob(Guid id, [FromServices] IServiceScopeFactory scopeFactory)
    {
        try
        {
            var job = await _repository.GetByIdAsync(id);
            if (job == null)
                return NotFound();

            // Update status to running immediately
            await _repository.UpdateLastRunAsync(id, DateTime.UtcNow, TransferStatus.Running, null);
            
            _logger.LogInformation("Starting transfer job execution for {JobName} ({JobId})", job.Name, id);

            // Execute in background with proper scoping
            _ = Task.Run(async () =>
            {
                try
                {
                    _logger.LogInformation("Background task started for job {JobId}", id);
                    
                    // Use a new scope for the entire operation
                    using var scope = scopeFactory.CreateScope();
                    var scopedTransferService = scope.ServiceProvider.GetRequiredService<ITransferService>();
                    var scopedRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                    
                    // Re-fetch the job with the scoped context
                    var scopedJob = await scopedRepository.GetByIdAsync(id);
                    if (scopedJob == null) return;
                    
                    var result = await scopedTransferService.ExecuteTransferAsync(scopedJob);
                    await scopedRepository.UpdateLastRunAsync(id, DateTime.UtcNow, result.Status, result.ErrorMessage);
                    
                    _logger.LogInformation("Background task completed for job {JobId} with status {Status}", id, result.Status);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Background execution of job {JobId} failed", id);
                    
                    // Use a new scope for the error update
                    try
                    {
                        using var scope = scopeFactory.CreateScope();
                        var scopedRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                        await scopedRepository.UpdateLastRunAsync(id, DateTime.UtcNow, TransferStatus.Failed, ex.Message);
                    }
                    catch (Exception updateEx)
                    {
                        _logger.LogError(updateEx, "Failed to update job status after error for job {JobId}", id);
                    }
                }
            });

            return Accepted(new { message = "Transfer job started", status = "running" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting execution of transfer job {JobId}", id);
            return StatusCode(500, "Internal server error");
        }
    }
}

public class CreateTransferJobRequest
{
    public string Name { get; set; } = string.Empty;
    public SourceType SourceType { get; set; }
    public Guid SourceConnectionId { get; set; }
    public Guid DestinationConnectionId { get; set; }
    public string? FilePattern { get; set; }
    public string? DestinationFileName { get; set; }
    public ScheduleType ScheduleType { get; set; }
    public string? CronExpression { get; set; }
}

public class UpdateTransferJobRequest
{
    public string Name { get; set; } = string.Empty;
    public SourceType SourceType { get; set; }
    public Guid SourceConnectionId { get; set; }
    public Guid DestinationConnectionId { get; set; }
    public string? FilePattern { get; set; }
    public string? DestinationFileName { get; set; }
    public ScheduleType ScheduleType { get; set; }
    public string? CronExpression { get; set; }
    public bool IsEnabled { get; set; } = true;
}