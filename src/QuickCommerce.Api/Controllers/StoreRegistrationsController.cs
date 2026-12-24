using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using QuickCommerce.Api.Security;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Api.Controllers;

/// <summary>
/// Store onboarding. A store verifies its phone with an SMS code, then works on its own application with the session token it
/// receives (header X-Applicant-Token). Administrators can also enter an application on a store's behalf and review them all.
/// </summary>
[ApiController]
[Route("api/store-registrations")]
public sealed class StoreRegistrationsController(IStoreRegistrationService service, IPhoneVerificationService phones, IStoreDocumentService documents) : ControllerBase
{
    private const string ApplicantHeader = "X-Applicant-Token";
    private const long MaxUploadRequestBytes = 6 * 1024 * 1024; // a little above the 5 MB file limit for the multipart envelope

    private string? ApplicantToken => Request.Headers[ApplicantHeader].FirstOrDefault();
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    // ---------- the applicant (no sign-in) ----------

    [HttpPost("public/otp/request")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreOtpRequest)]
    public async Task<IActionResult> RequestCode(SendCodeRequest request, CancellationToken cancellationToken) =>
        Respond(await phones.RequestCodeAsync(request.Phone, ClientIp, cancellationToken));

    [HttpPost("public/otp/verify")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreOtpVerify)]
    public async Task<IActionResult> VerifyCode(VerifyCodeRequest request, CancellationToken cancellationToken) =>
        Respond(await phones.VerifyAsync(request.Phone, request.Code, cancellationToken));

    [HttpGet("public/application")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreApplicant)]
    public async Task<IActionResult> GetApplication(CancellationToken cancellationToken) =>
        Respond(await service.GetApplicationAsync(ApplicantToken, cancellationToken));

    [HttpPut("public/application")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreApplicant)]
    public async Task<IActionResult> SaveApplication(StoreRegistrationRequest request, CancellationToken cancellationToken) =>
        Respond(await service.SaveApplicationAsync(ApplicantToken, request, cancellationToken));

    [HttpPost("public/application/submit")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreApplicant)]
    public async Task<IActionResult> SubmitApplication(CancellationToken cancellationToken) =>
        Respond(await service.SubmitApplicationAsync(ApplicantToken, cancellationToken));

    [HttpPost("public/application/documents/{type}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreApplicant)]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    public async Task<IActionResult> UploadApplicantDocument(StoreDocumentType type, IFormFile? file, CancellationToken cancellationToken) =>
        await UploadAsync(new DocumentAccess(null, ApplicantToken ?? ""), type, file, cancellationToken);

    [HttpDelete("public/application/documents/{documentId:guid}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreApplicant)]
    public async Task<IActionResult> RemoveApplicantDocument(Guid documentId, CancellationToken cancellationToken) =>
        Respond(await documents.RemoveAsync(new DocumentAccess(null, ApplicantToken ?? ""), documentId, cancellationToken));

    [HttpPost("public/status")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.StoreRegistrationStatus)]
    public async Task<IActionResult> PublicStatus(StoreRegistrationStatusQuery query, CancellationToken cancellationToken) =>
        Respond(await service.GetPublicStatusAsync(query, cancellationToken));

    // ---------- administrators ----------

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

    [HttpPost("{id:guid}/documents/{type}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    [RequestSizeLimit(MaxUploadRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadRequestBytes)]
    public async Task<IActionResult> UploadDocument(Guid id, StoreDocumentType type, IFormFile? file, CancellationToken cancellationToken) =>
        await UploadAsync(new DocumentAccess(id, null), type, file, cancellationToken);

    [HttpDelete("{id:guid}/documents/{documentId:guid}")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> RemoveDocument(Guid id, Guid documentId, CancellationToken cancellationToken) =>
        Respond(await documents.RemoveAsync(new DocumentAccess(id, null), documentId, cancellationToken));

    /// <summary>Sends the stored file as a download, never inline, so an uploaded file cannot run in the portal's origin.</summary>
    [HttpGet("{id:guid}/documents/{documentId:guid}/content")]
    [Authorize(Policy = SecurityPolicies.AdminManagement)]
    public async Task<IActionResult> DownloadDocument(Guid id, Guid documentId, CancellationToken cancellationToken)
    {
        var result = await documents.OpenAsync(id, documentId, cancellationToken);
        if (!result.Succeeded) return Respond(result);
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, result.Value.FileName);
    }

    // ---------- helpers ----------

    private async Task<IActionResult> UploadAsync(DocumentAccess access, StoreDocumentType type, IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0) return BadRequest(new { success = false, message = "Choose a file to upload.", errors = Array.Empty<string>() });
        await using var stream = file.OpenReadStream();
        return Respond(await documents.UploadAsync(access, type, file.FileName, stream, cancellationToken));
    }

    private IActionResult Respond<T>(StoreRegistrationResult<T> result, bool created = false) => result.Outcome switch
    {
        StoreRegistrationOutcome.Succeeded => created ? StatusCode(StatusCodes.Status201Created, new { success = true, data = result.Value }) : Ok(new { success = true, data = result.Value }),
        StoreRegistrationOutcome.Invalid => BadRequest(Failure(result)),
        StoreRegistrationOutcome.Unauthorized => StatusCode(User.Identity?.IsAuthenticated == true ? StatusCodes.Status403Forbidden : StatusCodes.Status401Unauthorized, Failure(result)),
        StoreRegistrationOutcome.NotFound => NotFound(Failure(result)),
        StoreRegistrationOutcome.Conflict => Conflict(Failure(result)),
        _ => StatusCode(StatusCodes.Status500InternalServerError)
    };

    private static object Failure<T>(StoreRegistrationResult<T> result) => new { success = false, message = result.Message, errors = result.Errors ?? [] };
}
