using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>Refer a friend: the customer's code and bonus coupons, and the administrator's settings for what a referral gives.</summary>
[ApiController]
public sealed class ReferralsController(IReferralService referrals) : ControllerBase
{
    [HttpGet("api/customer/referral")]
    [Authorize(Policy = SecurityPolicies.Orders)]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken) => Respond(await referrals.MineAsync(cancellationToken));

    [HttpPost("api/customer/referral/apply")]
    [Authorize(Policy = SecurityPolicies.Orders)]
    public async Task<IActionResult> Apply(ApplyReferralRequest request, CancellationToken cancellationToken) => Respond(await referrals.ApplyAsync(request.Code, cancellationToken));

    [HttpGet("api/admin/referral-settings")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> GetSettings(CancellationToken cancellationToken) => Respond(await referrals.GetSettingsAsync(cancellationToken));

    [HttpPut("api/admin/referral-settings")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> SaveSettings(ReferralSettingsDto request, CancellationToken cancellationToken) => Respond(await referrals.SaveSettingsAsync(request, cancellationToken));

    private IActionResult Respond<T>(ReferralResult<T> result)
    {
        var body = new { success = result.Status == ReferralStatus.Succeeded, data = result.Value, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            ReferralStatus.Succeeded => Ok(body),
            ReferralStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            ReferralStatus.NotFound => NotFound(body),
            ReferralStatus.Conflict => Conflict(body),
            _ => BadRequest(body),
        };
    }
}
