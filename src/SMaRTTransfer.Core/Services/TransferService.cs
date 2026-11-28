using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Core.Services;

public class TransferService : ITransferService
{
    private readonly ILogger<TransferService> _logger;
    private readonly SemaphoreSlim _concurrencySemaphore;
    private readonly IConnectionRepository _connectionRepository;
    private readonly IFileSystemClient _fileSystemClient;
    private readonly ISftpClient _sftpClient;
    private readonly ITransferLogService _transferLogService;

    public TransferService(
        ILogger<TransferService> logger, 
        IConfiguration config,
        IConnectionRepository connectionRepository,
        IFileSystemClient fileSystemClient,
        ISftpClient sftpClient,
        ITransferLogService transferLogService)
    {
        _logger = logger;
        _connectionRepository = connectionRepository;
        _fileSystemClient = fileSystemClient;
        _sftpClient = sftpClient;
        _transferLogService = transferLogService;
        
        var maxConcurrency = config.GetValue<int>("Transfer:MaxConcurrency", 5);
        _concurrencySemaphore = new SemaphoreSlim(maxConcurrency, maxConcurrency);
    }

    public async Task<TransferResult> ExecuteTransferAsync(TransferJob job, CancellationToken cancellationToken = default)
    {
        await _concurrencySemaphore.WaitAsync(cancellationToken);
        
        try
        {
            var result = new TransferResult 
            { 
                JobId = job.Id, 
                StartTime = DateTime.UtcNow,
                Status = TransferStatus.Running
            };
            
            _logger.LogInformation("Starting transfer job {JobName} ({JobId})", job.Name, job.Id);
            
            // Log the start of the transfer
            await _transferLogService.LogInformationAsync(
                $"Transfer job '{job.Name}' started", 
                transferJobId: job.Id, 
                jobName: job.Name,
                operation: "start");
            
            // Get source and destination connections
            var sourceConn = await _connectionRepository.GetByIdAsync(job.SourceConnectionId);
            var destConn = await _connectionRepository.GetByIdAsync(job.DestinationConnectionId);
            
            if (sourceConn == null)
            {
                await _transferLogService.LogErrorAsync(
                    $"Source connection {job.SourceConnectionId} not found",
                    transferJobId: job.Id,
                    jobName: job.Name,
                    operation: "validate");
                throw new InvalidOperationException($"Source connection {job.SourceConnectionId} not found");
            }
            if (destConn == null)
            {
                await _transferLogService.LogErrorAsync(
                    $"Destination connection {job.DestinationConnectionId} not found",
                    transferJobId: job.Id,
                    jobName: job.Name,
                    operation: "validate");
                throw new InvalidOperationException($"Destination connection {job.DestinationConnectionId} not found");
            }

            // Execute transfer based on source type
            switch (job.SourceType)
            {
                case SourceType.FileSystem:
                    result = await ExecuteFileTransferAsync(job, (FileSystemConnection)sourceConn, (SftpConnection)destConn, cancellationToken);
                    break;
                default:
                    throw new NotSupportedException($"Source type {job.SourceType} is not supported");
            }
            
            result.EndTime = DateTime.UtcNow;
            result.Duration = result.EndTime - result.StartTime;
            result.Status = TransferStatus.Completed;
            
            _logger.LogInformation("Completed transfer job {JobName} in {Duration}. Files transferred: {FilesTransferred}", 
                job.Name, result.Duration, result.FilesTransferred);

            // Log the completion of the transfer
            await _transferLogService.LogInformationAsync(
                $"Transfer job '{job.Name}' completed successfully. Files: {result.FilesTransferred}, Size: {result.FileSizeBytes} bytes", 
                transferJobId: job.Id, 
                jobName: job.Name,
                connectionId: destConn.Id,
                connectionName: destConn.Name,
                operation: "complete",
                duration: result.Duration);
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Transfer job {JobName} failed", job.Name);

            // Log the failure
            await _transferLogService.LogErrorAsync(
                $"Transfer job '{job.Name}' failed: {ex.Message}",
                ex,
                transferJobId: job.Id,
                jobName: job.Name,
                operation: "execute");

            return new TransferResult
            {
                JobId = job.Id,
                StartTime = DateTime.UtcNow,
                EndTime = DateTime.UtcNow,
                Status = TransferStatus.Failed,
                ErrorMessage = ex.Message
            };
        }
        finally
        {
            _concurrencySemaphore.Release();
            
            // Force garbage collection after transfer
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }

    private async Task<TransferResult> ExecuteFileTransferAsync(
        TransferJob job, 
        FileSystemConnection source, 
        SftpConnection destination, 
        CancellationToken cancellationToken)
    {
        var result = new TransferResult { JobId = job.Id, StartTime = DateTime.UtcNow };

        try
        {
            // Connect to SFTP
            await _transferLogService.LogInformationAsync(
                $"Connecting to SFTP server {destination.Host}:{destination.Port}",
                transferJobId: job.Id,
                jobName: job.Name,
                connectionId: destination.Id,
                connectionName: destination.Name,
                operation: "connect");
                
            await _sftpClient.ConnectAsync(destination);

            // Get files from source
            var pattern = string.IsNullOrEmpty(job.FilePattern) ? source.FilePattern : job.FilePattern;
            // Expand date/time tokens in pattern using UTC clock
            pattern = ProcessTemplateUtc(pattern);
            
            await _transferLogService.LogInformationAsync(
                $"Scanning for files in {source.BasePath} with pattern {pattern}",
                transferJobId: job.Id,
                jobName: job.Name,
                connectionId: source.Id,
                connectionName: source.Name,
                operation: "scan");
                
            var files = await _fileSystemClient.GetFilesAsync(source.BasePath, pattern, source.IncludeSubdirectories);
            
            var filesList = files.ToList();
            if (filesList.Count == 0)
            {
                var message = $"No files found in '{source.BasePath}' matching pattern '{pattern}'";
                _logger.LogError(message);
                await _transferLogService.LogErrorAsync(
                    message,
                    transferJobId: job.Id,
                    jobName: job.Name,
                    connectionId: source.Id,
                    connectionName: source.Name,
                    operation: "scan");
                throw new FileNotFoundException(message);
            }
            await _transferLogService.LogInformationAsync(
                $"Found {filesList.Count} files to transfer",
                transferJobId: job.Id,
                jobName: job.Name,
                operation: "scan");
            
            long totalSize = 0;
            long filesTransferred = 0;

            foreach (var filePath in filesList)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    var fileName = Path.GetFileName(filePath);
                    var remoteFilePath = Path.Combine(destination.RemoteBasePath, ProcessFileNameTemplate(job.DestinationFileName, fileName))
                        .Replace('\\', '/'); // Ensure Unix-style path separators

                    var fileSize = await _fileSystemClient.GetFileSizeAsync(filePath);
                    
                    _logger.LogDebug("Uploading file {FileName} ({Size} bytes)", fileName, fileSize);
                    
                    await _transferLogService.LogInformationAsync(
                        $"Starting upload of {fileName} ({fileSize} bytes)",
                        transferJobId: job.Id,
                        jobName: job.Name,
                        connectionId: destination.Id,
                        connectionName: destination.Name,
                        operation: "upload",
                        filePath: filePath,
                        fileSizeBytes: fileSize);
                    
                    var progress = new Progress<long>(uploaded =>
                    {
                        var progressPercent = (double)uploaded / fileSize * 100;
                        _logger.LogDebug("Upload progress for {FileName}: {Progress:F2}%", fileName, progressPercent);
                    });

                    await _sftpClient.UploadFileAsync(filePath, remoteFilePath, progress);
                    
                    totalSize += fileSize;
                    filesTransferred++;
                    
                    _logger.LogInformation("Successfully uploaded {FileName} to {RemotePath}", fileName, remoteFilePath);
                    
                    await _transferLogService.LogInformationAsync(
                        $"Successfully uploaded {fileName} to {remoteFilePath}",
                        transferJobId: job.Id,
                        jobName: job.Name,
                        connectionId: destination.Id,
                        connectionName: destination.Name,
                        operation: "upload",
                        filePath: filePath,
                        fileSizeBytes: fileSize);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to upload file {FilePath}", filePath);
                    
                    await _transferLogService.LogErrorAsync(
                        $"Failed to upload file {Path.GetFileName(filePath)}: {ex.Message}",
                        ex,
                        transferJobId: job.Id,
                        jobName: job.Name,
                        connectionId: destination.Id,
                        connectionName: destination.Name,
                        operation: "upload",
                        filePath: filePath);
                        
                    throw;
                }
            }

            result.FilesTransferred = filesTransferred;
            result.FileSizeBytes = totalSize;
            result.Status = TransferStatus.Completed;
            
            return result;
        }
        finally
        {
            _sftpClient.Disconnect();
        }
    }

    private static string ProcessFileNameTemplate(string template, string originalFileName)
    {
        if (string.IsNullOrEmpty(template))
            return originalFileName;

        var processed = ProcessTemplateUtc(template, originalFileName);

        return processed;
    }

    private static string ProcessTemplateUtc(string template, string? originalFileName = null)
    {
        var now = DateTime.UtcNow;
        var processed = template
            .Replace("{YYYY}", now.ToString("yyyy"))
            .Replace("{MM}", now.ToString("MM"))
            .Replace("{DD}", now.ToString("dd"))
            .Replace("{HH}", now.ToString("HH"))
            .Replace("{mm}", now.ToString("mm"))
            .Replace("{ss}", now.ToString("ss"));

        if (!string.IsNullOrEmpty(originalFileName))
        {
            processed = processed
                .Replace("{FILENAME}", Path.GetFileNameWithoutExtension(originalFileName))
                .Replace("{EXT}", Path.GetExtension(originalFileName));
        }

        return processed;
    }

    public async Task<bool> TestConnectionAsync(Guid connectionId)
    {
        var connection = await _connectionRepository.GetByIdAsync(connectionId);
        if (connection == null) 
        {
            await _transferLogService.LogErrorAsync(
                $"Connection {connectionId} not found for testing",
                connectionId: connectionId,
                operation: "test");
            return false;
        }

        try
        {
            await _transferLogService.LogInformationAsync(
                $"Testing connection '{connection.Name}'",
                connectionId: connectionId,
                connectionName: connection.Name,
                operation: "test");

            var result = connection switch
            {
                Data.Models.FileSystemConnection fsConn => await _fileSystemClient.TestConnectionAsync(fsConn.BasePath),
                Data.Models.SftpConnection sftpConn => await _sftpClient.TestConnectionAsync(sftpConn),
                _ => false
            };

            await _transferLogService.LogInformationAsync(
                $"Connection test for '{connection.Name}' {(result ? "succeeded" : "failed")}",
                connectionId: connectionId,
                connectionName: connection.Name,
                operation: "test");

            return result;
        }
        catch (Exception ex)
        {
            await _transferLogService.LogErrorAsync(
                $"Connection test for '{connection.Name}' failed: {ex.Message}",
                ex,
                connectionId: connectionId,
                connectionName: connection.Name,
                operation: "test");
            return false;
        }
    }
}