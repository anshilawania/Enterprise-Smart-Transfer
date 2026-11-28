using System.ComponentModel.DataAnnotations;

namespace SMaRTTransfer.Data.Models;

public class FileSystemConnection : ConnectionBase
{
    [Required]
    [MaxLength(500)]
    public string BasePath { get; set; } = string.Empty;
    
    [MaxLength(255)]
    public string FilePattern { get; set; } = "*.*";
    
    public bool IncludeSubdirectories { get; set; } = false;
    
    public FileSystemConnection()
    {
        Type = ConnectionType.FileSystem;
    }
}