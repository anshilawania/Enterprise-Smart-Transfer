using Microsoft.AspNetCore.Mvc;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class LogsController : ControllerBase
{
    private readonly ITransferLogService _logService;
    private readonly ILogger<LogsController> _logger;

    public LogsController(ITransferLogService logService, ILogger<LogsController> logger)
    {
        _logService = logService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<LogsResponse>> GetLogs(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? jobName = null,
        [FromQuery] string? connectionName = null,
        [FromQuery] SMaRTTransfer.Data.Models.LogLevel? level = null,
        [FromQuery] string? category = null,
        [FromQuery] string? operation = null,
        [FromQuery] Guid? transferJobId = null,
        [FromQuery] Guid? connectionId = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 100,
        [FromQuery] string sortBy = "Timestamp",
        [FromQuery] bool sortDescending = true)
    {
        try
        {
            var filter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                JobName = jobName,
                ConnectionName = connectionName,
                Level = level,
                Category = category,
                Operation = operation,
                TransferJobId = transferJobId,
                ConnectionId = connectionId,
                Skip = skip,
                Take = Math.Min(take, 1000), // Limit maximum records per request
                SortBy = sortBy,
                SortDescending = sortDescending
            };

            var logs = await _logService.GetLogsAsync(filter);
            var totalCount = await _logService.GetLogCountAsync(filter);

            return Ok(new LogsResponse
            {
                Logs = logs,
                TotalCount = totalCount,
                Skip = skip,
                Take = take,
                HasMore = skip + take < totalCount
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving logs");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<LogSummaryResponse>> GetLogSummary(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null)
    {
        try
        {
            var baseFilter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                Take = int.MaxValue
            };

            var totalLogs = await _logService.GetLogCountAsync(baseFilter);
            
            var errorFilter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                Level = SMaRTTransfer.Data.Models.LogLevel.Error,
                Take = int.MaxValue
            };
            var errorCount = await _logService.GetLogCountAsync(errorFilter);

            var warningFilter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                Level = SMaRTTransfer.Data.Models.LogLevel.Warning,
                Take = int.MaxValue
            };
            var warningCount = await _logService.GetLogCountAsync(warningFilter);

            var infoFilter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                Level = SMaRTTransfer.Data.Models.LogLevel.Information,
                Take = int.MaxValue
            };
            var infoCount = await _logService.GetLogCountAsync(infoFilter);

            return Ok(new LogSummaryResponse
            {
                TotalLogs = totalLogs,
                ErrorCount = errorCount,
                WarningCount = warningCount,
                InfoCount = infoCount,
                FromDate = fromDate,
                ToDate = toDate
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving log summary");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpDelete]
    public async Task<ActionResult> ClearLogs()
    {
        try
        {
            await _logService.ClearLogsAsync();
            return Ok(new { message = "All logs cleared successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing logs");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpDelete("older-than")]
    public async Task<ActionResult> ClearLogsOlderThan([FromQuery] DateTime cutoffDate)
    {
        try
        {
            await _logService.ClearLogsOlderThanAsync(cutoffDate);
            return Ok(new { message = $"Logs older than {cutoffDate:yyyy-MM-dd HH:mm:ss} cleared successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error clearing old logs");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("export")]
    public async Task<ActionResult> ExportLogs(
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? jobName = null,
        [FromQuery] string? connectionName = null,
        [FromQuery] SMaRTTransfer.Data.Models.LogLevel? level = null,
        [FromQuery] string format = "csv")
    {
        try
        {
            var filter = new TransferLogFilter
            {
                FromDate = fromDate,
                ToDate = toDate,
                JobName = jobName,
                ConnectionName = connectionName,
                Level = level,
                Take = int.MaxValue,
                SortBy = "Timestamp",
                SortDescending = false
            };

            var logs = await _logService.GetLogsAsync(filter);

            if (format.ToLower() == "csv")
            {
                var csv = GenerateCsv(logs);
                var fileName = $"transfer_logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
                return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", fileName);
            }

            return BadRequest("Unsupported export format. Only 'csv' is supported.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting logs");
            return StatusCode(500, "Internal server error");
        }
    }

    private static string GenerateCsv(List<TransferLog> logs)
    {
        var csv = new System.Text.StringBuilder();
        csv.AppendLine("Timestamp,Level,Message,JobName,ConnectionName,Operation,FilePath,FileSizeBytes,Duration,Category,ErrorDetails");

        foreach (var log in logs)
        {
            csv.AppendLine($"\"{log.Timestamp:yyyy-MM-dd HH:mm:ss}\",\"{log.Level}\",\"{EscapeCsv(log.Message)}\",\"{EscapeCsv(log.JobName)}\",\"{EscapeCsv(log.ConnectionName)}\",\"{EscapeCsv(log.Operation)}\",\"{EscapeCsv(log.FilePath)}\",{log.FileSizeBytes},\"{log.Duration}\",\"{EscapeCsv(log.Category)}\",\"{EscapeCsv(log.ErrorDetails)}\"");
        }

        return csv.ToString();
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Replace("\"", "\"\"");
    }
}

public class LogsResponse
{
    public List<TransferLog> Logs { get; set; } = new();
    public int TotalCount { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
    public bool HasMore { get; set; }
}

public class LogSummaryResponse
{
    public int TotalLogs { get; set; }
    public int ErrorCount { get; set; }
    public int WarningCount { get; set; }
    public int InfoCount { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
}