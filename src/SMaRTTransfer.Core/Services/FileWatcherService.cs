using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Core.Services;

public class FileWatcherService : BackgroundService
{
    private readonly ILogger<FileWatcherService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly Dictionary<Guid, FileSystemWatcher> _watchers = new();
    private readonly Dictionary<Guid, DateTime> _lastRunTimes = new();
    // Store the original file patterns for each job
    private readonly Dictionary<Guid, string> _jobFilePatterns = new();

    public FileWatcherService(ILogger<FileWatcherService> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("File Watcher Service started");

        // Initial refresh so watchers are active immediately
        try
        {
            await RefreshWatchers();
        }
        catch (Exception initEx)
        {
            _logger.LogError(initEx, "Error during initial watcher refresh");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RefreshWatchers();
                // Poll a bit more frequently so newly saved jobs start watching sooner
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in file watcher service");
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
        }

        _logger.LogInformation("File Watcher Service stopped");
    }

    private async Task RefreshWatchers()
    {
        using var scope = _scopeFactory.CreateScope();
        var transferJobRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
        var connectionRepository = scope.ServiceProvider.GetRequiredService<IConnectionRepository>();

        var watchJobs = await transferJobRepository.GetByScheduleTypeAsync(ScheduleType.WatchForChanges);
        var activeJobIds = watchJobs.Where(j => j.IsEnabled).Select(j => j.Id).ToHashSet();

        // Remove watchers for jobs that are no longer active
        var toRemove = _watchers.Keys.Except(activeJobIds).ToList();
        foreach (var jobId in toRemove)
        {
            RemoveWatcher(jobId);
        }

        // Add or update watchers for active jobs
        foreach (var job in watchJobs.Where(j => j.IsEnabled))
        {
            if (!_watchers.ContainsKey(job.Id))
            {
                var sourceConnection = await connectionRepository.GetByIdAsync(job.SourceConnectionId);
                if (sourceConnection is FileSystemConnection fsConnection)
                {
                    AddWatcher(job, fsConnection);
                }
            }
        }
    }

    private void AddWatcher(TransferJob job, FileSystemConnection sourceConnection)
    {
        try
        {
            if (!Directory.Exists(sourceConnection.BasePath))
            {
                _logger.LogWarning("Source path {Path} does not exist for job {JobName}", sourceConnection.BasePath, job.Name);
                return;
            }

            // Store the original file pattern for this job
            var originalPattern = job.FilePattern ?? sourceConnection.FilePattern ?? "*.*";
            _jobFilePatterns[job.Id] = originalPattern;

            // Create a broader filter pattern that will catch files with date stamps
            var watcherFilter = CreateWatcherFilter(originalPattern);

            var watcher = new FileSystemWatcher(sourceConnection.BasePath)
            {
                Filter = watcherFilter,
                IncludeSubdirectories = sourceConnection.IncludeSubdirectories,
                NotifyFilter = NotifyFilters.CreationTime | NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                InternalBufferSize = 64 * 1024 // increase buffer to reduce missed events on bursts
            };

            watcher.Created += (sender, e) => OnFileChanged(job.Id, e.FullPath, "Created");
            watcher.Changed += (sender, e) => OnFileChanged(job.Id, e.FullPath, "Changed");
            watcher.Renamed += (sender, e) => OnFileChanged(job.Id, e.FullPath, "Renamed");
            watcher.Error += (sender, e) => _logger.LogWarning("File system watcher error for job {JobName}: {Error}", job.Name, e.GetException()?.Message);

            watcher.EnableRaisingEvents = true;
            _watchers[job.Id] = watcher;
            _lastRunTimes[job.Id] = DateTime.UtcNow;

            _logger.LogInformation("Started file watcher for job {JobName} watching {Path} with filter {Filter} (original pattern: {OriginalPattern})", 
                job.Name, sourceConnection.BasePath, watcherFilter, originalPattern);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create file watcher for job {JobName}", job.Name);
        }
    }

    private void RemoveWatcher(Guid jobId)
    {
        if (_watchers.TryGetValue(jobId, out var watcher))
        {
            watcher.Dispose();
            _watchers.Remove(jobId);
            _lastRunTimes.Remove(jobId);
            _jobFilePatterns.Remove(jobId);
            _logger.LogInformation("Removed file watcher for job {JobId}", jobId);
        }
    }

    private void OnFileChanged(Guid jobId, string filePath, string changeType)
    {
        // Debounce: only trigger if enough time has passed since last run
        if (_lastRunTimes.TryGetValue(jobId, out var lastRun) && 
            DateTime.UtcNow - lastRun < TimeSpan.FromSeconds(10))
        {
            _logger.LogTrace("Debounced change {ChangeType} for {FilePath} on job {JobId}", changeType, filePath, jobId);
            return;
        }

        // Check if the file matches the original pattern
        if (!_jobFilePatterns.TryGetValue(jobId, out var originalPattern))
        {
            _logger.LogWarning("No file pattern found for job {JobId}", jobId);
            return;
        }

        var fileName = Path.GetFileName(filePath);
        var processedPattern = ProcessTemplateUtc(originalPattern);
        
        // Convert the processed pattern to a regex pattern for matching
        var regexPattern = ConvertPatternToRegex(processedPattern);
        
        if (!System.Text.RegularExpressions.Regex.IsMatch(fileName, regexPattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            _logger.LogTrace("File {FileName} does not match pattern {Pattern} for job {JobId}", fileName, processedPattern, jobId);
            return;
        }

        _lastRunTimes[jobId] = DateTime.UtcNow;

        _logger.LogInformation("File {ChangeType}: {FilePath} matches pattern {Pattern} for job {JobId}", changeType, filePath, processedPattern, jobId);

        // Execute transfer job in background
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var transferJobRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                var transferService = scope.ServiceProvider.GetRequiredService<ITransferService>();

                var job = await transferJobRepository.GetByIdAsync(jobId);
                if (job != null && job.IsEnabled)
                {
                    _logger.LogInformation("Executing transfer job {JobName} due to file change", job.Name);
                    
                    await transferJobRepository.UpdateLastRunAsync(jobId, DateTime.UtcNow, TransferStatus.Running, null);
                    
                    var result = await transferService.ExecuteTransferAsync(job);
                    
                    await transferJobRepository.UpdateLastRunAsync(jobId, DateTime.UtcNow, result.Status, result.ErrorMessage);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error executing transfer job {JobId} on file change", jobId);
                
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var transferJobRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                    await transferJobRepository.UpdateLastRunAsync(jobId, DateTime.UtcNow, TransferStatus.Failed, ex.Message);
                }
                catch (Exception updateEx)
                {
                    _logger.LogError(updateEx, "Failed to update job status after error for job {JobId}", jobId);
                }
            }
        });
    }

    /// <summary>
    /// Creates a broader filter pattern for the FileSystemWatcher that will catch files with date stamps
    /// </summary>
    private static string CreateWatcherFilter(string originalPattern)
    {
        if (string.IsNullOrEmpty(originalPattern) || originalPattern == "*.*")
            return "*.*";

        // If the pattern contains date stamp tokens, create a broader pattern
        if (originalPattern.Contains("{YYYY}") || originalPattern.Contains("{MM}") || originalPattern.Contains("{DD}") ||
            originalPattern.Contains("{HH}") || originalPattern.Contains("{mm}") || originalPattern.Contains("{ss}"))
        {
            // Extract the file extension if present
            var extension = Path.GetExtension(originalPattern);
            if (!string.IsNullOrEmpty(extension))
            {
                return $"*{extension}";
            }
            
            // If no extension, use a broader pattern based on the prefix
            var prefix = originalPattern.Split('{')[0];
            if (!string.IsNullOrEmpty(prefix))
            {
                return $"{prefix}*";
            }
        }

        // For patterns without date stamps, use the original pattern
        return originalPattern;
    }

    /// <summary>
    /// Converts a file pattern to a regex pattern for matching
    /// </summary>
    private static string ConvertPatternToRegex(string pattern)
    {
        // Escape special regex characters except for wildcards
        var regexPattern = System.Text.RegularExpressions.Regex.Escape(pattern);
        
        // Convert wildcards to regex patterns
        regexPattern = regexPattern.Replace("\\*", ".*").Replace("\\?", ".");
        
        // Add start and end anchors
        return $"^{regexPattern}$";
    }

    /// <summary>
    /// Processes date/time tokens in a template using UTC clock (same as TransferService)
    /// </summary>
    private static string ProcessTemplateUtc(string template)
    {
        var now = DateTime.UtcNow;
        var processed = template
            .Replace("{YYYY}", now.ToString("yyyy"))
            .Replace("{MM}", now.ToString("MM"))
            .Replace("{DD}", now.ToString("dd"))
            .Replace("{HH}", now.ToString("HH"))
            .Replace("{mm}", now.ToString("mm"))
            .Replace("{ss}", now.ToString("ss"));

        return processed;
    }
}