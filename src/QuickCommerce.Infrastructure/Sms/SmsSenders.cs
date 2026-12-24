using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Infrastructure.Sms;

/// <summary>DEVELOPMENT ONLY. Writes the text message, including the one-time code, to the log. The API refuses Sms:Mode=Log outside Development.</summary>
public sealed class LoggingSmsSender(ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public bool IsAvailable => true;

    public Task SendAsync(string toPhone, string text, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("DEV SMS to {Phone}: {Text}", toPhone, text);
        return Task.CompletedTask;
    }
}

/// <summary>Used when no SMS provider is configured: phone verification reports itself unavailable. Add a provider by implementing <see cref="ISmsSender"/>.</summary>
public sealed class DisabledSmsSender : ISmsSender
{
    public bool IsAvailable => false;

    public Task SendAsync(string toPhone, string text, CancellationToken cancellationToken = default) =>
        throw new InvalidOperationException("No SMS provider is configured (Sms:Mode is Disabled).");
}
