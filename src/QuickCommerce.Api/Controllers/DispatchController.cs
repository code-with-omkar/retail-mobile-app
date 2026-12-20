using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>Automatic delivery offers: the administrator's settings, and the partner's duty, position and offers.</summary>
[ApiController]
public sealed class DispatchController(IDispatchService dispatch) : ControllerBase
{
    [HttpGet("api/admin/dispatch-settings")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Settings(CancellationToken cancellationToken) => Respond(await dispatch.GetSettingsAsync(cancellationToken));

    [HttpPut("api/admin/dispatch-settings")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> SaveSettings(SaveDispatchSettingsRequest request, CancellationToken cancellationToken) => Respond(await dispatch.SaveSettingsAsync(request, cancellationToken));

    [HttpGet("api/delivery/duty")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> Duty(CancellationToken cancellationToken) => Respond(await dispatch.GetDutyAsync(cancellationToken));

    [HttpPut("api/delivery/duty")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> SetDuty(DutyRequest request, CancellationToken cancellationToken) => Respond(await dispatch.SetDutyAsync(request, cancellationToken));

    /// <summary>The phone's position while the partner is on duty.</summary>
    [HttpPut("api/delivery/duty/location")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> Location(LocationRequest request, CancellationToken cancellationToken) => Respond(await dispatch.UpdateLocationAsync(request, cancellationToken));

    [HttpGet("api/delivery/offers")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> Offers(CancellationToken cancellationToken) => Respond(await dispatch.MyOffersAsync(cancellationToken));

    [HttpPost("api/delivery/offers/{offerId:guid}/accept")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> Accept(Guid offerId, CancellationToken cancellationToken) => Respond(await dispatch.AcceptAsync(offerId, cancellationToken));

    [HttpPost("api/delivery/offers/{offerId:guid}/decline")]
    [Authorize(Policy = SecurityPolicies.DeliveryPartner)]
    public async Task<IActionResult> Decline(Guid offerId, CancellationToken cancellationToken) => Respond(await dispatch.DeclineAsync(offerId, cancellationToken));

    private IActionResult Respond<T>(DispatchResult<T> result)
    {
        var body = new { success = result.Status == DispatchStatus.Succeeded, data = result.Value, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            DispatchStatus.Succeeded => Ok(body),
            DispatchStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            DispatchStatus.NotFound => NotFound(body),
            DispatchStatus.Gone => Conflict(body),
            _ => BadRequest(body)
        };
    }
}
