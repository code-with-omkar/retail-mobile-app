using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;

namespace QuickCommerce.Infrastructure.Push;

/// <summary>Development only: writes what would be sent, never the phones' addresses.</summary>
public sealed class LogPushSender(ILogger<LogPushSender> logger) : IPushSender
{
    public Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default)
    {
        logger.LogWarning("Push (not sent, Push:Mode is Log) to {Count} phone(s): {Title} - {Body}", tokens.Count, message.Title, message.Body);
        return Task.FromResult<IReadOnlyList<string>>([]);
    }
}

/// <summary>Firebase Cloud Messaging.</summary>
public sealed class FirebasePushSender(PushSettings settings) : IPushSender
{
    private const string AppName = "quickcommerce-push";
    private readonly Lazy<FirebaseMessaging> messaging = new(() =>
    {
        var app = FirebaseApp.GetInstance(AppName)
            ?? FirebaseApp.Create(new AppOptions { Credential = GoogleCredential.FromFile(settings.FirebaseKey.KeyFile) }, AppName);
        return FirebaseMessaging.GetMessaging(app);
    });

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, PushMessage message, CancellationToken cancellationToken = default)
    {
        var result = await messaging.Value.SendEachForMulticastAsync(new MulticastMessage
        {
            Tokens = tokens.ToArray(),
            Notification = new Notification { Title = message.Title, Body = message.Body, ImageUrl = message.ImageUrl },
            Data = message.Data,
            Android = new AndroidConfig
            {
                Priority = Priority.High,
                // A message nobody collected within the age limit is dropped by Google, as the server would not send it any more.
                TimeToLive = TimeSpan.FromMinutes(settings.MaxAgeMinutes),
                Notification = new AndroidNotification
                {
                    // The small icon, its colour and the channel are the app's own (the channel makes it pop up); a picture shows large when there is one.
                    Icon = "ic_notification",
                    Color = settings.AccentColor,
                    ChannelId = "updates",
                    ImageUrl = message.ImageUrl,
                    Tag = message.Data.TryGetValue("notificationId", out var id) ? id : null
                }
            }
        }, cancellationToken);

        var dead = tokens.Where((_, i) => result.Responses[i].Exception?.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.SenderIdMismatch).ToArray();
        if (result.SuccessCount == 0 && dead.Length < tokens.Count)
        {
            throw new InvalidOperationException("Firebase did not accept the push message.", result.Responses.Select(response => response.Exception).FirstOrDefault(error => error is not null));
        }

        return dead;
    }
}
