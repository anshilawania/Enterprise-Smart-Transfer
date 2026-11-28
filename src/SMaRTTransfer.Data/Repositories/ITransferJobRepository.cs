using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public interface ITransferJobRepository
{
    Task<List<TransferJob>> GetAllAsync();
    Task<TransferJob?> GetByIdAsync(Guid id);
    Task<List<TransferJob>> GetActiveJobsAsync();
    Task<List<TransferJob>> GetByScheduleTypeAsync(ScheduleType scheduleType);
    Task<TransferJob> CreateAsync(TransferJob transferJob);
    Task<TransferJob> UpdateAsync(TransferJob transferJob);
    Task DeleteAsync(Guid id);
    Task UpdateLastRunAsync(Guid id, DateTime lastRunAt, TransferStatus status, string? errorMessage = null);
}