using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Core.Services;

public interface ISftpClient
{
    Task ConnectAsync(SftpConnection connection);
    Task UploadFileAsync(string localFilePath, string remoteFilePath, IProgress<long>? progress = null);
    Task UploadStreamAsync(Stream stream, string remoteFilePath, IProgress<long>? progress = null);
    Task<bool> TestConnectionAsync(SftpConnection connection);
    void Disconnect();
}