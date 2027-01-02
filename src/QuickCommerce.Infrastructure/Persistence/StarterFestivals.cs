using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Application.Services;
using QuickCommerce.Domain;

namespace QuickCommerce.Infrastructure.Persistence;

/// <summary>
/// The Bootstrap:Festivals settings (see docs/CONFIGURATION.md): whether to put the usual festivals into the calendar of a new server, and
/// whether to publish them or leave them as drafts to check first.
/// </summary>
public sealed record StarterFestivalSettings(bool Enabled = false, bool Publish = false, Guid? OrganizationId = null)
{
    public const string Section = "Bootstrap:Festivals";

    public static StarterFestivalSettings From(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        bool Flag(string key) => section[key] is not { Length: > 0 } text ? false
            : bool.TryParse(text, out var value) ? value : throw Invalid($"{key} must be true or false.");

        var organization = section["OrganizationId"] is { Length: > 0 } own ? own : configuration["Registration:OrganizationId"];
        Guid? organizationId = null;
        if (!string.IsNullOrWhiteSpace(organization))
        {
            organizationId = Guid.TryParse(organization, out var parsed) ? parsed : throw Invalid("the organization id is not a valid id.");
        }

        return new StarterFestivalSettings(Flag("Enabled"), Flag("Publish"), organizationId);
    }

    internal static InvalidOperationException Invalid(string problem) => new($"{Section}: {problem}");
}

/// <summary>
/// The festivals the customer app used to have built in, with the looks of the matching card designs. Only ones that are not over are added,
/// and one the calendar already has (same name, same year) is left exactly as it is. Festivals that follow the moon move each year: check the
/// dates in the portal.
/// </summary>
public sealed class StarterFestivals(QuickCommerceDbContext db, IFestivalStore festivals)
{
    private const string Line = "Fresh groceries for your festive table";
    private const string LineMarathi = "तुमच्या सणासुदीच्या जेवणासाठी ताजा किराणा";

    private static SaveFestivalRequest Entry(string name, string marathi, string greeting, string greetingMarathi, DateOnly start, DateOnly end,
        string background, string accent, string effect, string? motif, string text = "#FFFFFF") =>
        new(name, marathi, start, end, background, text, accent, effect, motif, greeting, greetingMarathi, Line, LineMarathi);

    public static readonly IReadOnlyList<SaveFestivalRequest> Calendar =
    [
        Entry("Christmas", "नाताळ", "Merry Christmas!", "नाताळच्या शुभेच्छा!", new(2026, 12, 20), new(2026, 12, 26), "#B71C1C", "#FFD400", "confetti", "christmas"),
        Entry("New Year", "नववर्ष", "Happy New Year!", "नववर्षाच्या हार्दिक शुभेच्छा!", new(2026, 12, 29), new(2027, 1, 2), "#283593", "#FFD54F", "sparkles", null),
        Entry("Makar Sankranti", "मकर संक्रांत", "Happy Makar Sankranti!", "मकर संक्रांतीच्या हार्दिक शुभेच्छा!", new(2027, 1, 12), new(2027, 1, 16), "#1565C0", "#FFD400", "confetti", "sankranti"),
        Entry("Republic Day", "प्रजासत्ताक दिन", "Happy Republic Day!", "प्रजासत्ताक दिनाच्या शुभेच्छा!", new(2027, 1, 25), new(2027, 1, 26), "#0F6B3A", "#FF9933", "confetti", null),
        Entry("Holi", "होळी", "Happy Holi!", "होळीच्या हार्दिक शुभेच्छा!", new(2027, 3, 20), new(2027, 3, 23), "#0B6E79", "#FFD400", "confetti", "holi"),
    ];

    /// <summary>Adds what is missing and returns how many were added and how many of those were published.</summary>
    public async Task<(int Added, int Published)> EnsureAsync(StarterFestivalSettings settings, DateOnly today, CancellationToken cancellationToken = default)
    {
        if (!settings.Enabled)
        {
            return (0, 0);
        }

        var organizationId = await OrganizationAsync(settings.OrganizationId, cancellationToken);
        var existing = await festivals.ListAsync(organizationId, cancellationToken);
        var added = 0;
        var published = 0;
        foreach (var entry in Calendar.Where(entry => entry.EndDate >= today))
        {
            if (existing.Any(item => item.StartDate.Year == entry.StartDate.Year && string.Equals(item.NameEnglish, entry.NameEnglish, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var festival = new Festival
            {
                OrganizationId = organizationId,
                NameEnglish = entry.NameEnglish, NameMarathi = entry.NameMarathi,
                GreetingEnglish = entry.GreetingEnglish, GreetingMarathi = entry.GreetingMarathi,
                LineEnglish = entry.LineEnglish, LineMarathi = entry.LineMarathi,
                StartDate = entry.StartDate, EndDate = entry.EndDate,
                BackgroundColor = entry.BackgroundColor, TextColor = entry.TextColor, AccentColor = entry.AccentColor,
                Motif = entry.Motif, Effect = entry.Effect, CreatedBy = "bootstrap"
            };
            await festivals.AddAsync(festival, cancellationToken);
            added++;
            if (settings.Publish)
            {
                festival.Status = Festival.Published;
                // One that shares days with a published festival stays a draft.
                if (await festivals.SaveAsync(festival, cancellationToken) is null)
                {
                    published++;
                }
            }
        }

        return (added, published);
    }

    private async Task<Guid> OrganizationAsync(Guid? configured, CancellationToken cancellationToken)
    {
        if (configured is { } id)
        {
            return await db.Organizations.AnyAsync(organization => organization.Id == id && organization.IsActive, cancellationToken)
                ? id
                : throw StarterFestivalSettings.Invalid("the organization id does not match an active organization.");
        }

        var active = await db.Organizations.Where(organization => organization.IsActive).Select(organization => organization.Id).Take(2).ToListAsync(cancellationToken);
        return active.Count == 1 ? active[0] : throw StarterFestivalSettings.Invalid($"set {StarterFestivalSettings.Section}:OrganizationId, as there is not exactly one active organization.");
    }
}

/// <summary>Runs <see cref="StarterFestivals"/> when the API starts, if the settings ask for it.</summary>
public sealed class StarterFestivalsService(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<StarterFestivalsService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = StarterFestivalSettings.From(configuration);
        if (!settings.Enabled)
        {
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var starter = new StarterFestivals(scope.ServiceProvider.GetRequiredService<QuickCommerceDbContext>(), scope.ServiceProvider.GetRequiredService<IFestivalStore>());
            var (added, published) = await starter.EnsureAsync(settings, FestivalRules.IndianDate(DateTime.UtcNow), cancellationToken);
            logger.LogWarning("Starter festivals: {Added} added, {Published} published. Check their dates in the portal, then switch {Section} off.", added, published, StarterFestivalSettings.Section);
        }
        catch (DbException exception)
        {
            logger.LogError(exception, "The starter festivals were not added because the database is not ready. Apply the database updates and restart.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
