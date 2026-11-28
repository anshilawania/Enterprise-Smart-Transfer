using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public interface ITransferLogRepository
{
    Task<List<TransferLog>> GetAllAsync();
    Task<TransferLog?> GetByIdAsync(Guid id);
    Task<List<TransferLog>> GetFilteredAsync(TransferLogFilter filter);
    Task<TransferLog> CreateAsync(TransferLog transferLog);
    Task<List<TransferLog>> CreateBatchAsync(List<TransferLog> transferLogs);
    Task DeleteAsync(Guid id);
    Task DeleteOlderThanAsync(DateTime cutoffDate);
    Task DeleteAllAsync();
    Task<int> GetCountAsync(TransferLogFilter? filter = null);
}

public class TransferLogFilter
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? JobName { get; set; }
    public string? ConnectionName { get; set; }
    public LogLevel? Level { get; set; }
    public string? Category { get; set; }
    public string? Operation { get; set; }
    public Guid? TransferJobId { get; set; }
    public Guid? ConnectionId { get; set; }
    public int Skip { get; set; } = 0;
    public int Take { get; set; } = 100;
    public string SortBy { get; set; } = "Timestamp";
    public bool SortDescending { get; set; } = true;
}