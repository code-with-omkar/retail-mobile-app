using System.Security.Cryptography;
using System.Text;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Validators;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Proves a phone number is the applicant's: a 6-digit code by SMS, then a session token for the application calls.
/// Codes and tokens are stored only as keyed hashes; attempts and single use are counted in the database, so parallel
/// guesses cannot exceed the limit. Codes are bound to the phone, so a code for one number cannot unlock another.
/// </summary>
public sealed class PhoneVerificationService(
    IPhoneVerificationStore store,
    ISmsSender sms,
    StoreOnboardingSettings settings,
    AccountSettings account,
    TimeProvider clock) : IPhoneVerificationService
{
    public async Task<StoreRegistrationResult<bool>> RequestCodeAsync(string? phone, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var normalized = AccountRules.NormalizePhone(phone);
        if (!AccountRules.IsValidPhone(normalized)) return new(StoreRegistrationOutcome.Invalid, Message: "Enter a mobile number with 10 to 15 digits.");
        if (!sms.IsAvailable) return new(StoreRegistrationOutcome.Invalid, Message: "Phone verification is not available right now. Please try again later.");

        var now = clock.GetUtcNow().UtcDateTime;
        if (await store.CountCodesSinceAsync(normalized!, now.AddHours(-1), cancellationToken) >= settings.MaxOtpRequestsPerHour)
        {
            return new(StoreRegistrationOutcome.Invalid, Message: "Too many codes requested for this number. Please wait an hour and try again.");
        }

        var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
        await store.CreateCodeAsync(normalized!, CodeHash(normalized!, code), now, now.AddMinutes(settings.OtpLifetimeMinutes), ipAddress, cancellationToken);
        await sms.SendAsync(normalized!, $"{code} is your quickcart store registration code. It expires in {settings.OtpLifetimeMinutes} minutes. Do not share it.", cancellationToken);
        return new(StoreRegistrationOutcome.Succeeded, true);
    }

    public async Task<StoreRegistrationResult<ApplicantSessionResponse>> VerifyAsync(string? phone, string? code, CancellationToken cancellationToken = default)
    {
        const string wrong = "That code is not correct or has expired. Request a new code and try again.";
        var normalized = AccountRules.NormalizePhone(phone);
        var digits = new string((code ?? "").Where(char.IsDigit).ToArray());
        if (!AccountRules.IsValidPhone(normalized) || digits.Length != 6) return new(StoreRegistrationOutcome.Invalid, Message: wrong);

        var now = clock.GetUtcNow().UtcDateTime;
        var open = await store.FindOpenCodeAsync(normalized!, now, settings.MaxOtpAttempts, cancellationToken);
        if (open is null) return new(StoreRegistrationOutcome.Invalid, Message: wrong);

        if (!Matches(open.CodeHash, CodeHash(normalized!, digits)))
        {
            await store.RecordFailedAttemptAsync(open.Id, cancellationToken);
            return new(StoreRegistrationOutcome.Invalid, Message: wrong);
        }

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var expires = now.AddMinutes(settings.ApplicantSessionMinutes);
        if (!await store.TryCompleteAsync(open.Id, TokenHash(token), now, expires, cancellationToken)) return new(StoreRegistrationOutcome.Invalid, Message: wrong);
        return new(StoreRegistrationOutcome.Succeeded, new ApplicantSessionResponse(token, expires, normalized!));
    }

    public async Task<string?> ResolvePhoneAsync(string? token, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(token) || token.Length > 100 ? null : await store.FindPhoneByTokenHashAsync(TokenHash(token.Trim()), clock.GetUtcNow().UtcDateTime, cancellationToken);

    private string CodeHash(string phone, string code) => Hmac($"otp:{phone}:{code}");
    private string TokenHash(string token) => Hmac($"token:{token}");

    private string Hmac(string text)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(account.ResetCodeKey));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }

    private static bool Matches(string expected, string actual) => ResetCodes.Matches(expected, actual);
}
