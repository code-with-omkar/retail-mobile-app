using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>The suggestion box.</summary>
[ApiController]
public sealed class SuggestionsController(ISuggestionService suggestions) : ControllerBase
{
    [HttpPost("api/customer/suggestions")]
    [Authorize(Policy = SecurityPolicies.Orders)]
    public async Task<IActionResult> Add(AddSuggestionRequest request, CancellationToken cancellationToken) => Respond(await suggestions.AddAsync(request.Text, cancellationToken));

    [HttpGet("api/admin/suggestions")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> List(int page = 1, int pageSize = 25, CancellationToken cancellationToken = default) => Respond(await suggestions.ListAsync(page, pageSize, cancellationToken));

    private IActionResult Respond<T>(SuggestionResult<T> result)
    {
        var body = new { success = result.Status == SuggestionStatus.Succeeded, data = result.Value, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            SuggestionStatus.Succeeded => Ok(body),
            SuggestionStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            SuggestionStatus.TooMany => StatusCode(StatusCodes.Status429TooManyRequests, body),
            _ => BadRequest(body),
        };
    }
}
