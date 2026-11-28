using System.ComponentModel.DataAnnotations;

namespace SMaRTTransfer.Data.Models;

public abstract class ConnectionBase
{
    public Guid Id { get; set; }
    
    [Required]
    [MaxLength(255)]
    public string Name { get; set; } = string.Empty;
    
    public ConnectionType Type { get; set; }
    
    public DateTime CreatedAt { get; set; }
    
    public bool IsActive { get; set; } = true;
}

public enum ConnectionType
{
    FileSystem,
    Sftp
}