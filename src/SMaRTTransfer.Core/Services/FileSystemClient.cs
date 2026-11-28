using Microsoft.Extensions.Logging;

namespace SMaRTTransfer.Core.Services;

public class FileSystemClient : IFileSystemClient
{
    private readonly ILogger<FileSystemClient> _logger;

    public FileSystemClient(ILogger<FileSystemClient> logger)
    {
        _logger = logger;
    }

    public async Task<IEnumerable<string>> GetFilesAsync(string basePath, string pattern, bool includeSubdirectories = false)
    {
        try
        {
            if (!Directory.Exists(basePath))
            {
                _logger.LogWarning("Directory does not exist: {BasePath}", basePath);
                return Enumerable.Empty<string>();
            }

            var searchOption = includeSubdirectories ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            
            return await Task.Run(() => 
                Directory.GetFiles(basePath, pattern, searchOption)
                    .ToList());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting files from {BasePath} with pattern {Pattern}", basePath, pattern);
            throw;
        }
    }

    public async Task<bool> FileExistsAsync(string filePath)
    {
        return await Task.Run(() => File.Exists(filePath));
    }

    public async Task<Stream> OpenReadAsync(string filePath)
    {
        return await Task.Run(() => new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1048576));
    }

    public async Task<long> GetFileSizeAsync(string filePath)
    {
        return await Task.Run(() => new FileInfo(filePath).Length);
    }

    public async Task<bool> TestConnectionAsync(string basePath)
    {
        try
        {
            return await Task.Run(() => Directory.Exists(basePath));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing file system connection to {BasePath}", basePath);
            return false;
        }
    }
}