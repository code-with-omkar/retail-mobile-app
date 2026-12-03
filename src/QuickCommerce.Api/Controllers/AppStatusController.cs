using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace QuickCommerce.Api.Controllers;

/// <summary>What an app asks when it opens: are we in maintenance, and is this version of the app still good.</summary>
/// <remarks>Everything comes from the "AppStatus" settings, read on each request, so a change to appsettings.json needs no restart.</remarks>
[ApiController]
[AllowAnonymous]
public sealed class AppStatusController(IConfiguration configuration) : ControllerBase
{
    [HttpGet("api/app-status")]
    public IActionResult Get([FromQuery] string? app)
    {
        var settings = configuration.GetSection("AppStatus");
        var mine = settings.GetSection(string.Equals(app, "delivery", StringComparison.OrdinalIgnoreCase) ? "Delivery" : "Customer");
        return Ok(new
        {
            success = true,
            data = new
            {
                maintenance = settings.GetValue<bool>("Maintenance"),
                message = Text(settings["Message"]),
                minVersion = Text(mine["MinVersion"]),
                latestVersion = Text(mine["LatestVersion"]),
                storeUrl = Text(mine["StoreUrl"]),
            },
        });
    }

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
