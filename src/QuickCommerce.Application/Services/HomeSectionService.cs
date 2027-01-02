using System.Text.RegularExpressions;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>The look of Home's sections: order, on or off, background, box size, rows and an attached offer. One layout for the whole app.</summary>
public sealed partial class HomeSectionService(IHomeSectionStore store, ICurrentUserContextResolver userContext) : IHomeSectionService
{
    public static readonly string[] Sizes = ["small", "medium", "large"];

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Colour();

    /// <summary>Special offer and Only for you start off hidden: the first needs an offer, the second is new.</summary>
    private static bool VisibleByDefault(string key) => key is HomeSectionKeys.BuyAgain or HomeSectionKeys.TodaysDeals;

    public async Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> ForCustomersAsync(CancellationToken cancellationToken = default)
    {
        var all = await MergedAsync(cancellationToken);
        return new(HomeSectionStatus.Succeeded, all.Where(section => section.IsVisible).ToArray());
    }

    public async Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> ForEditingAsync(CancellationToken cancellationToken = default)
    {
        if (!await MayEditAsync(cancellationToken)) return new(HomeSectionStatus.Forbidden, Message: "Only administrators can change Home.");
        return new(HomeSectionStatus.Succeeded, await MergedAsync(cancellationToken));
    }

    public async Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> SaveAsync(SaveHomeSectionsRequest request, CancellationToken cancellationToken = default)
    {
        if (!await MayEditAsync(cancellationToken)) return new(HomeSectionStatus.Forbidden, Message: "Only administrators can change Home.");
        var inputs = request.Sections ?? [];
        if (inputs.Count != HomeSectionKeys.All.Length || inputs.Select(item => item.Key).Distinct().Count() != inputs.Count || inputs.Any(item => item.Key is null || !HomeSectionKeys.All.Contains(item.Key)))
        {
            return new(HomeSectionStatus.Invalid, Message: "Send each of the four sections once.");
        }

        var offers = await store.OfferTitlesAsync(inputs.Where(item => item.CampaignId is not null).Select(item => item.CampaignId!.Value).Distinct().ToArray(), cancellationToken);
        var rows = new List<HomeSection>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var item = inputs[i];
            var size = (item.BoxSize ?? "medium").ToLowerInvariant();
            if (!Sizes.Contains(size)) return new(HomeSectionStatus.Invalid, Message: "Box size must be small, medium or large.");
            if (item.Rows is < 1 or > 3) return new(HomeSectionStatus.Invalid, Message: "Rows must be 1, 2 or 3.");
            if (!string.IsNullOrEmpty(item.Background) && !Colour().IsMatch(item.Background)) return new(HomeSectionStatus.Invalid, Message: "Background must look like #FFD400.");
            if (item.CampaignId is { } offer && !offers.ContainsKey(offer)) return new(HomeSectionStatus.Invalid, Message: "That offer was not found.");
            rows.Add(new HomeSection
            {
                Key = item.Key!,
                SortOrder = i,
                IsVisible = item.IsVisible,
                Background = string.IsNullOrEmpty(item.Background) ? null : item.Background.ToUpperInvariant(),
                BoxSize = size,
                Rows = item.Rows,
                CampaignId = item.CampaignId
            });
        }

        await store.ReplaceAsync(rows, cancellationToken);
        return new(HomeSectionStatus.Succeeded, await MergedAsync(cancellationToken));
    }

    private async Task<bool> MayEditAsync(CancellationToken cancellationToken)
    {
        var context = await userContext.ResolveAsync(cancellationToken);
        return (context is not null && context.Role is Role.ApplicationAdmin or Role.Admin);
    }

    private async Task<IReadOnlyList<HomeSectionDto>> MergedAsync(CancellationToken cancellationToken)
    {
        var saved = (await store.ListAsync(cancellationToken)).ToDictionary(item => item.Key);
        var offers = await store.OfferTitlesAsync(saved.Values.Where(item => item.CampaignId is not null).Select(item => item.CampaignId!.Value).Distinct().ToArray(), cancellationToken);
        var defaults = HomeSectionKeys.All.Select((key, index) => (key, index)).ToArray();
        return defaults
            .Select(entry => saved.TryGetValue(entry.key, out var row)
                ? new HomeSectionDto(row.Key, row.SortOrder, row.IsVisible, row.Background, row.BoxSize, row.Rows, row.CampaignId, row.CampaignId is { } id && offers.TryGetValue(id, out var title) ? title : null)
                : new HomeSectionDto(entry.key, 100 + entry.index, VisibleByDefault(entry.key), null, "medium", 1, null, null))
            .OrderBy(section => section.SortOrder)
            .ToArray();
    }
}
