using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>The category tree: administrators add categories and put one under another (sub-categories).</summary>
[ApiController]
public sealed class CategoryAdminController(ICategoryAdminService categories) : ControllerBase
{
    [HttpGet("api/admin/catalog/categories")]
    [Authorize(Policy = SecurityPolicies.CatalogEditing)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) => Respond(await categories.ListAsync(cancellationToken));

    [HttpPost("api/admin/catalog/categories")]
    [Authorize(Policy = SecurityPolicies.CatalogEditing)]
    public async Task<IActionResult> Create(SaveCategoryRequest request, CancellationToken cancellationToken) => Respond(await categories.CreateAsync(request, cancellationToken), created: true);

    [HttpPut("api/admin/catalog/categories/{id:guid}")]
    [Authorize(Policy = SecurityPolicies.CatalogEditing)]
    public async Task<IActionResult> Update(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken) => Respond(await categories.UpdateAsync(id, request, cancellationToken));

    /// <summary>One picture as the form field "file" (JPEG, PNG or WebP, up to 2 MB).</summary>
    [HttpPost("api/admin/catalog/categories/{id:guid}/image")]
    [Authorize(Policy = SecurityPolicies.CatalogEditing)]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> SetImage(Guid id, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(Failure("Choose a picture."));
        }

        await using var stream = file.OpenReadStream();
        return Respond(await categories.SetImageAsync(id, stream, file.Length, cancellationToken));
    }

    [HttpDelete("api/admin/catalog/categories/{id:guid}/image")]
    [Authorize(Policy = SecurityPolicies.CatalogEditing)]
    public async Task<IActionResult> RemoveImage(Guid id, CancellationToken cancellationToken) => Respond(await categories.RemoveImageAsync(id, cancellationToken));

    private IActionResult Respond<T>(CatalogAdminResult<T> result, bool created = false) => result.Status switch
    {
        CatalogAdminStatus.Succeeded => created ? StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Value }) : Ok(new { success = true, data = result.Value }),
        CatalogAdminStatus.Forbidden => Forbid(),
        CatalogAdminStatus.NotFound => NotFound(Failure(result.Message!)),
        CatalogAdminStatus.Invalid => BadRequest(Failure(result.Message!)),
        _ => Conflict(Failure(result.Message!))
    };

    private static object Failure(string message) => new { success = false, message, errors = Array.Empty<string>() };
}
