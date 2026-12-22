using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Api.Controllers;

/// <summary>
/// Store onboarding. The two anonymous routes let a store apply for itself and check its application; everything else is for
/// administrators, who can also enter an application on a store's behalf.
/// </summary>
[ApiController]
[Route("api/store-registrations")]
public sealed class StoreRegistrationsController(IStoreRegistrationService service) : ControllerBase
{
    [HttpPost("public")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreRegistration)]
    public async Task<IActionResult> SubmitPublic(StoreRegistrationRequest request, CancellationToken cancellationToken) =>
        Respond(await service.SubmitPublicAsync(request, cancellationToken), created: true);

    [HttpPost("public/status")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreRegistrationStatus)]
    public async Task<IActionResult> PublicStatus(StoreRegistrationStatusQuery query, CancellationToken cancellationToken) =>
        Respond(await service.GetPublicStatusAsync(query, cancellationToken));

    [HttpGet]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> List([FromQuery] StoreRegistrationStatus? status, CancellationToken cancellationToken) =>
        Respond(await service.ListAsync(status, cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) => Respond(await service.GetAsync(id, cancellationToken));

    [HttpPost]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> CreateDraft(StoreRegistrationRequest request, CancellationToken cancellationToken) =>
        Respond(await service.CreateDraftAsync(request, cancellationToken), created: true);

    [HttpPut("{id:guid}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Update(Guid id, StoreRegistrationRequest request, CancellationToken cancellationToken) =>
        Respond(await service.UpdateAsync(id, request, cancellationToken));

    [HttpPost("{id:guid}/submit")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Submit(Guid id, CancellationToken cancellationToken) => Respond(await service.SubmitAsync(id, cancellationToken));

    [HttpPost("{id:guid}/approve")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) => Respond(await service.ApproveAsync(id, cancellationToken));

    [HttpPost("{id:guid}/request-info")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> RequestInfo(Guid id, ReviewNoteRequest request, CancellationToken cancellationToken) =>
        Respond(await service.RequestInfoAsync(id, request.Note, cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> Reject(Guid id, ReviewNoteRequest request, CancellationToken cancellationToken) =>
        Respond(await service.RejectAsync(id, request.Note, cancellationToken));

    private IActionResult Respond<T>(StoreRegistrationResult<T> result, bool created = false) => result.Outcome switch
    {
        StoreRegistrationOutcome.Succeeded => created ? StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Value }) : Ok(new { success = true, data = result.Value }),
        StoreRegistrationOutcome.Invalid => BadRequest(Failure(result)),
        StoreRegistrationOutcome.Unauthorized => StatusCode(StatusCodes.Status403Forbidden, Failure(result)),
        StoreRegistrationOutcome.NotFound => NotFound(Failure(result)),
        StoreRegistrationOutcome.Conflict => Conflict(Failure(result)),
        _ => StatusCode(StatusCodes.Status500InternalServerError)
    };

    private static object Failure<T>(StoreRegistrationResult<T> result) => new { success = false, message = result.Message, errors = result.Errors ?? [] };
}
