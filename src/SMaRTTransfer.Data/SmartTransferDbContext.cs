using Microsoft.EntityFrameworkCore;
using SMaRTTransfer.Data.Models;

namespace SMaRTTransfer.Data;

public class SmartTransferDbContext : DbContext
{
    public SmartTransferDbContext(DbContextOptions<SmartTransferDbContext> options) : base(options) { }

    public DbSet<TransferJob> TransferJobs => Set<TransferJob>();
    public DbSet<FileSystemConnection> FileSystemConnections => Set<FileSystemConnection>();
    public DbSet<SftpConnection> SftpConnections => Set<SftpConnection>();
    public DbSet<TransferLog> TransferLogs => Set<TransferLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure table names
        modelBuilder.Entity<TransferJob>().ToTable("TransferJobs");
        modelBuilder.Entity<TransferLog>().ToTable("TransferLogs");

        // Configure ConnectionBase hierarchy (TPH - Table Per Hierarchy)
        // All connection types will be stored in the same "Connections" table
        modelBuilder.Entity<ConnectionBase>()
            .ToTable("Connections")
            .HasDiscriminator<ConnectionType>("Type")
            .HasValue<FileSystemConnection>(ConnectionType.FileSystem)
            .HasValue<SftpConnection>(ConnectionType.Sftp);

        // Configure TransferJob relationships
        modelBuilder.Entity<TransferJob>()
            .HasOne(tj => tj.SourceConnection)
            .WithMany()
            .HasForeignKey(tj => tj.SourceConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<TransferJob>()
            .HasOne(tj => tj.DestinationConnection)
            .WithMany()
            .HasForeignKey(tj => tj.DestinationConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure TransferLog relationships
        modelBuilder.Entity<TransferLog>()
            .HasOne(tl => tl.TransferJob)
            .WithMany()
            .HasForeignKey(tl => tl.TransferJobId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<TransferLog>()
            .HasOne(tl => tl.Connection)
            .WithMany()
            .HasForeignKey(tl => tl.ConnectionId)
            .OnDelete(DeleteBehavior.SetNull);

        // Configure indexes for better query performance
        modelBuilder.Entity<TransferLog>()
            .HasIndex(tl => tl.Timestamp);

        modelBuilder.Entity<TransferLog>()
            .HasIndex(tl => new { tl.TransferJobId, tl.Timestamp });

        modelBuilder.Entity<TransferLog>()
            .HasIndex(tl => new { tl.Level, tl.Timestamp });

        // Seed some default data
        SeedData(modelBuilder);
    }

    private static void SeedData(ModelBuilder modelBuilder)
    {
        var fileSystemConnectionId = Guid.NewGuid();
        var sftpConnectionId = Guid.NewGuid();

        // Seed FileSystem connection
        modelBuilder.Entity<FileSystemConnection>().HasData(new FileSystemConnection
        {
            Id = fileSystemConnectionId,
            Name = "Local File System",
            BasePath = "/data",
            FilePattern = "*.*",
            IncludeSubdirectories = false,
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        });

        // Seed SFTP connection
        modelBuilder.Entity<SftpConnection>().HasData(new SftpConnection
        {
            Id = sftpConnectionId,
            Name = "Default SFTP Server",
            Host = "sftp.example.com",
            Port = 22,
            Username = "user",
            Password = "",
            RemoteBasePath = "/uploads",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        });
    }
}