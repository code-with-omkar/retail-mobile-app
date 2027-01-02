namespace QuickCommerce.Api.Middleware;

/// <summary>
/// While "AppStatus:Maintenance" is on, every API call is answered 503 with the reason "Maintenance" so the apps can say we are back soon.
/// The status question itself and the health checks still answer.
/// </summary>
public sealed class MaintenanceMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public const string Reason = "Maintenance";
    public const string DefaultMessage = "We are doing some maintenance. Please try again shortly.";

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (!configuration.GetValue<bool>("AppStatus:Maintenance") || !path.StartsWithSegments("/api") || path.StartsWithSegments("/api/app-status"))
        {
            await next(context);
            return;
        }

        var message = configuration["AppStatus:Message"];
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.RetryAfter = "60";
        await context.Response.WriteAsJsonAsync(new
        {
            success = false,
            reason = Reason,
            message = string.IsNullOrWhiteSpace(message) ? DefaultMessage : message.Trim(),
            errors = Array.Empty<string>(),
        });
    }
}
