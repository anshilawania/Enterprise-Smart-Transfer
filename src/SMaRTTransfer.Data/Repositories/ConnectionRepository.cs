using Microsoft.EntityFrameworkCore;
using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public class ConnectionRepository : IConnectionRepository
{
    private readonly SmartTransferDbContext _context;

    public ConnectionRepository(SmartTransferDbContext context)
    {
        _context = context;
    }

    public async Task<List<ConnectionBase>> GetAllAsync()
    {
        return await _context.Set<ConnectionBase>().ToListAsync();
    }

    public async Task<ConnectionBase?> GetByIdAsync(Guid id)
    {
        return await _context.Set<ConnectionBase>().FindAsync(id);
    }

    public async Task<T?> GetByIdAsync<T>(Guid id) where T : ConnectionBase
    {
        return await _context.Set<T>().FindAsync(id);
    }

    public async Task<List<T>> GetByTypeAsync<T>() where T : ConnectionBase
    {
        return await _context.Set<T>().ToListAsync();
    }

    public async Task<ConnectionBase> CreateAsync(ConnectionBase connection)
    {
        connection.Id = Guid.NewGuid();
        connection.CreatedAt = DateTime.UtcNow;
        
        _context.Set<ConnectionBase>().Add(connection);
        await _context.SaveChangesAsync();
        
        return connection;
    }

    public async Task<ConnectionBase> UpdateAsync(ConnectionBase connection)
    {
        _context.Set<ConnectionBase>().Update(connection);
        await _context.SaveChangesAsync();
        
        return connection;
    }

    public async Task DeleteAsync(Guid id)
    {
        var connection = await GetByIdAsync(id);
        if (connection != null)
        {
            _context.Set<ConnectionBase>().Remove(connection);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> TestConnectionAsync(Guid id)
    {
        var connection = await GetByIdAsync(id);
        if (connection == null) return false;

        return connection switch
        {
            FileSystemConnection fsConn => await TestFileSystemConnectionAsync(fsConn),
            SftpConnection => true, // For now, always return true for SFTP - will be handled by the service layer
            _ => false
        };
    }

    private static async Task<bool> TestFileSystemConnectionAsync(FileSystemConnection connection)
    {
        return await Task.Run(() => Directory.Exists(connection.BasePath));
    }
}