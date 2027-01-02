using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

/// <summary>A phone telling the server where to send its push messages. <paramref name="App"/> is "Customer" or "Delivery".</summary>
public sealed record RegisterDeviceRequest(string? Token, string? App, string? Language = null);

public sealed record RemoveDeviceRequest(string? Token);

/// <summary>One message to show on a phone. <paramref name="Data"/> tells the app what to open.</summary>
/// <param name="ImageUrl">A picture for the notification (a full link a phone can open); null for none.</param>
public sealed record PushMessage(string Title, string Body, IReadOnlyDictionary<string, string> Data, string? ImageUrl = null);

public enum DeviceStatus { Succeeded, Forbidden, Invalid }

public sealed record DeviceResult(DeviceStatus Status, string? Message = null);

public interface IDeviceService
{
    Task<DeviceResult> RegisterAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default);
    Task<DeviceResult> RemoveAsync(RemoveDeviceRequest request, CancellationToken cancellationToken = default);
}

/// <summary>A notification waiting to be sent, with the account it is for.</summary>
public sealed record PendingPush(Notification Notification, Guid UserId);

public interface IPushStore
{
    /// <summary>Adds the address, or moves it to this account. An account keeps its <paramref name="keep"/> most recently seen phones.</summary>
    Task SaveDeviceAsync(Guid userId, string token, string app, string language, DateTime now, int keep, CancellationToken cancellationToken = default);
    /// <summary>Forgets the address, only if it is this account's.</summary>
    Task RemoveDeviceAsync(Guid userId, string token, CancellationToken cancellationToken = default);
    /// <summary>Forgets addresses the push service says no longer exist.</summary>
    Task RemoveDeadAsync(IReadOnlyCollection<string> tokens, CancellationToken cancellationToken = default);
    /// <summary>The phones of an active account for one app.</summary>
    Task<IReadOnlyList<DeviceToken>> DevicesAsync(Guid userId, string app, CancellationToken cancellationToken = default);
    /// <summary>Takes up to <paramref name="take"/> unsent notifications created since <paramref name="since"/>, oldest first. Two servers never take the same one.</summary>
    Task<IReadOnlyList<PendingPush>> ClaimAsync(DateTime since, DateTime now, int take, CancellationToken cancellationToken = default);
    /// <summary>Puts one back to be tried again.</summary>
    Task ReleaseAsync(Guid notificationId, CancellationToken cancellationToken = default);
}

/// <summary>The push service itself.</summary>
public interface IPushSender
{
    /// <summary>Sends to every address and returns the ones that no longer exist. Throws when nothing could be sent and trying later may work.</summary>
    Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default);
}

/// <summary>Told when an order is given to a delivery partner. Returns at once: sending happens in the background.</summary>
public interface IDeliveryAlerts
{
    void Assigned(Guid partnerId, Guid orderId, string orderNumber);

    /// <summary>An order is offered to this partner to accept or decline.</summary>
    void Offered(Guid partnerId, Guid orderId);
}
