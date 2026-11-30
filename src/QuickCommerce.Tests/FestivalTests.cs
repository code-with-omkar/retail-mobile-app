using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Infrastructure.Persistence;
using Xunit;

namespace QuickCommerce.Tests;

/// <summary>The rules of a festival, without a database.</summary>
public sealed class FestivalRulesTests
{
    private static SaveFestivalRequest Christmas() => new("Christmas", "ख्रिसमस", new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 31), "#B71C1C", "#FFFFFF", "#FFD400", "confetti", "christmas");

    [Fact]
    public void A_complete_festival_is_accepted() => Assert.Null(FestivalRules.Problem(Christmas()));

    [Fact]
    public void Each_wrong_field_is_refused()
    {
        var good = Christmas();
        SaveFestivalRequest[] wrong =
        [
            good with { NameEnglish = " " }, good with { NameMarathi = "" }, good with { NameEnglish = new string('x', 61) }, good with { GreetingEnglish = "<b>" },
            good with { LineMarathi = new string('x', 121) }, good with { EndDate = good.StartDate.AddDays(-1) }, good with { EndDate = good.StartDate.AddDays(60) },
            good with { BackgroundColor = "red" }, good with { TextColor = "#FFF" }, good with { AccentColor = "#GGGGGG" }, good with { Motif = "dragon" },
            good with { Effect = "snow" }, good with { ImageUrl = "https://elsewhere.test/a.jpg" },
        ];

        Assert.All(wrong, request => Assert.NotNull(FestivalRules.Problem(request)));
        Assert.Null(FestivalRules.Problem(good with { EndDate = good.StartDate }));
        Assert.Null(FestivalRules.Problem(good with { EndDate = good.StartDate.AddDays(59), Motif = null, Effect = "none", ImageUrl = "/media/offers/abc123.jpg" }));
    }

    [Fact]
    public void Hard_to_read_colours_are_pointed_out()
    {
        Assert.Equal(21, FestivalRules.Contrast("#000000", "#FFFFFF"), 1);
        Assert.Empty(FestivalRules.Warnings("#B71C1C", "#FFFFFF"));
        Assert.Contains("hard to read", Assert.Single(FestivalRules.Warnings("#FFD400", "#FFFFFF")));
    }

    [Fact]
    public void Two_ranges_overlap_when_they_share_a_day()
    {
        var day = new DateOnly(2026, 12, 20);

        Assert.True(FestivalRules.Overlap(day, day.AddDays(5), day.AddDays(5), day.AddDays(9)));
        Assert.True(FestivalRules.Overlap(day, day.AddDays(9), day.AddDays(2), day.AddDays(3)));
        Assert.False(FestivalRules.Overlap(day, day.AddDays(5), day.AddDays(6), day.AddDays(9)));
    }

    [Theory]
    [InlineData(30, "2026-12-25", false, true)]
    [InlineData(30, "", true, true)]
    [InlineData(30, "2026-12-25", true, false)]
    [InlineData(30, "25-12-2026", false, false)]
    [InlineData(0, null, false, false)]
    [InlineData(181, null, false, false)]
    public void The_preview_date_is_for_testing_only(int days, string? preview, bool production, bool accepted)
    {
        var settings = new FestivalSettings { UpcomingDays = days, PreviewDate = preview };

        var refused = Record.Exception(() => settings.Validate(production));

        Assert.Equal(accepted, refused is null);
    }
}

/// <summary>The calendar over HTTP (opt-in, disposable database). Each test uses years of its own, so published festivals do not collide.</summary>
[Collection("SqlServer")]
public sealed class FestivalHttpTests : IClassFixture<ApiHarness>
{
    private static readonly Guid Store = Guid.Parse("30000000-0000-0000-0000-000000000001");
    private readonly ApiHarness api;

    public FestivalHttpTests(ApiHarness api) => this.api = api;

    private static object Body(string name, DateOnly start, DateOnly end, string background = "#B71C1C") => new
    {
        nameEnglish = name, nameMarathi = "ख्रिसमस", startDate = start, endDate = end, backgroundColor = background, textColor = "#FFFFFF", accentColor = "#FFD400",
        effect = "Confetti", motif = "Christmas", greetingEnglish = "Merry Christmas",
    };

    private static async Task<JsonElement> Data(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        return JsonDocument.Parse(text).RootElement.GetProperty("data").Clone();
    }

    private async Task CleanAsync(int year)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>();
        await db.Festivals.Where(item => item.StartDate >= new DateOnly(year, 1, 1) && item.StartDate < new DateOnly(year + 2, 1, 1)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task An_administrator_makes_publishes_copies_and_switches_off_a_festival()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        await CleanAsync(2040);
        using var admin = await api.ClientAsync(ApiHarness.Admin);
        try
        {
            var made = await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body("Christmas", new(2040, 12, 20), new(2040, 12, 31))));
            var id = made.GetProperty("id").GetGuid();
            Assert.Equal("Draft", made.GetProperty("status").GetString());
            Assert.Equal("christmas", made.GetProperty("motif").GetString());
            Assert.Equal("confetti", made.GetProperty("effect").GetString());
            Assert.Equal("2040-12-20", made.GetProperty("startDate").GetString());

            var published = await Data(await admin.PostAsync($"/api/admin/festivals/{id}/publish", null));
            Assert.Equal("Published", published.GetProperty("status").GetString());

            // A second festival may share days as a draft, but cannot be published over the first, nor moved onto it once published.
            var other = await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body("New Year", new(2040, 12, 31), new(2040, 12, 31))));
            var otherId = other.GetProperty("id").GetGuid();
            using var clash = await admin.PostAsync($"/api/admin/festivals/{otherId}/publish", null);
            Assert.Equal(HttpStatusCode.Conflict, clash.StatusCode);
            Assert.Contains("Christmas", await clash.Content.ReadAsStringAsync());
            await Data(await admin.PutAsJsonAsync($"/api/admin/festivals/{otherId}", Body("New Year", new(2040, 11, 1), new(2040, 11, 2))));
            await Data(await admin.PostAsync($"/api/admin/festivals/{otherId}/publish", null));
            using var moved = await admin.PutAsJsonAsync($"/api/admin/festivals/{otherId}", Body("New Year", new(2040, 12, 25), new(2040, 12, 26)));
            Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);
            var listed = (await Data(await admin.GetAsync("/api/admin/festivals"))).EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == otherId);
            Assert.Equal("2040-11-01", listed.GetProperty("startDate").GetString());

            var copy = await Data(await admin.PostAsync($"/api/admin/festivals/{id}/copy", null));
            Assert.Equal("2041-12-20", copy.GetProperty("startDate").GetString());
            Assert.Equal("Draft", copy.GetProperty("status").GetString());

            Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/admin/festivals/{id}")).StatusCode);
            Assert.Equal("Off", (await Data(await admin.PostAsync($"/api/admin/festivals/{id}/switch-off", null))).GetProperty("status").GetString());
            await Data(await admin.DeleteAsync($"/api/admin/festivals/{copy.GetProperty("id").GetGuid()}"));

            using var wrong = await admin.PostAsJsonAsync("/api/admin/festivals", Body("Bad", new(2040, 5, 2), new(2040, 5, 1)));
            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        }
        finally
        {
            await CleanAsync(2040);
        }
    }

    [Fact]
    public async Task Staff_and_the_app_see_only_what_is_published_counted_from_the_preview_date()
    {
        if (ApiHarness.ConnectionString is null) { return; }
        await api.PrepareAsync();
        await CleanAsync(2045);
        using var server = api.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Festivals:PreviewDate"] = "2045-12-22", ["Festivals:UpcomingDays"] = "20" })));
        async Task<HttpClient> As(Guid? user)
        {
            var client = server.CreateClient();
            if (user is { } id)
            {
                using var scope = server.Services.CreateScope();
                var session = await scope.ServiceProvider.GetRequiredService<ISessionIssuer>().IssueAsync(id, "127.0.0.1");
                client.DefaultRequestHeaders.Authorization = new("Bearer", session.Response!.AccessToken);
            }

            return client;
        }

        using var admin = await As(ApiHarness.Admin);
        using var staff = await As(ApiHarness.StoreStaff);
        using var customer = await As(ApiHarness.Customer);
        using var anyone = await As(null);
        try
        {
            async Task<Guid> Make(string name, DateOnly start, DateOnly end, bool publish)
            {
                var id = (await Data(await admin.PostAsJsonAsync("/api/admin/festivals", Body(name, start, end)))).GetProperty("id").GetGuid();
                if (publish)
                {
                    await Data(await admin.PostAsync($"/api/admin/festivals/{id}/publish", null));
                }

                return id;
            }

            await Make("Now", new(2045, 12, 20), new(2045, 12, 24), publish: true);
            await Make("Soon", new(2046, 1, 5), new(2046, 1, 6), publish: true);
            await Make("Far", new(2046, 3, 1), new(2046, 3, 2), publish: true);
            await Make("Hidden", new(2045, 12, 26), new(2045, 12, 27), publish: false);
            using var over = await admin.PostAsync($"/api/admin/festivals/{await Make("Over", new(2045, 12, 1), new(2045, 12, 2), publish: false)}/publish", null);
            Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);

            var calendar = await Data(await anyone.GetAsync($"/api/offers/festivals?storeId={Store}"));
            Assert.Equal("2045-12-22", calendar.GetProperty("today").GetString());
            Assert.Equal("Now", calendar.GetProperty("current").GetProperty("nameEnglish").GetString());
            Assert.Equal(["Soon"], calendar.GetProperty("upcoming").EnumerateArray().Select(item => item.GetProperty("nameEnglish").GetString()));
            Assert.False(calendar.GetProperty("current").TryGetProperty("status", out _));

            var forStaff = await Data(await staff.GetAsync("/api/festivals"));
            Assert.Equal(["Now", "Soon"], forStaff.EnumerateArray().Select(item => item.GetProperty("nameEnglish").GetString()));

            Assert.Equal(HttpStatusCode.Forbidden, (await staff.GetAsync("/api/admin/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staff.PostAsJsonAsync("/api/admin/festivals", Body("Mine", new(2045, 6, 1), new(2045, 6, 2)))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anyone.GetAsync("/api/festivals")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await anyone.GetAsync($"/api/offers/festivals?storeId={Guid.NewGuid()}")).StatusCode);
        }
        finally
        {
            await CleanAsync(2045);
        }
    }
}
