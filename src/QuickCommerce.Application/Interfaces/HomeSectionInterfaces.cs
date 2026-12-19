using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

public enum HomeSectionStatus { Succeeded, Invalid, Forbidden, NotFound }

public sealed record HomeSectionResult<T>(HomeSectionStatus Status, T? Value = default, string? Message = null);

/// <summary>One section as the customer app and the portal see it.</summary>
public sealed record HomeSectionDto(string Key, int SortOrder, bool IsVisible, string? Background, string BoxSize, int Rows, Guid? CampaignId, string? CampaignTitle);

public sealed record HomeSectionInput(string? Key, bool IsVisible, string? Background = null, string? BoxSize = null, int Rows = 1, Guid? CampaignId = null);

public sealed record SaveHomeSectionsRequest(IReadOnlyList<HomeSectionInput>? Sections);

public interface IHomeSectionStore
{
    Task<IReadOnlyList<HomeSection>> ListAsync(CancellationToken cancellationToken = default);
    Task ReplaceAsync(IReadOnlyList<HomeSection> sections, CancellationToken cancellationToken = default);

    /// <summary>Titles of the offers that exist (an id that is not here is not an offer).</summary>
    Task<IReadOnlyDictionary<Guid, string>> OfferTitlesAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
}

public interface IHomeSectionService
{
    /// <summary>What the customer app draws: the visible sections in order, with defaults for anything not saved. Public, the same in every store.</summary>
    Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> ForCustomersAsync(CancellationToken cancellationToken = default);

    /// <summary>All four sections (hidden ones too) for the portal's editor.</summary>
    Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> ForEditingAsync(CancellationToken cancellationToken = default);

    Task<HomeSectionResult<IReadOnlyList<HomeSectionDto>>> SaveAsync(SaveHomeSectionsRequest request, CancellationToken cancellationToken = default);
}
