using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>The Push section (see docs/CONFIGURATION.md). Off sends nothing; Log writes what would be sent (never in Production).</summary>
public sealed class PushSettings
{
    public const string SectionName = "Push";
    public const string Off = "Off";
    public const string Log = "Log";
    public const string Firebase = "Firebase";

    public string Mode { get; set; } = Off;
    /// <summary>How often waiting messages are looked for.</summary>
    public int PollSeconds { get; set; } = 10;
    /// <summary>A notification older than this is not pushed any more (it is still in the app's list).</summary>
    public int MaxAgeMinutes { get; set; } = 30;
    public FirebaseKeySettings FirebaseKey { get; set; } = new();
    /// <summary>The public address pictures are served from (for example https://api.example.com), put in front of an offer's /media picture. Blank: pictures are not sent with push messages.</summary>
    public string ImageBaseUrl { get; set; } = string.Empty;
    /// <summary>The colour of the small icon on a notification (the brand yellow).</summary>
    public string AccentColor { get; set; } = "#FFD400";

    public bool IsOn => !string.Equals(Mode, Off, StringComparison.OrdinalIgnoreCase);

    public void Validate(bool production)
    {
        Mode = new[] { Off, Log, Firebase }.FirstOrDefault(known => string.Equals(known, Mode, StringComparison.OrdinalIgnoreCase))
            ?? throw Invalid("Mode must be Off, Log or Firebase.");
        if (production && Mode == Log) throw Invalid("Mode Log is for development only.");
        if (PollSeconds is < 2 or > 300) throw Invalid("PollSeconds must be between 2 and 300.");
        if (MaxAgeMinutes is < 1 or > 1440) throw Invalid("MaxAgeMinutes must be between 1 and 1440.");
        if (!string.IsNullOrWhiteSpace(ImageBaseUrl) && !(Uri.TryCreate(ImageBaseUrl, UriKind.Absolute, out var images) && images.Scheme is "http" or "https")) throw Invalid("ImageBaseUrl must be a full http or https address.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(AccentColor ?? string.Empty, "^#[0-9A-Fa-f]{6}$")) throw Invalid("AccentColor must look like #FFD400.");
        if (Mode == Firebase && (string.IsNullOrWhiteSpace(FirebaseKey.KeyFile) || !File.Exists(FirebaseKey.KeyFile)))
            throw Invalid("Mode Firebase needs Push:FirebaseKey:KeyFile, the path of the service account key file.");
    }

    private static InvalidOperationException Invalid(string problem) => new($"{SectionName}: {problem}");
}

public sealed class FirebaseKeySettings
{
    /// <summary>The service account key downloaded from Firebase. A secret file kept outside the project.</summary>
    public string? KeyFile { get; set; }
}

/// <summary>A signed-in person's phones. Customers register the customer app, delivery partners the delivery app.</summary>
public sealed class DeviceService(IPushStore store, ICurrentUserContextResolver contextResolver, TimeProvider time) : IDeviceService
{
    public const int MaxTokenLength = 500;
    public const int PhonesKept = 5;

    public async Task<DeviceResult> RegisterAsync(RegisterDeviceRequest request, CancellationToken cancellationToken = default)
    {
        var context = await contextResolver.ResolveAsync(cancellationToken);
        if (context is null) return new(DeviceStatus.Forbidden, "Sign in first.");
        if (Token(request.Token) is not { } token) return new(DeviceStatus.Invalid, "The phone's push address is missing or too long.");
        var app = context.Role switch { Role.Customer => DeviceApps.Customer, Role.DeliveryPartner => DeviceApps.Delivery, _ => null };
        if (app is null || !string.Equals(app, request.App, StringComparison.OrdinalIgnoreCase)) return new(DeviceStatus.Forbidden, "This account does not use that app.");
        var language = string.Equals(request.Language, "mr", StringComparison.OrdinalIgnoreCase) ? "mr" : "en";
        await store.SaveDeviceAsync(context.UserId, token, app, language, time.GetUtcNow().UtcDateTime, PhonesKept, cancellationToken);
        return new(DeviceStatus.Succeeded);
    }

    public async Task<DeviceResult> RemoveAsync(RemoveDeviceRequest request, CancellationToken cancellationToken = default)
    {
        var context = await contextResolver.ResolveAsync(cancellationToken);
        if (context is null) return new(DeviceStatus.Forbidden, "Sign in first.");
        if (Token(request.Token) is not { } token) return new(DeviceStatus.Invalid, "The phone's push address is missing or too long.");
        await store.RemoveDeviceAsync(context.UserId, token, cancellationToken);
        return new(DeviceStatus.Succeeded);
    }

    private static string? Token(string? text) => text?.Trim() is { Length: > 0 and <= MaxTokenLength } token ? token : null;
}

/// <summary>Writes each message in the phone's language and hands it to the push service.</summary>
public sealed class PushDispatcher(IPushStore store, IPushSender sender, PushSettings settings, TimeProvider time)
{
    private const int Batch = 100;

    /// <summary>Sends the notifications waiting now. Returns how many reached at least one phone; one that failed is tried again later.</summary>
    public async Task<(int Sent, Exception? Failure)> SendWaitingAsync(CancellationToken cancellationToken = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var waiting = await store.ClaimAsync(now.AddMinutes(-settings.MaxAgeMinutes), now, Batch, cancellationToken);
        var sent = 0;
        Exception? failure = null;
        foreach (var (notification, userId) in waiting)
        {
            try
            {
                var data = new Dictionary<string, string> { ["kind"] = notification.Category, ["notificationId"] = notification.Id.ToString() };
                if (notification.OrderId is { } order) data["orderId"] = order.ToString();
                if (notification.CampaignId is { } offer) data["offerId"] = offer.ToString();
                var image = PictureLink(notification.Campaign?.ImageUrl);
                if (image is not null) data["image"] = image;
                if (await SendAsync(userId, DeviceApps.Customer, language =>
                    {
                        var (title, body) = NotificationCatalog.Render(notification, language);
                        return new PushMessage(title, body, data, image);
                    }, cancellationToken))
                {
                    sent++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failure = ex;
                await store.ReleaseAsync(notification.Id, cancellationToken);
            }
        }

        return (sent, failure);
    }

    /// <summary>A link a phone can open for an offer's picture: a full link as it is, a /media path behind <see cref="PushSettings.ImageBaseUrl"/>, otherwise none.</summary>
    private string? PictureLink(string? picture)
    {
        if (string.IsNullOrWhiteSpace(picture)) return null;
        if (picture.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || picture.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return picture;
        return picture.StartsWith('/') && !string.IsNullOrWhiteSpace(settings.ImageBaseUrl) ? settings.ImageBaseUrl.TrimEnd('/') + picture : null;
    }

    /// <summary>Tells a delivery partner's phones that an order is theirs.</summary>
    public Task<bool> DeliveryAssignedAsync(Guid partnerId, Guid orderId, string orderNumber, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, string> { ["kind"] = "Delivery", ["orderId"] = orderId.ToString() };
        return SendAsync(partnerId, DeviceApps.Delivery, language => language == "mr"
            ? new PushMessage("नवीन डिलिव्हरी", "एक नवीन ऑर्डर तुम्हाला दिली आहे.", data)
            : new PushMessage("New delivery", "A new order has been given to you.", data), cancellationToken);
    }

    /// <summary>Tells a delivery partner's phones that an order is waiting for them to accept.</summary>
    public Task<bool> DeliveryOfferedAsync(Guid partnerId, Guid orderId, CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, string> { ["kind"] = "DeliveryOffer", ["orderId"] = orderId.ToString() };
        return SendAsync(partnerId, DeviceApps.Delivery, language => language == "mr"
            ? new PushMessage("नवीन डिलिव्हरी ऑफर", "एक ऑर्डर स्वीकारा किंवा नाकारा.", data)
            : new PushMessage("New delivery offer", "Accept or decline the order before the time runs out.", data), cancellationToken);
    }

    private async Task<bool> SendAsync(Guid userId, string app, Func<string, PushMessage> write, CancellationToken cancellationToken)
    {
        var devices = await store.DevicesAsync(userId, app, cancellationToken);
        var reached = false;
        foreach (var language in devices.GroupBy(device => device.Language))
        {
            var tokens = language.Select(device => device.Token).ToArray();
            var dead = await sender.SendAsync(tokens, write(language.Key), cancellationToken);
            if (dead.Count > 0) await store.RemoveDeadAsync(dead, cancellationToken);
            reached |= tokens.Length > dead.Count;
        }

        return reached;
    }
}
