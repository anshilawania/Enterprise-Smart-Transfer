using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using System.IO;
using Microsoft.Extensions.Logging;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data;
using SMaRTTransfer.Data.Repositories;
using System.Diagnostics;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Trace);
// Ensure verbose logs for SchedulerService are always shown (including Trace)
builder.Logging.AddFilter((category, level) =>
    category == typeof(SchedulerService).FullName || level >= LogLevel.Information);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add Entity Framework with a per-user default DB path so published zips are fresh
builder.Services.AddDbContext<SmartTransferDbContext>(options =>
{
    var configuredConnection = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(configuredConnection))
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appDataFolder = Path.Combine(localAppData, "SMaRTTransfer");
        Directory.CreateDirectory(appDataFolder);
        var defaultDbPath = Path.Combine(appDataFolder, "smart_transfer.db");
        configuredConnection = $"Data Source={defaultDbPath}";
    }
    options.UseSqlite(configuredConnection);
});

// Add repositories
builder.Services.AddScoped<IConnectionRepository, ConnectionRepository>();
builder.Services.AddScoped<ITransferJobRepository, TransferJobRepository>();
builder.Services.AddScoped<ITransferLogRepository, TransferLogRepository>();

// Add core services
builder.Services.AddScoped<IFileSystemClient, FileSystemClient>();
builder.Services.AddScoped<ISftpClient, SftpClientWrapper>();
builder.Services.AddScoped<ITransferService, TransferService>();
builder.Services.AddScoped<ITransferLogService, TransferLogService>();

// Add hosted services
builder.Services.AddHostedService<FileWatcherService>();
builder.Services.AddHostedService<SchedulerService>();

// Use default Kestrel configuration (from appsettings) for binding

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();

// Serve static files (for UI)
app.UseStaticFiles();

app.UseRouting();

app.MapControllers();

// Default route to serve the UI
app.MapFallbackToFile("index.html");

// Ensure database is created
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SmartTransferDbContext>();
    dbContext.Database.EnsureCreated();
}

// Open default browser once the app starts listening
app.Lifetime.ApplicationStarted.Register(() =>
{
    try
    {
        var addresses = app.Services.GetService<IServer>()?.Features.Get<IServerAddressesFeature>()?.Addresses;
        var configuredUrl = app.Configuration["Kestrel:Endpoints:Http:Url"];
        var url = addresses?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(url))
        {
            url = !string.IsNullOrWhiteSpace(configuredUrl) ? configuredUrl : "http://localhost:9876";
        }

        Console.WriteLine($"SMaRTTransfer listening on {url}");

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(1500);
                // Use the Windows 'start' verb via cmd for better reliability
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd",
                    Arguments = $"/c start \"\" \"{url}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
            catch
            {
                // Swallow exceptions from attempting to open the browser
            }
        });
    }
    catch
    {
        // Swallow exceptions from attempting to open the browser
    }
});

app.Run();
