using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

public sealed class StoreRegistrationNotifier(
    ISmsSender sms,
    IEmailSender email,
    StoreOnboardingSettings settings,
    ILogger<StoreRegistrationNotifier> logger) : IStoreRegistrationNotifier
{
    private const int SmsNoteLimit = 120;
    private static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(10);

    public async Task NotifyDecisionAsync(StoreRegistration registration, CancellationToken cancellationToken = default)
    {
        var message = Compose(registration, settings.PublicApplicationUrl);
        if (message is null) return;

        // The decision is already saved, so a caller that gave up must not stop the owner being told: use our own short timeout.
        using var timeout = new CancellationTokenSource(SendTimeout);

        await TrySendAsync("sms", registration.ReferenceCode, async () =>
        {
            if (!sms.IsAvailable || string.IsNullOrWhiteSpace(registration.OwnerPhone)) return false;
            await sms.SendAsync(registration.OwnerPhone, message.Sms, timeout.Token);
            return true;
        });

        await TrySendAsync("email", registration.ReferenceCode, async () =>
        {
            if (string.IsNullOrWhiteSpace(registration.OwnerEmail)) return false;
            await email.SendAsync(new EmailMessage(registration.OwnerEmail, message.EmailSubject, message.EmailBody), timeout.Token);
            return true;
        });
    }

    private async Task TrySendAsync(string channel, string reference, Func<Task<bool>> send)
    {
        try
        {
            if (await send()) logger.LogInformation("Store registration {Reference}: {Channel} decision notice sent.", reference, channel);
        }
        catch (Exception exception)
        {
            // Never log the phone number, email address or message text.
            logger.LogWarning(exception, "Store registration {Reference}: could not send the {Channel} decision notice.", reference, channel);
        }
    }

    internal sealed record Message(string Sms, string EmailSubject, string EmailBody);

    internal static Message? Compose(StoreRegistration registration, string? applicationUrl)
    {
        var reference = registration.ReferenceCode;
        var note = CleanNote(registration.ReviewNote);
        var link = string.IsNullOrWhiteSpace(applicationUrl) ? null : applicationUrl.TrimEnd('/') + "/register-store";
        var name = Greeting(registration.OwnerName);

        switch (registration.Status)
        {
            case StoreRegistrationStatus.Approved:
                return new(
                    $"QuickCart: your store application {reference} is approved. We will contact you with the next steps.",
                    $"Your store application {reference} is approved",
                    $"{name}\n\nGood news: your store application {reference} has been approved.\nWe will contact you shortly with the next steps.\n\nReference: {reference}\n");

            case StoreRegistrationStatus.NeedsInfo:
                return new(
                    $"QuickCart: we need more information for application {reference}: {Shorten(note)}{(link is null ? " Verify your phone on the registration page to update it." : $" Update it at {link}")}",
                    $"More information needed for your store application {reference}",
                    $"{name}\n\nWe reviewed your store application {reference} and need a little more information:\n\n{note}\n\n" +
                    $"{(link is null ? "Open the store registration page, verify your mobile number and update your application." : $"Update your application here: {link}\nYou will verify your mobile number again.")}\n\nReference: {reference}\n");

            case StoreRegistrationStatus.Rejected:
                return new(
                    $"QuickCart: your store application {reference} was not approved. Reason: {Shorten(note)}",
                    $"Update on your store application {reference}",
                    $"{name}\n\nWe are sorry: your store application {reference} was not approved.\n\nReason:\n{note}\n\n" +
                    $"{(link is null ? "You are welcome to apply again from the store registration page." : $"You are welcome to apply again: {link}")}\n\nReference: {reference}\n");

            default:
                return null;
        }
    }

    // The note is written by an admin and ends up in an SMS and an email body: drop control characters so it cannot add lines or headers.
    private static string CleanNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return "Please contact support for details.";
        var chars = note.Select(c => char.IsControl(c) ? ' ' : c).ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Shorten(string note) => note.Length <= SmsNoteLimit ? note : note[..(SmsNoteLimit - 1)].TrimEnd() + "…";

    private static string Greeting(string? ownerName)
    {
        var clean = CleanNote(ownerName);
        return string.IsNullOrWhiteSpace(ownerName) ? "Hello," : $"Hello {clean},";
    }
}
