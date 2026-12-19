namespace QuickCommerce.Domain;

/// <summary>The sections of a store's Home screen that an administrator can restyle.</summary>
public static class HomeSectionKeys
{
    public const string SpecialOffer = "SpecialOffer";
    public const string BuyAgain = "BuyAgain";
    public const string TodaysDeals = "TodaysDeals";
    public const string OnlyForYou = "OnlyForYou";

    /// <summary>In the order they show when nothing has been saved.</summary>
    public static readonly string[] All = [BuyAgain, TodaysDeals, SpecialOffer, OnlyForYou];
}

/// <summary>How one section of Home looks, for every customer in every store. A section with no row uses the defaults.</summary>
public sealed class HomeSection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    /// <summary>Always null: one layout for the whole app. (Kept nullable so a per-store layout can come back.)</summary>
    public Guid? StoreId { get; set; }
    public required string Key { get; set; }
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;

    /// <summary>Background as #RRGGBB; null keeps the page colour.</summary>
    public string? Background { get; set; }

    /// <summary>small, medium or large product boxes.</summary>
    public string BoxSize { get; set; } = "medium";

    /// <summary>How many rows of boxes (1 to 3); the section scrolls sideways for more.</summary>
    public int Rows { get; set; } = 1;

    /// <summary>The offer attached to the section (Special offer: the offer shown; others: its products fill the section).</summary>
    public Guid? CampaignId { get; set; }
}
