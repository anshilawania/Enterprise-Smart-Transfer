using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Core.Services;

public interface ITransferLogService
{
    Task LogAsync(SMaRTTransfer.Data.Models.LogLevel level, string message, string category = "Transfer", Guid? transferJobId = null, string? jobName = null, Guid? connectionId = null, string? connectionName = null, string? operation = null, string? filePath = null, long? fileSizeBytes = null, TimeSpan? duration = null, string? errorDetails = null);
    Task LogInformationAsync(string message, Guid? transferJobId = null, string? jobName = null, Guid? connectionId = null, string? connectionName = null, string? operation = null, string? filePath = null, long? fileSizeBytes = null, TimeSpan? duration = null);
    Task LogWarningAsync(string message, Guid? transferJobId = null, string? jobName = null, Guid? connectionId = null, string? connectionName = null, string? operation = null, string? filePath = null, string? errorDetails = null);
    Task LogErrorAsync(string message, Exception? exception = null, Guid? transferJobId = null, string? jobName = null, Guid? connectionId = null, string? connectionName = null, string? operation = null, string? filePath = null);
    Task<List<TransferLog>> GetLogsAsync(TransferLogFilter filter);
    Task<int> GetLogCountAsync(TransferLogFilter? filter = null);
    Task ClearLogsAsync();
    Task ClearLogsOlderThanAsync(DateTime cutoffDate);
}