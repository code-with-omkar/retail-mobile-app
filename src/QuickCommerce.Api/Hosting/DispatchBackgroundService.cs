using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Hosting;

/// <summary>
/// Every few seconds, offers ready orders to the nearest free on-duty partner and closes offers that ran out of time. Does nothing while dispatch is
/// switched off in the portal. Safe on several servers: an offer is accepted with one conditional update, and a failure is logged and tried again.
/// </summary>
public sealed class DispatchBackgroundService(IServiceScopeFactory scopes, ILogger<DispatchBackgroundService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var offered = await scope.ServiceProvider.GetRequiredService<IDispatchService>().RunAsync(stoppingToken);
                    if (offered > 0) log.LogInformation("Offered {Count} order(s) to delivery partners", offered);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Delivery dispatch failed; will try again");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
        }
    }
}
