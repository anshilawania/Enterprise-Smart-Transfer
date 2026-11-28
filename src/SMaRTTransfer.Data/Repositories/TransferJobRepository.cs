using Microsoft.EntityFrameworkCore;
using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public class TransferJobRepository : ITransferJobRepository
{
    private readonly SmartTransferDbContext _context;

    public TransferJobRepository(SmartTransferDbContext context)
    {
        _context = context;
    }

    public async Task<List<TransferJob>> GetAllAsync()
    {
        return await _context.TransferJobs
            .Include(tj => tj.SourceConnection)
            .Include(tj => tj.DestinationConnection)
            .ToListAsync();
    }

    public async Task<TransferJob?> GetByIdAsync(Guid id)
    {
        return await _context.TransferJobs
            .Include(tj => tj.SourceConnection)
            .Include(tj => tj.DestinationConnection)
            .FirstOrDefaultAsync(tj => tj.Id == id);
    }

    public async Task<List<TransferJob>> GetActiveJobsAsync()
    {
        return await _context.TransferJobs
            .Include(tj => tj.SourceConnection)
            .Include(tj => tj.DestinationConnection)
            .Where(tj => tj.IsEnabled)
            .ToListAsync();
    }

    public async Task<List<TransferJob>> GetByScheduleTypeAsync(ScheduleType scheduleType)
    {
        return await _context.TransferJobs
            .Include(tj => tj.SourceConnection)
            .Include(tj => tj.DestinationConnection)
            .Where(tj => tj.ScheduleType == scheduleType)
            .ToListAsync();
    }

    public async Task<TransferJob> CreateAsync(TransferJob transferJob)
    {
        transferJob.Id = Guid.NewGuid();
        transferJob.CreatedAt = DateTime.UtcNow;
        
        _context.TransferJobs.Add(transferJob);
        await _context.SaveChangesAsync();
        
        return transferJob;
    }

    public async Task<TransferJob> UpdateAsync(TransferJob transferJob)
    {
        _context.TransferJobs.Update(transferJob);
        await _context.SaveChangesAsync();
        
        return transferJob;
    }

    public async Task DeleteAsync(Guid id)
    {
        var transferJob = await GetByIdAsync(id);
        if (transferJob != null)
        {
            _context.TransferJobs.Remove(transferJob);
            await _context.SaveChangesAsync();
        }
    }

    public async Task UpdateLastRunAsync(Guid id, DateTime lastRunAt, TransferStatus status, string? errorMessage = null)
    {
        var transferJob = await _context.TransferJobs.FindAsync(id);
        if (transferJob != null)
        {
            transferJob.LastRunAt = lastRunAt;
            transferJob.LastRunStatus = status;
            transferJob.LastErrorMessage = errorMessage ?? string.Empty;
            
            await _context.SaveChangesAsync();
        }
    }
}