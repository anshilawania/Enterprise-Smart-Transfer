using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.CLI;

public class Program
{
    public static async Task Main(string[] args)
    {
        // Configure Serilog
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .WriteTo.File("logs/smart-transfer-.txt", rollingInterval: RollingInterval.Day)
            .CreateLogger();

        try
        {
            Log.Information("Starting Enterprise SMaRT Transfer service...");

            var host = CreateHostBuilder(args).Build();

            // Handle CLI commands or run as service
            if (args.Length > 0)
            {
                await HandleCliCommands(args, host.Services);
            }
            else
            {
                Log.Information("Enterprise SMaRT Transfer service is starting on http://localhost:9876");
                await host.RunAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Enterprise SMaRT Transfer service terminated unexpectedly");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .UseWindowsService()
            .UseSystemd()
            .UseSerilog()
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseStartup<Startup>();
                webBuilder.UseUrls("http://localhost:9876");
            })
            .ConfigureServices(ConfigureServices);

    private static void ConfigureServices(HostBuilderContext context, IServiceCollection services)
    {
        // Add Entity Framework
        services.AddDbContext<SmartTransferDbContext>(options =>
            options.UseSqlite(context.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=smart_transfer.db"));

        // Add repositories
        services.AddScoped<IConnectionRepository, ConnectionRepository>();
        services.AddScoped<ITransferJobRepository, TransferJobRepository>();

        // Add core services
        services.AddScoped<IFileSystemClient, FileSystemClient>();
        services.AddScoped<ISftpClient, SftpClientWrapper>();
        services.AddScoped<ITransferService, TransferService>();
    }

    private static async Task HandleCliCommands(string[] args, IServiceProvider services)
    {
        var command = args[0].ToLower();

        switch (command)
        {
            case "test":
                await TestCommand(services);
                break;
            case "migrate":
                await MigrateCommand(services);
                break;
            case "list-jobs":
                await ListJobsCommand(services);
                break;
            case "run-job":
                if (args.Length > 1 && Guid.TryParse(args[1], out var jobId))
                {
                    await RunJobCommand(services, jobId);
                }
                else
                {
                    Console.WriteLine("Usage: run-job <job-id>");
                }
                break;
            default:
                ShowHelp();
                break;
        }
    }

    private static async Task TestCommand(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var connectionRepo = scope.ServiceProvider.GetRequiredService<IConnectionRepository>();
        
        Console.WriteLine("Testing connections...");
        var connections = await connectionRepo.GetAllAsync();
        
        foreach (var connection in connections)
        {
            var isConnected = await connectionRepo.TestConnectionAsync(connection.Id);
            Console.WriteLine($"{connection.Name}: {(isConnected ? "✓ Connected" : "✗ Failed")}");
        }
    }

    private static async Task MigrateCommand(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SmartTransferDbContext>();
        
        Console.WriteLine("Creating/updating database...");
        await dbContext.Database.EnsureCreatedAsync();
        Console.WriteLine("Database ready.");
    }

    private static async Task ListJobsCommand(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
        
        Console.WriteLine("Transfer Jobs:");
        var jobs = await jobRepo.GetAllAsync();
        
        foreach (var job in jobs)
        {
            var status = job.IsEnabled ? "Enabled" : "Disabled";
            Console.WriteLine($"- {job.Name} ({job.Id}) - {status}");
            Console.WriteLine($"  Source: {job.SourceConnection?.Name} -> Destination: {job.DestinationConnection?.Name}");
            Console.WriteLine($"  Last Run: {job.LastRunAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? "Never"} ({job.LastRunStatus})");
            Console.WriteLine();
        }
    }

    private static async Task RunJobCommand(IServiceProvider services, Guid jobId)
    {
        using var scope = services.CreateScope();
        var jobRepo = scope.ServiceProvider.GetRequiredService<ITransferJobRepository>();
        var transferService = scope.ServiceProvider.GetRequiredService<ITransferService>();
        
        var job = await jobRepo.GetByIdAsync(jobId);
        if (job == null)
        {
            Console.WriteLine($"Job {jobId} not found.");
            return;
        }

        Console.WriteLine($"Running job: {job.Name}");
        
        try
        {
            var result = await transferService.ExecuteTransferAsync(job);
            await jobRepo.UpdateLastRunAsync(jobId, DateTime.UtcNow, result.Status, result.ErrorMessage);
            
            Console.WriteLine($"Job completed: {result.Status}");
            if (result.Status == SMaRTTransfer.Data.Models.TransferStatus.Completed)
            {
                Console.WriteLine($"Files transferred: {result.FilesTransferred}");
                Console.WriteLine($"Total size: {result.FileSizeBytes:N0} bytes");
                Console.WriteLine($"Duration: {result.Duration}");
            }
            else if (!string.IsNullOrEmpty(result.ErrorMessage))
            {
                Console.WriteLine($"Error: {result.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Job failed: {ex.Message}");
            await jobRepo.UpdateLastRunAsync(jobId, DateTime.UtcNow, SMaRTTransfer.Data.Models.TransferStatus.Failed, ex.Message);
        }
    }

    private static void ShowHelp()
    {
        Console.WriteLine("Enterprise SMaRT Transfer CLI Commands:");
        Console.WriteLine("  test           - Test all connections");
        Console.WriteLine("  migrate        - Create/update database");
        Console.WriteLine("  list-jobs      - List all transfer jobs");
        Console.WriteLine("  run-job <id>   - Run a specific transfer job");
        Console.WriteLine("  (no args)      - Start web service");
    }
}
