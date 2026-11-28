using System.ComponentModel.DataAnnotations;

namespace SMaRTTransfer.Data.Models;

public class SftpConnection : ConnectionBase
{
    [Required]
    [MaxLength(255)]
    public string Host { get; set; } = string.Empty;
    
    public int Port { get; set; } = 22;
    
    [Required]
    [MaxLength(255)]
    public string Username { get; set; } = string.Empty;
    
    [MaxLength(255)]
    public string Password { get; set; } = string.Empty; // Will be encrypted
    
    [MaxLength(500)]
    public string PrivateKeyPath { get; set; } = string.Empty;
    
    [MaxLength(500)]
    public string RemoteBasePath { get; set; } = "/";
    
    public SftpConnection()
    {
        Type = ConnectionType.Sftp;
    }
}