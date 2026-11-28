namespace SMaRTTransfer.Data.Models;

public class TransferResult
{
    public Guid JobId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public TimeSpan Duration { get; set; }
    public TransferStatus Status { get; set; }
    public long FilesTransferred { get; set; }
    public long FileSizeBytes { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
}