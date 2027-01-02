using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Validators;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Delivery partners signing in with a code or with Google. Only a partner an administrator registered gets in: by the mobile number on their
/// account, or by its email address (which Google proves). Nothing here makes or changes an account.
/// </summary>
public sealed partial class SignInService
{
    private const string NotAPartner = "This is not registered to a delivery partner. Ask your administrator.";

    public async Task<SignInResult<AuthenticationResponse>> VerifyDeliveryOtpAsync(OtpVerifyRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (!otp.Enabled || otp.UsesWidget)
        {
            return SignInResult<AuthenticationResponse>.Fail(SignInStatus.NotConfigured, otp.Enabled ? OtherWay : PhoneOff);
        }

        var phone = Phones.ToE164(request.Phone);
        if (phone is null || !await CheckCodeAsync(phone, request.Code, SignIn, null, cancellationToken))
        {
            return SignInResult<AuthenticationResponse>.Fail(SignInStatus.Unauthorized, InvalidCode);
        }

        return await StartPartnerSessionAsync(await store.FindDeliveryPartnerByPhoneAsync(phone, cancellationToken), ipAddress, cancellationToken);
    }

    public async Task<SignInResult<AuthenticationResponse>> WidgetDeliverySignInAsync(WidgetSignInRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        var (phone, refusal) = await CheckTokenAsync(request.Phone, request.AccessToken, ipAddress, cancellationToken);
        return phone is null
            ? SignInResult<AuthenticationResponse>.Fail(refusal!.Value.Status, refusal.Value.Message)
            : await StartPartnerSessionAsync(await store.FindDeliveryPartnerByPhoneAsync(phone, cancellationToken), ipAddress, cancellationToken);
    }

    public async Task<SignInResult<AuthenticationResponse>> GoogleDeliverySignInAsync(GoogleSignInRequest request, string? ipAddress, CancellationToken cancellationToken = default)
    {
        if (!google.IsConfigured)
        {
            return SignInResult<AuthenticationResponse>.Fail(SignInStatus.NotConfigured, "Google sign-in is not available right now.");
        }

        var identity = string.IsNullOrWhiteSpace(request.IdToken) ? null : await google.ValidateAsync(request.IdToken, cancellationToken);
        if (identity is null || !identity.EmailVerified || string.IsNullOrWhiteSpace(identity.Email))
        {
            return SignInResult<AuthenticationResponse>.Fail(SignInStatus.Unauthorized, "Google sign-in failed.");
        }

        return await StartPartnerSessionAsync(await store.FindDeliveryPartnerByEmailAsync(AccountRules.NormalizeEmail(identity.Email), cancellationToken), ipAddress, cancellationToken);
    }

    private async Task<SignInResult<AuthenticationResponse>> StartPartnerSessionAsync(Guid? userId, string? ipAddress, CancellationToken cancellationToken) =>
        userId is null
            ? SignInResult<AuthenticationResponse>.Fail(SignInStatus.Forbidden, NotAPartner)
            : await StartSessionAsync(userId, ipAddress, cancellationToken);
}
