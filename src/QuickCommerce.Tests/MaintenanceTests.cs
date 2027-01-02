using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using QuickCommerce.Api.Middleware;
using Xunit;

namespace QuickCommerce.Tests;

public sealed class MaintenanceTests
{
    private static async Task<(int Status, bool Passed, string Body)> Call(bool maintenance, string path)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["AppStatus:Maintenance"] = maintenance.ToString() }).Build();
        var passed = false;
        var context = new DefaultHttpContext();
        context.Request.Path = path;
        var body = new MemoryStream();
        context.Response.Body = body;
        await new MaintenanceMiddleware(_ => { passed = true; return Task.CompletedTask; }, configuration).InvokeAsync(context);
        return (context.Response.StatusCode, passed, System.Text.Encoding.UTF8.GetString(body.ToArray()));
    }

    [Fact]
    public async Task Maintenance_stops_api_calls_but_not_the_status_question_or_health_checks()
    {
        var stopped = await Call(true, "/api/catalog/products");
        Assert.Equal((503, false), (stopped.Status, stopped.Passed));
        Assert.Contains("\"reason\":\"Maintenance\"", stopped.Body);
        Assert.True((await Call(true, "/api/app-status")).Passed);
        Assert.True((await Call(true, "/health/live")).Passed);
        Assert.True((await Call(false, "/api/catalog/products")).Passed);
    }
}
