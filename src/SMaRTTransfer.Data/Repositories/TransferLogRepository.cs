using Microsoft.EntityFrameworkCore;
using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public class TransferLogRepository : ITransferLogRepository
{
    private readonly SmartTransferDbContext _context;

    public TransferLogRepository(SmartTransferDbContext context)
    {
        _context = context;
    }

    public async Task<List<TransferLog>> GetAllAsync()
    {
        return await _context.TransferLogs
            .Include(tl => tl.TransferJob)
            .Include(tl => tl.Connection)
            .OrderByDescending(tl => tl.Timestamp)
            .ToListAsync();
    }

    public async Task<TransferLog?> GetByIdAsync(Guid id)
    {
        return await _context.TransferLogs
            .Include(tl => tl.TransferJob)
            .Include(tl => tl.Connection)
            .FirstOrDefaultAsync(tl => tl.Id == id);
    }

    public async Task<List<TransferLog>> GetFilteredAsync(TransferLogFilter filter)
    {
        var query = _context.TransferLogs
            .Include(tl => tl.TransferJob)
            .Include(tl => tl.Connection)
            .AsQueryable();

        // Apply filters
        if (filter.FromDate.HasValue)
            query = query.Where(tl => tl.Timestamp >= filter.FromDate.Value);

        if (filter.ToDate.HasValue)
            query = query.Where(tl => tl.Timestamp <= filter.ToDate.Value);

        if (!string.IsNullOrEmpty(filter.JobName))
            query = query.Where(tl => tl.JobName != null && tl.JobName.Contains(filter.JobName));

        if (!string.IsNullOrEmpty(filter.ConnectionName))
            query = query.Where(tl => tl.ConnectionName != null && tl.ConnectionName.Contains(filter.ConnectionName));

        if (filter.Level.HasValue)
            query = query.Where(tl => tl.Level == filter.Level.Value);

        if (!string.IsNullOrEmpty(filter.Category))
            query = query.Where(tl => tl.Category.Contains(filter.Category));

        if (!string.IsNullOrEmpty(filter.Operation))
            query = query.Where(tl => tl.Operation != null && tl.Operation.Contains(filter.Operation));

        if (filter.TransferJobId.HasValue)
            query = query.Where(tl => tl.TransferJobId == filter.TransferJobId.Value);

        if (filter.ConnectionId.HasValue)
            query = query.Where(tl => tl.ConnectionId == filter.ConnectionId.Value);

        // Apply sorting
        query = filter.SortBy.ToLower() switch
        {
            "level" => filter.SortDescending ? query.OrderByDescending(tl => tl.Level) : query.OrderBy(tl => tl.Level),
            "jobname" => filter.SortDescending ? query.OrderByDescending(tl => tl.JobName) : query.OrderBy(tl => tl.JobName),
            "connectionname" => filter.SortDescending ? query.OrderByDescending(tl => tl.ConnectionName) : query.OrderBy(tl => tl.ConnectionName),
            "category" => filter.SortDescending ? query.OrderByDescending(tl => tl.Category) : query.OrderBy(tl => tl.Category),
            "operation" => filter.SortDescending ? query.OrderByDescending(tl => tl.Operation) : query.OrderBy(tl => tl.Operation),
            _ => filter.SortDescending ? query.OrderByDescending(tl => tl.Timestamp) : query.OrderBy(tl => tl.Timestamp)
        };

        // Apply pagination
        return await query
            .Skip(filter.Skip)
            .Take(filter.Take)
            .ToListAsync();
    }

    public async Task<TransferLog> CreateAsync(TransferLog transferLog)
    {
        transferLog.Id = Guid.NewGuid();
        transferLog.Timestamp = DateTime.UtcNow;

        _context.TransferLogs.Add(transferLog);
        await _context.SaveChangesAsync();

        return transferLog;
    }

    public async Task<List<TransferLog>> CreateBatchAsync(List<TransferLog> transferLogs)
    {
        foreach (var log in transferLogs)
        {
            log.Id = Guid.NewGuid();
            if (log.Timestamp == default)
                log.Timestamp = DateTime.UtcNow;
        }

        _context.TransferLogs.AddRange(transferLogs);
        await _context.SaveChangesAsync();

        return transferLogs;
    }

    public async Task DeleteAsync(Guid id)
    {
        var transferLog = await GetByIdAsync(id);
        if (transferLog != null)
        {
            _context.TransferLogs.Remove(transferLog);
            await _context.SaveChangesAsync();
        }
    }

    public async Task DeleteOlderThanAsync(DateTime cutoffDate)
    {
        var logsToDelete = await _context.TransferLogs
            .Where(tl => tl.Timestamp < cutoffDate)
            .ToListAsync();

        if (logsToDelete.Any())
        {
            _context.TransferLogs.RemoveRange(logsToDelete);
            await _context.SaveChangesAsync();
        }
    }

    public async Task DeleteAllAsync()
    {
        var allLogs = await _context.TransferLogs.ToListAsync();
        _context.TransferLogs.RemoveRange(allLogs);
        await _context.SaveChangesAsync();
    }

    public async Task<int> GetCountAsync(TransferLogFilter? filter = null)
    {
        var query = _context.TransferLogs.AsQueryable();

        if (filter != null)
        {
            if (filter.FromDate.HasValue)
                query = query.Where(tl => tl.Timestamp >= filter.FromDate.Value);

            if (filter.ToDate.HasValue)
                query = query.Where(tl => tl.Timestamp <= filter.ToDate.Value);

            if (!string.IsNullOrEmpty(filter.JobName))
                query = query.Where(tl => tl.JobName != null && tl.JobName.Contains(filter.JobName));

            if (!string.IsNullOrEmpty(filter.ConnectionName))
                query = query.Where(tl => tl.ConnectionName != null && tl.ConnectionName.Contains(filter.ConnectionName));

            if (filter.Level.HasValue)
                query = query.Where(tl => tl.Level == filter.Level.Value);

            if (!string.IsNullOrEmpty(filter.Category))
                query = query.Where(tl => tl.Category.Contains(filter.Category));

            if (!string.IsNullOrEmpty(filter.Operation))
                query = query.Where(tl => tl.Operation != null && tl.Operation.Contains(filter.Operation));

            if (filter.TransferJobId.HasValue)
                query = query.Where(tl => tl.TransferJobId == filter.TransferJobId.Value);

            if (filter.ConnectionId.HasValue)
                query = query.Where(tl => tl.ConnectionId == filter.ConnectionId.Value);
        }

        return await query.CountAsync();
    }
}