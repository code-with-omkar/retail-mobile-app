using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Api.Controllers;

/// <summary>Where the signed-in person's phones want their push messages. The account comes from the token, never from the request.</summary>
[ApiController]
[Route("api/devices")]
[Authorize]
public sealed class DevicesController(IDeviceService devices) : ControllerBase
{
    [HttpPut]
    public async Task<IActionResult> Register(RegisterDeviceRequest request, CancellationToken cancellationToken) => Respond(await devices.RegisterAsync(request, cancellationToken));

    /// <summary>Called when signing out. A POST, so the address travels in the body and not in a web address.</summary>
    [HttpPost("remove")]
    public async Task<IActionResult> Remove(RemoveDeviceRequest request, CancellationToken cancellationToken) => Respond(await devices.RemoveAsync(request, cancellationToken));

    private IActionResult Respond(DeviceResult result)
    {
        var body = new { success = result.Status == DeviceStatus.Succeeded, message = result.Message, errors = Array.Empty<string>() };
        return result.Status switch
        {
            DeviceStatus.Succeeded => Ok(body),
            DeviceStatus.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            _ => BadRequest(body)
        };
    }
}
