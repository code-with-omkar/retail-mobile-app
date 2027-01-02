using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Phone sign-in through the MSG91 OTP widget: the app sends and checks the code with MSG91, and gives us the access token it receives.
/// We trust nothing but MSG91's own answer about that token: the number it vouches for must be the number asked for, and a token works once.
/// </summary>
public sealed partial class SignInService
{
    private const string WidgetPurpose = "Widget";
    private const int MaxTokenLength = 4000;
    private const string WidgetRefused = "The code could not be confirmed. Ask for a new code.";

    public async Task<SignInResult<AuthenticationResponse>> WidgetSignInAsync(WidgetSignInRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var (phone, refusal) = await CheckTokenAsync(request.Phone, request.AccessToken, ipAddress, cancellationToken);
        return phone is null
            ? SignInResult<AuthenticationResponse>.Fail(refusal!.Value.Status, refusal.Value.Message)
            : await SignInByPhoneAsync(phone, request.FullName, ipAddress, cancellationToken);
    }

    public async Task<SignInResult<bool>> WidgetVerifyPhoneAsync(WidgetPhoneRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (!otp.UsesWidget)
        {
            return SignInResult<bool>.Fail(SignInStatus.NotConfigured, otp.Enabled ? OtherWay : PhoneOff);
        }

        var userId = await CurrentCustomerAsync(cancellationToken);
        if (userId is null)
        {
            return SignInResult<bool>.Fail(SignInStatus.Forbidden, "Sign in to verify your number.");
        }

        var (phone, refusal) = await CheckTokenAsync(request.Phone, request.AccessToken, ipAddress, cancellationToken);
        return phone is null
            ? SignInResult<bool>.Fail(refusal!.Value.Status, refusal.Value.Message)
            : await MarkVerifiedAsync(userId.Value, phone, cancellationToken);
    }

    /// <summary>The number the token proves, or why it proves nothing.</summary>
    private async Task<(string? Phone, (SignInStatus Status, string Message)? Refusal)> CheckTokenAsync(string? rawPhone, string? accessToken, string? ipAddress, CancellationToken cancellationToken)
    {
        if (!otp.UsesWidget || tokens is null)
        {
            return (null, (SignInStatus.NotConfigured, otp.Enabled ? OtherWay : PhoneOff));
        }

        var phone = Phones.ToE164(rawPhone);
        var token = accessToken?.Trim() ?? "";
        if (phone is null || token.Length is 0 or > MaxTokenLength)
        {
            return (null, (SignInStatus.Unauthorized, WidgetRefused));
        }

        string? proven;
        try
        {
            proven = await tokens.VerifiedPhoneAsync(token, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Neither the token nor the number is logged.
            log.LogError(exception, "A phone access token could not be checked");
            return (null, (SignInStatus.Unavailable, "We could not confirm the code just now. Please try again."));
        }

        if (proven != phone)
        {
            return (null, (SignInStatus.Unauthorized, WidgetRefused));
        }

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(Key));
        var hash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"widget|{token}")));
        return await store.TryUseAccessTokenAsync(phone, WidgetPurpose, hash, Now, ipAddress, cancellationToken)
            ? (phone, null)
            : (null, (SignInStatus.Unauthorized, WidgetRefused));
    }
}
