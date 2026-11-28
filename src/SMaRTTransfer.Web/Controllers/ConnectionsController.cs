using Microsoft.AspNetCore.Mvc;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data.Models;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.Web.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ConnectionsController : ControllerBase
{
    private readonly IConnectionRepository _connectionRepository;
    private readonly ITransferService _transferService;
    private readonly ILogger<ConnectionsController> _logger;

    public ConnectionsController(IConnectionRepository connectionRepository, ITransferService transferService, ILogger<ConnectionsController> logger)
    {
        _connectionRepository = connectionRepository;
        _transferService = transferService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<List<ConnectionBase>>> GetConnections()
    {
        try
        {
            var connections = await _connectionRepository.GetAllAsync();
            return Ok(connections);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving connections");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ConnectionBase>> GetConnection(Guid id)
    {
        try
        {
            var connection = await _connectionRepository.GetByIdAsync(id);
            if (connection == null)
                return NotFound();

            return Ok(connection);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving connection {ConnectionId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("filesystem")]
    public async Task<ActionResult<List<FileSystemConnection>>> GetFileSystemConnections()
    {
        try
        {
            var connections = await _connectionRepository.GetByTypeAsync<FileSystemConnection>();
            return Ok(connections);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving filesystem connections");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("sftp")]
    public async Task<ActionResult<List<SftpConnection>>> GetSftpConnections()
    {
        try
        {
            var connections = await _connectionRepository.GetByTypeAsync<SftpConnection>();
            return Ok(connections);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving SFTP connections");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("filesystem")]
    public async Task<ActionResult<FileSystemConnection>> CreateFileSystemConnection([FromBody] CreateFileSystemConnectionRequest request)
    {
        try
        {
            var connection = new FileSystemConnection
            {
                Name = request.Name,
                BasePath = request.BasePath,
                FilePattern = request.FilePattern ?? "*.*",
                IncludeSubdirectories = request.IncludeSubdirectories
            };

            var created = await _connectionRepository.CreateAsync(connection);
            return CreatedAtAction(nameof(GetConnection), new { id = created.Id }, created);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating filesystem connection");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("sftp")]
    public async Task<ActionResult<SftpConnection>> CreateSftpConnection([FromBody] CreateSftpConnectionRequest request)
    {
        try
        {
            var connection = new SftpConnection
            {
                Name = request.Name,
                Host = request.Host,
                Port = request.Port,
                Username = request.Username,
                Password = request.Password,
                PrivateKeyPath = request.PrivateKeyPath ?? string.Empty,
                RemoteBasePath = request.RemoteBasePath ?? "/"
            };

            var created = await _connectionRepository.CreateAsync(connection);
            return CreatedAtAction(nameof(GetConnection), new { id = created.Id }, created);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating SFTP connection");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ConnectionBase>> UpdateConnection(Guid id, [FromBody] ConnectionBase connection)
    {
        try
        {
            if (id != connection.Id)
                return BadRequest("ID mismatch");

            var existing = await _connectionRepository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();

            var updated = await _connectionRepository.UpdateAsync(connection);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating connection {ConnectionId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPut("filesystem/{id}")]
    public async Task<ActionResult<FileSystemConnection>> UpdateFileSystemConnection(Guid id, [FromBody] UpdateFileSystemConnectionRequest request)
    {
        try
        {
            var existing = await _connectionRepository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();
            
            if (existing is not FileSystemConnection fsConnection)
                return BadRequest("Connection is not a file system connection");

            fsConnection.Name = request.Name;
            fsConnection.BasePath = request.BasePath;
            fsConnection.FilePattern = request.FilePattern ?? "*.*";
            fsConnection.IncludeSubdirectories = request.IncludeSubdirectories;

            var updated = await _connectionRepository.UpdateAsync(fsConnection);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating filesystem connection {ConnectionId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPut("sftp/{id}")]
    public async Task<ActionResult<SftpConnection>> UpdateSftpConnection(Guid id, [FromBody] UpdateSftpConnectionRequest request)
    {
        try
        {
            var existing = await _connectionRepository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();
            
            if (existing is not SftpConnection sftpConnection)
                return BadRequest("Connection is not an SFTP connection");

            sftpConnection.Name = request.Name;
            sftpConnection.Host = request.Host;
            sftpConnection.Port = request.Port;
            sftpConnection.Username = request.Username;
            sftpConnection.Password = request.Password;
            sftpConnection.PrivateKeyPath = request.PrivateKeyPath ?? string.Empty;
            sftpConnection.RemoteBasePath = request.RemoteBasePath ?? "/";

            var updated = await _connectionRepository.UpdateAsync(sftpConnection);
            return Ok(updated);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating SFTP connection {ConnectionId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult> DeleteConnection(Guid id)
    {
        try
        {
            var existing = await _connectionRepository.GetByIdAsync(id);
            if (existing == null)
                return NotFound();

            await _connectionRepository.DeleteAsync(id);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting connection {ConnectionId}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("{id}/test")]
    public async Task<ActionResult<TestConnectionResponse>> TestConnection(Guid id)
    {
        try
        {
            var isConnected = await _transferService.TestConnectionAsync(id);
            return Ok(new TestConnectionResponse { IsConnected = isConnected });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing connection {ConnectionId}", id);
            return Ok(new TestConnectionResponse { IsConnected = false, ErrorMessage = ex.Message });
        }
    }
}

public class CreateFileSystemConnectionRequest
{
    public string Name { get; set; } = string.Empty;
    public string BasePath { get; set; } = string.Empty;
    public string? FilePattern { get; set; }
    public bool IncludeSubdirectories { get; set; }
}

public class CreateSftpConnectionRequest
{
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? PrivateKeyPath { get; set; }
    public string? RemoteBasePath { get; set; }
}

public class UpdateFileSystemConnectionRequest
{
    public string Name { get; set; } = string.Empty;
    public string BasePath { get; set; } = string.Empty;
    public string? FilePattern { get; set; }
    public bool IncludeSubdirectories { get; set; }
}

public class UpdateSftpConnectionRequest
{
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? PrivateKeyPath { get; set; }
    public string? RemoteBasePath { get; set; }
}

public class TestConnectionResponse
{
    public bool IsConnected { get; set; }
    public string? ErrorMessage { get; set; }
}