using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>The festival calendar. Banner pictures are uploaded with the offers' picture upload.</summary>
[ApiController]
public sealed class FestivalsController(IFestivalService festivals) : ControllerBase
{
    [HttpGet("api/admin/festivals")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Respond(await festivals.ListAsync(cancellationToken));

    [HttpPost("api/admin/festivals")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Create(SaveFestivalRequest request, CancellationToken cancellationToken) => Respond(await festivals.CreateAsync(request, cancellationToken));

    [HttpPut("api/admin/festivals/{id:guid}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Update(Guid id, SaveFestivalRequest request, CancellationToken cancellationToken) => Respond(await festivals.UpdateAsync(id, request, cancellationToken));

    [HttpPost("api/admin/festivals/{id:guid}/publish")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Publish(Guid id, CancellationToken cancellationToken) => Respond(await festivals.PublishAsync(id, cancellationToken));

    [HttpPost("api/admin/festivals/{id:guid}/switch-off")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> SwitchOff(Guid id, CancellationToken cancellationToken) => Respond(await festivals.SwitchOffAsync(id, cancellationToken));

    [HttpPost("api/admin/festivals/{id:guid}/copy")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Copy(Guid id, CancellationToken cancellationToken) => Respond(await festivals.CopyToNextYearAsync(id, cancellationToken));

    [HttpDelete("api/admin/festivals/{id:guid}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken) => Respond(await festivals.DeleteAsync(id, cancellationToken));

    /// <summary>Keeps an animation, picture or video for a festival or an offer's welcome screen.</summary>
    [HttpPost("api/admin/festivals/animation")]
    [Authorize(Policy = SecurityPolicies.OfferManagement)]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> UploadAnimation(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new { success = false, message = "Choose an animation file.", errors = Array.Empty<string>() });
        }

        await using var stream = file.OpenReadStream();
        return Respond(await festivals.UploadAnimationAsync(stream, file.Length, cancellationToken));
    }

    /// <summary>For staff choosing a theme: published festivals running now or starting soon.</summary>
    [HttpGet("api/festivals")]
    [Authorize(Policy = SecurityPolicies.OfferManagement)]
    public async Task<IActionResult> ForStaff(CancellationToken cancellationToken) => Respond(await festivals.ForStaffAsync(cancellationToken));

    /// <summary>What a store's customers see today, and what is coming. Open to anyone.</summary>
    [HttpGet("api/offers/festivals")]
    [AllowAnonymous]
    public async Task<IActionResult> ForStore([FromQuery] Guid storeId, CancellationToken cancellationToken) => Respond(await festivals.ForStoreAsync(storeId, cancellationToken));

    private IActionResult Respond<T>(FestivalResult<T> result)
    {
        var body = new { success = result.Status == FestivalStatus.Succeeded, data = result.Value, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            FestivalStatus.Succeeded => Ok(body),
            FestivalStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            FestivalStatus.NotFound => NotFound(body),
            FestivalStatus.Conflict => Conflict(body),
            _ => BadRequest(body)
        };
    }
}
