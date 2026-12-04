using HotSync.Models;
using HotSync.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Usage:
//   dotnet run                -> sync once and exit (use with Task Scheduler / Azure WebJob / cron)
//   dotnet run -- --watch     -> keep running and re-sync every Sync:IntervalMinutes

var builder = Host.CreateApplicationBuilder(args);//creates the .NET application host.

builder.Configuration.AddUserSecrets<Program>(optional: true);//This adds development secrets to the configuration system.

builder.Services.Configure<SharePointOptions>(builder.Configuration.GetSection("SharePoint"));//This connects the JSON configuration 
builder.Services.Configure<SyncOptions>(builder.Configuration.GetSection("Sync"));//sections to the C# model classes.
builder.Services.AddHttpClient<SharePointGraphClient>();//AddHttpClient: Creates an HTTP client for Microsoft Graph communication.
builder.Services.AddSingleton<SqlSyncService>();//AddSingleton: Registers one SqlSyncService instance for the application lifetime.

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILogger<Program>>();
var sp = host.Services.GetRequiredService<SharePointGraphClient>();
var sql = host.Services.GetRequiredService<SqlSyncService>();
var syncOpt = builder.Configuration.GetSection("Sync").Get<SyncOptions>() ?? new SyncOptions();

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

async Task<bool> RunOnceAsync()
{
    try
    {
        var items = await sp.GetItemsAsync(cts.Token);
        var r = await sql.SyncAsync(items, cts.Token);
        logger.LogInformation("Sync complete. SharePoint={Total} Inserted={Ins} Updated={Upd} Deleted={Del}",
            r.TotalFromSharePoint, r.Inserted, r.Updated, r.Deleted);
        return true;
    }
    catch (OperationCanceledException)
    {
        return true;
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Sync failed.");
        return false;
    }
}

if (!args.Contains("--watch"))
{
    return await RunOnceAsync() ? 0 : 1;
}

var interval = TimeSpan.FromMinutes(Math.Max(1, syncOpt.IntervalMinutes));
logger.LogInformation("Watch mode: syncing every {Minutes} min. Ctrl+C to stop.", interval.TotalMinutes);

using var timer = new PeriodicTimer(interval);
try
{
    do
    {
        await RunOnceAsync();
    } while (await timer.WaitForNextTickAsync(cts.Token));
}
catch (OperationCanceledException)
{
    logger.LogInformation("Stopped.");
}

return 0;
