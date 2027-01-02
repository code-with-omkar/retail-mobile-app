using System.Threading.Channels;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;

namespace QuickCommerce.Api.Hosting;

/// <summary>Delivery alerts waiting to be sent, kept in memory: an alert lost on a restart is harmless, as the delivery is still in the list.</summary>
public sealed class PushQueue : IDeliveryAlerts
{
    private readonly Channel<(Guid Partner, Guid Order, string Number)> channel =
        Channel.CreateBounded<(Guid, Guid, string)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<(Guid Partner, Guid Order, string Number)> Waiting => channel.Reader;

    public void Assigned(Guid partnerId, Guid orderId, string orderNumber) => channel.Writer.TryWrite((partnerId, orderId, orderNumber));

    private readonly Channel<(Guid Partner, Guid Order)> offers =
        Channel.CreateBounded<(Guid, Guid)>(new BoundedChannelOptions(500) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<(Guid Partner, Guid Order)> WaitingOffers => offers.Reader;

    public void Offered(Guid partnerId, Guid orderId) => offers.Writer.TryWrite((partnerId, orderId));
}

/// <summary>Sends push messages: delivery alerts as they come, customers' notifications every few seconds. Runs only when Push:Mode is on.</summary>
public sealed class PushBackgroundService(IServiceScopeFactory scopes, PushQueue queue, PushSettings settings, ILogger<PushBackgroundService> log) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.WhenAll(NotificationsAsync(stoppingToken), DeliveriesAsync(stoppingToken), OffersAsync(stoppingToken));

    private async Task NotificationsAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.PollSeconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var (_, failure) = await scope.ServiceProvider.GetRequiredService<PushDispatcher>().SendWaitingAsync(stoppingToken);
                    if (failure is not null) log.LogError(failure, "Some push messages could not be sent; will try again");
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "Sending push messages failed; will try again");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task OffersAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var (partner, order) in queue.WaitingOffers.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<PushDispatcher>().DeliveryOfferedAsync(partner, order, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "A delivery offer alert could not be sent");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task DeliveriesAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var (partner, order, number) in queue.Waiting.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<PushDispatcher>().DeliveryAssignedAsync(partner, order, number, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogError(ex, "A delivery alert could not be sent");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
