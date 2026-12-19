using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>How Home's sections look: one layout for every customer in every store, set by administrators.</summary>
[ApiController]
public sealed class HomeSectionsController(IHomeSectionService sections) : ControllerBase
{
    /// <summary>The sections the customer app draws (public, like the catalogue).</summary>
    [HttpGet("api/catalog/home-sections")]
    [AllowAnonymous]
    public async Task<IActionResult> ForCustomers(CancellationToken cancellationToken) => Respond(await sections.ForCustomersAsync(cancellationToken));

    [HttpGet("api/admin/home-sections")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> ForEditing(CancellationToken cancellationToken) => Respond(await sections.ForEditingAsync(cancellationToken));

    [HttpPut("api/admin/home-sections")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Save(SaveHomeSectionsRequest request, CancellationToken cancellationToken) => Respond(await sections.SaveAsync(request, cancellationToken));

    private IActionResult Respond<T>(HomeSectionResult<T> result)
    {
        var body = new { success = result.Status == HomeSectionStatus.Succeeded, data = result.Value, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            HomeSectionStatus.Succeeded => Ok(body),
            HomeSectionStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            HomeSectionStatus.NotFound => NotFound(body),
            _ => BadRequest(body)
        };
    }
}
