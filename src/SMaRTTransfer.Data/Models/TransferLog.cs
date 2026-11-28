using System.ComponentModel.DataAnnotations;

namespace SMaRTTransfer.Data.Models;

public class TransferLog
{
    public Guid Id { get; set; }
    
    public DateTime Timestamp { get; set; }
    
    public LogLevel Level { get; set; }
    
    [MaxLength(500)]
    public string Message { get; set; } = string.Empty;
    
    public Guid? TransferJobId { get; set; }
    
    [MaxLength(255)]
    public string? JobName { get; set; }
    
    public Guid? ConnectionId { get; set; }
    
    [MaxLength(255)]
    public string? ConnectionName { get; set; }
    
    [MaxLength(50)]
    public string? Operation { get; set; }
    
    [MaxLength(255)]
    public string? FilePath { get; set; }
    
    public long? FileSizeBytes { get; set; }
    
    public TimeSpan? Duration { get; set; }
    
    [MaxLength(1000)]
    public string? ErrorDetails { get; set; }
    
    [MaxLength(100)]
    public string Category { get; set; } = "Transfer";
    
    // Navigation properties
    public TransferJob? TransferJob { get; set; }
    public ConnectionBase? Connection { get; set; }
}

public enum LogLevel
{
    Trace = 0,
    Debug = 1,
    Information = 2,
    Warning = 3,
    Error = 4,
    Critical = 5
}