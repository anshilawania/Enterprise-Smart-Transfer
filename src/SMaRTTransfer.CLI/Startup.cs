using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SMaRTTransfer.Core.Services;
using SMaRTTransfer.Data;
using SMaRTTransfer.Data.Repositories;

namespace SMaRTTransfer.CLI;

public class Startup
{
    public Startup(IConfiguration configuration)
    {
        Configuration = configuration;
    }

    public IConfiguration Configuration { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        // Add services to the container
        services.AddControllers();
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();

        // Add CORS
        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            });
        });

        // Add Entity Framework
        services.AddDbContext<SmartTransferDbContext>(options =>
            options.UseSqlite(Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=smart_transfer.db"));

        // Add repositories
        services.AddScoped<IConnectionRepository, ConnectionRepository>();
        services.AddScoped<ITransferJobRepository, TransferJobRepository>();

        // Add core services
        services.AddScoped<IFileSystemClient, FileSystemClient>();
        services.AddScoped<ISftpClient, SftpClientWrapper>();
        services.AddScoped<ITransferService, TransferService>();
    }

    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        // Configure the HTTP request pipeline
        if (env.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseCors();

        // Serve static files (for UI)
        app.UseStaticFiles();

        app.UseRouting();

        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
        });

        // Default route to serve the UI
        app.UseFileServer(new FileServerOptions
        {
            EnableDefaultFiles = true,
            DefaultFilesOptions = { DefaultFileNames = { "index.html" } }
        });

        // Ensure database is created
        using var scope = app.ApplicationServices.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SmartTransferDbContext>();
        dbContext.Database.EnsureCreated();
    }
}