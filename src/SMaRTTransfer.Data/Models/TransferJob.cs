using System.ComponentModel.DataAnnotations;

namespace SMaRTTransfer.Data.Models;

public class TransferJob
{
    public Guid Id { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;
    
    public SourceType SourceType { get; set; }
    
    public Guid SourceConnectionId { get; set; }
    
    public Guid DestinationConnectionId { get; set; }
    
    [MaxLength(255)]
    public string FilePattern { get; set; } = string.Empty;
    
    [MaxLength(255)]
    public string DestinationFileName { get; set; } = string.Empty;
    
    public ScheduleType ScheduleType { get; set; }
    
    [MaxLength(100)]
    public string CronExpression { get; set; } = string.Empty;
    
    public bool IsEnabled { get; set; } = true;
    
    public DateTime CreatedAt { get; set; }
    
    public DateTime? LastRunAt { get; set; }
    
    public TransferStatus LastRunStatus { get; set; } = TransferStatus.Pending;
    
    [MaxLength(1000)]
    public string LastErrorMessage { get; set; } = string.Empty;
    
    // Navigation properties
    public ConnectionBase? SourceConnection { get; set; }
    public ConnectionBase? DestinationConnection { get; set; }
}

public enum SourceType
{
    FileSystem
}

public enum ScheduleType
{
    Manual,
    Hourly,
    Daily,
    Weekly,
    Monthly,
    WatchForChanges
}

public enum TransferStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}