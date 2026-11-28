using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Core.Services;

/// <summary>
/// Background scheduler that evaluates simple 5-field cron expressions
/// (minute hour day-of-month month day-of-week) and triggers eligible jobs.
/// Currently supports numeric values and '*' only, which matches what the UI generates.
/// </summary>
public sealed class SchedulerService : BackgroundService
{
    private readonly ILogger<SchedulerService> _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    // Tracks the last minute a given job was triggered to avoid duplicate runs within the same minute
    private readonly Dictionary<Guid, DateTime> _lastTriggeredUtcByJob = new();

    public SchedulerService(ILogger<SchedulerService> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Scheduler Service started");

        // Poll frequently enough to catch minute boundaries shortly after edits
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CheckAndTriggerDueJobsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in scheduler service loop");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                // Ignored on shutdown
            }
        }

        _logger.LogInformation("Scheduler Service stopped");
    }

    private async Task CheckAndTriggerDueJobsAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var jobRepository = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
        var transferService = scope.ServiceProvider.GetRequiredService<ITransferService>();

        // Only consider enabled jobs with Weekly or Monthly schedules
        var jobs = await jobRepository.GetActiveJobsAsync();
        var candidateJobs = jobs.Where(j =>
            (j.ScheduleType == ScheduleType.Weekly || j.ScheduleType == ScheduleType.Monthly || j.ScheduleType == ScheduleType.Daily || j.ScheduleType == ScheduleType.Hourly)
            && !string.IsNullOrWhiteSpace(j.CronExpression))
            .ToList();

        var nowUtc = DateTime.UtcNow;

        _logger.LogDebug("Scheduler tick utc={Utc} - evaluating {Count} candidate jobs", nowUtc, candidateJobs.Count);

        // Allow a small lookback so newly saved jobs can still trigger if their cron minute just passed
        const int lookbackMinutes = 3;

        foreach (var job in candidateJobs)
        {
            if (stoppingToken.IsCancellationRequested) break;

            try
            {
                var triggered = false;

                for (var i = 0; i <= lookbackMinutes && !triggered; i++)
                {
                    var candidateUtc = nowUtc.AddMinutes(-i);

                    // Evaluate cron strictly against UTC time
                    var utcMatch = CronMatchesAt(job.CronExpression!, candidateUtc);

                    if (!utcMatch)
                    {
                        if (i == 0)
                            _logger.LogTrace("No cron match for job {JobName} ({Cron}) at utc={UtcMinute}", job.Name, job.CronExpression, candidateUtc.ToString("yyyy-MM-dd HH:mm"));
                        continue;
                    }

                    _logger.LogInformation("Cron match for job {JobName} ({Cron}) at UTC minute={Minute} (lookback {Lookback}m)", job.Name, job.CronExpression, candidateUtc.ToString("yyyy-MM-dd HH:mm"), i);

                    // Prevent multiple executions in the same (UTC) minute
                    var minuteKeyUtc = new DateTime(candidateUtc.Year, candidateUtc.Month, candidateUtc.Day, candidateUtc.Hour, candidateUtc.Minute, 0, DateTimeKind.Utc);
                    if (_lastTriggeredUtcByJob.TryGetValue(job.Id, out var lastUtc) && lastUtc == minuteKeyUtc)
                    {
                        _logger.LogTrace("Job {JobName} already triggered for UTC minute {Minute}", job.Name, minuteKeyUtc);
                        triggered = true; // treat as handled for this loop
                        break;
                    }

                    _lastTriggeredUtcByJob[job.Id] = minuteKeyUtc;
                    triggered = true;

                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            using var innerScope = _scopeFactory.CreateScope();
                            var innerJobs = innerScope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                            var innerService = innerScope.ServiceProvider.GetRequiredService<ITransferService>();

                            // Re-fetch the job in this scope
                            var fresh = await innerJobs.GetByIdAsync(job.Id);
                            if (fresh == null || !fresh.IsEnabled) return;

                            await innerJobs.UpdateLastRunAsync(job.Id, DateTime.UtcNow, TransferStatus.Running, null);
                            var result = await innerService.ExecuteTransferAsync(fresh);
                            await innerJobs.UpdateLastRunAsync(job.Id, DateTime.UtcNow, result.Status, result.ErrorMessage);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogError(ex, "Scheduled execution failed for job {JobId}", job.Id);
                            try
                            {
                                using var errorScope = _scopeFactory.CreateScope();
                                var repo = errorScope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
                                await repo.UpdateLastRunAsync(job.Id, DateTime.UtcNow, TransferStatus.Failed, ex.Message);
                            }
                            catch (Exception updateEx)
                            {
                                _logger.LogError(updateEx, "Failed to update status after scheduled error for job {JobId}", job.Id);
                            }
                        }
                    }, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluating schedule for job {JobId}", job.Id);
            }
        }
    }

    private static bool CronMatchesAt(string cron, DateTime moment)
    {
        // Expect 5 fields: m h dom mon dow
        var parts = cron.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 5) return false;

        var minute = parts[0];
        var hour = parts[1];
        var dayOfMonth = parts[2];
        var month = parts[3];
        var dayOfWeek = parts[4];

        // Support union semantics: if both DOM and DOW are specific, trigger when either matches (standard cron behavior varies; we choose OR to be user-friendly)
        var timeMatches = FieldMatches(minute, moment.Minute) && FieldMatches(hour, moment.Hour) && FieldMatches(month, moment.Month);
        if (!timeMatches) return false;

        var domIsWildcard = dayOfMonth == "*";
        var dowIsWildcard = dayOfWeek == "*";

        if (domIsWildcard && dowIsWildcard)
        {
            return true;
        }

        var domMatches = FieldMatches(dayOfMonth, moment.Day);
        var dowMatches = DayOfWeekMatches(dayOfWeek, moment.DayOfWeek);

        return domIsWildcard ? dowMatches : dowIsWildcard ? domMatches : (domMatches || dowMatches);
    }

    private static bool FieldMatches(string field, int value)
    {
        if (field == "*") return true;
        // Support single numeric values only (as generated by UI)
        if (int.TryParse(field, out var n)) return n == value;
        return false;
    }

    private static bool DayOfWeekMatches(string field, DayOfWeek dow)
    {
        if (field == "*") return true;
        if (!int.TryParse(field, out var n)) return false;
        // Cron: 0 or 7 = Sunday, 1=Mon...6=Sat
        var cronDow = n == 7 ? 0 : n;
        var current = dow == DayOfWeek.Sunday ? 0 : (int)dow;
        return cronDow == current;
    }
}


