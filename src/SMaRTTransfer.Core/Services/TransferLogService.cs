using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Core.Services;

public class TransferLogService : ITransferLogService
{
    private readonly ITransferLogRepository _repository;

    public TransferLogService(ITransferLogRepository repository)
    {
        _repository = repository;
    }

    public async Task LogAsync(
        SMaRTTransfer.Data.Models.LogLevel level,
        string message,
        string category = "Transfer",
        Guid? transferJobId = null,
        string? jobName = null,
        Guid? connectionId = null,
        string? connectionName = null,
        string? operation = null,
        string? filePath = null,
        long? fileSizeBytes = null,
        TimeSpan? duration = null,
        string? errorDetails = null)
    {
        var transferLog = new TransferLog
        {
            Level = level,
            Message = message,
            Category = category,
            TransferJobId = transferJobId,
            JobName = jobName,
            ConnectionId = connectionId,
            ConnectionName = connectionName,
            Operation = operation,
            FilePath = filePath,
            FileSizeBytes = fileSizeBytes,
            Duration = duration,
            ErrorDetails = errorDetails
        };

        await _repository.CreateAsync(transferLog);
    }

    public async Task LogInformationAsync(
        string message,
        Guid? transferJobId = null,
        string? jobName = null,
        Guid? connectionId = null,
        string? connectionName = null,
        string? operation = null,
        string? filePath = null,
        long? fileSizeBytes = null,
        TimeSpan? duration = null)
    {
        await LogAsync(SMaRTTransfer.Data.Models.LogLevel.Information, message, "Transfer", transferJobId, jobName, connectionId, connectionName, operation, filePath, fileSizeBytes, duration);
    }

    public async Task LogWarningAsync(
        string message,
        Guid? transferJobId = null,
        string? jobName = null,
        Guid? connectionId = null,
        string? connectionName = null,
        string? operation = null,
        string? filePath = null,
        string? errorDetails = null)
    {
        await LogAsync(SMaRTTransfer.Data.Models.LogLevel.Warning, message, "Transfer", transferJobId, jobName, connectionId, connectionName, operation, filePath, null, null, errorDetails);
    }

    public async Task LogErrorAsync(
        string message,
        Exception? exception = null,
        Guid? transferJobId = null,
        string? jobName = null,
        Guid? connectionId = null,
        string? connectionName = null,
        string? operation = null,
        string? filePath = null)
    {
        var errorDetails = exception?.ToString();
        await LogAsync(SMaRTTransfer.Data.Models.LogLevel.Error, message, "Transfer", transferJobId, jobName, connectionId, connectionName, operation, filePath, null, null, errorDetails);
    }

    public async Task<List<TransferLog>> GetLogsAsync(TransferLogFilter filter)
    {
        return await _repository.GetFilteredAsync(filter);
    }

    public async Task<int> GetLogCountAsync(TransferLogFilter? filter = null)
    {
        return await _repository.GetCountAsync(filter);
    }

    public async Task ClearLogsAsync()
    {
        await _repository.DeleteAllAsync();
    }

    public async Task ClearLogsOlderThanAsync(DateTime cutoffDate)
    {
        await _repository.DeleteOlderThanAsync(cutoffDate);
    }
}