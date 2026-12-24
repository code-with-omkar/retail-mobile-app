namespace QuickCommerce.Application.Services;

/// <summary>Configuration section "StoreOnboarding": phone verification and document upload limits for store registration.</summary>
public sealed class StoreOnboardingSettings
{
    public const string SectionName = "StoreOnboarding";

    public int OtpLifetimeMinutes { get; set; } = 10;
    public int MaxOtpAttempts { get; set; } = 5;
    public int MaxOtpRequestsPerHour { get; set; } = 3;

    /// <summary>How long a verified phone can keep editing its application before it must verify again.</summary>
    public int ApplicantSessionMinutes { get; set; } = 120;

    /// <summary>Public address of the registration site, for example https://stores.example.com. When set, decision messages link to its /register-store page.</summary>
    public string? PublicApplicationUrl { get; set; }

    public long MaxDocumentBytes { get; set; } = 5 * 1024 * 1024;

    public void Validate()
    {
        if (OtpLifetimeMinutes is < 2 or > 60 || MaxOtpAttempts is < 1 or > 10 || MaxOtpRequestsPerHour is < 1 or > 20 ||
            ApplicantSessionMinutes is < 10 or > 1440 || MaxDocumentBytes is < 100_000 or > 20 * 1024 * 1024)
        {
            throw new InvalidOperationException("StoreOnboarding settings are out of range (OtpLifetimeMinutes 2-60, MaxOtpAttempts 1-10, MaxOtpRequestsPerHour 1-20, ApplicantSessionMinutes 10-1440, MaxDocumentBytes 100000-20971520).");
        }

        if (!string.IsNullOrWhiteSpace(PublicApplicationUrl) &&
            !(Uri.TryCreate(PublicApplicationUrl, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp) && string.IsNullOrEmpty(url.UserInfo)))
        {
            throw new InvalidOperationException("StoreOnboarding:PublicApplicationUrl must be an absolute http(s) URL without credentials.");
        }
    }
}

public enum SmsMode
{
    /// <summary>Development only: write the message, including the code, to the log. Rejected outside Development.</summary>
    Log,

    /// <summary>No SMS provider is configured. Phone verification reports itself unavailable instead of failing at startup.</summary>
    Disabled
}

/// <summary>Configuration section "Sms". A real provider is added by implementing <see cref="Interfaces.ISmsSender"/>.</summary>
public sealed class SmsSettings
{
    public const string SectionName = "Sms";

    public SmsMode Mode { get; set; } = SmsMode.Disabled;

    public void ValidateForNonDevelopment()
    {
        if (Mode == SmsMode.Log)
        {
            throw new InvalidOperationException("Sms:Mode must not be Log outside Development (it would write one-time codes to logs).");
        }
    }
}
