using Microsoft.Extensions.Logging;
using Renci.SshNet;
using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Core.Services;

public class SftpClientWrapper : ISftpClient, IDisposable
{
    private readonly ILogger<SftpClientWrapper> _logger;
    private SftpClient? _sftpClient;
    private bool _disposed;

    public SftpClientWrapper(ILogger<SftpClientWrapper> logger)
    {
        _logger = logger;
    }

    public async Task ConnectAsync(SftpConnection connection)
    {
        try
        {
            _sftpClient?.Dispose();
            
            if (!string.IsNullOrEmpty(connection.PrivateKeyPath) && File.Exists(connection.PrivateKeyPath))
            {
                var keyFile = new PrivateKeyFile(connection.PrivateKeyPath);
                _sftpClient = new SftpClient(connection.Host, connection.Port, connection.Username, keyFile);
            }
            else
            {
                _sftpClient = new SftpClient(connection.Host, connection.Port, connection.Username, connection.Password);
            }

            await Task.Run(() => _sftpClient.Connect());
            
            _logger.LogInformation("Connected to SFTP server {Host}:{Port}", connection.Host, connection.Port);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to SFTP server {Host}:{Port}", connection.Host, connection.Port);
            throw;
        }
    }

    public async Task UploadFileAsync(string localFilePath, string remoteFilePath, IProgress<long>? progress = null)
    {
        if (_sftpClient == null || !_sftpClient.IsConnected)
            throw new InvalidOperationException("SFTP client is not connected");

        try
        {
            using var fileStream = new FileStream(localFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 1048576);
            
            await Task.Run(() =>
            {
                if (progress != null)
                {
                    _sftpClient.UploadFile(fileStream, remoteFilePath, canOverride: true, uploadCallback: uploaded => progress.Report((long)uploaded));
                }
                else
                {
                    _sftpClient.UploadFile(fileStream, remoteFilePath, canOverride: true);
                }
            });

            _logger.LogInformation("Uploaded file {LocalFile} to {RemoteFile}", localFilePath, remoteFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upload file {LocalFile} to {RemoteFile}", localFilePath, remoteFilePath);
            throw;
        }
    }

    public async Task UploadStreamAsync(Stream stream, string remoteFilePath, IProgress<long>? progress = null)
    {
        if (_sftpClient == null || !_sftpClient.IsConnected)
            throw new InvalidOperationException("SFTP client is not connected");

        try
        {
            await Task.Run(() =>
            {
                if (progress != null)
                {
                    _sftpClient.UploadFile(stream, remoteFilePath, canOverride: true, uploadCallback: uploaded => progress.Report((long)uploaded));
                }
                else
                {
                    _sftpClient.UploadFile(stream, remoteFilePath, canOverride: true);
                }
            });

            _logger.LogInformation("Uploaded stream to {RemoteFile}", remoteFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to upload stream to {RemoteFile}", remoteFilePath);
            throw;
        }
    }

    public async Task<bool> TestConnectionAsync(SftpConnection connection)
    {
        try
        {
            SftpClient? testClient = null;
            
            try
            {
                if (!string.IsNullOrEmpty(connection.PrivateKeyPath) && File.Exists(connection.PrivateKeyPath))
                {
                    var keyFile = new PrivateKeyFile(connection.PrivateKeyPath);
                    testClient = new SftpClient(connection.Host, connection.Port, connection.Username, keyFile);
                }
                else
                {
                    testClient = new SftpClient(connection.Host, connection.Port, connection.Username, connection.Password);
                }

                await Task.Run(() => testClient.Connect());
                
                if (testClient.IsConnected)
                {
                    testClient.Disconnect();
                    return true;
                }
                
                return false;
            }
            finally
            {
                testClient?.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to test SFTP connection to {Host}:{Port}", connection.Host, connection.Port);
            return false;
        }
    }

    public void Disconnect()
    {
        if (_sftpClient?.IsConnected == true)
        {
            _sftpClient.Disconnect();
            _logger.LogInformation("Disconnected from SFTP server");
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            Disconnect();
            _sftpClient?.Dispose();
            _disposed = true;
        }
    }
}