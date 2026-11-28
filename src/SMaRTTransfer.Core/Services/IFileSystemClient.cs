namespace SMaRTTransfer.Core.Services;

public interface IFileSystemClient
{
    Task<IEnumerable<string>> GetFilesAsync(string basePath, string pattern, bool includeSubdirectories = false);
    Task<bool> FileExistsAsync(string filePath);
    Task<Stream> OpenReadAsync(string filePath);
    Task<long> GetFileSizeAsync(string filePath);
    Task<bool> TestConnectionAsync(string basePath);
}