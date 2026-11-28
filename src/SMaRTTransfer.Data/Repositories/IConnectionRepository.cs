using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data.Repositories;

public interface IConnectionRepository
{
    Task<List<ConnectionBase>> GetAllAsync();
    Task<ConnectionBase?> GetByIdAsync(Guid id);
    Task<T?> GetByIdAsync<T>(Guid id) where T : ConnectionBase;
    Task<List<T>> GetByTypeAsync<T>() where T : ConnectionBase;
    Task<ConnectionBase> CreateAsync(ConnectionBase connection);
    Task<ConnectionBase> UpdateAsync(ConnectionBase connection);
    Task DeleteAsync(Guid id);
    Task<bool> TestConnectionAsync(Guid id);
}