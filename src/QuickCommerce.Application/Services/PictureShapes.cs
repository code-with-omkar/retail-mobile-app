namespace QuickCommerce.Application.Services;

/// <summary>
/// The ready sizes an offer's or ad's picture, animation or video can have. The apps draw the space in this shape.
/// Null means the old fixed shape: 2:1 for an offer, 3:1 for an ad.
/// </summary>
public static class PictureShapes
{
    /// <summary>wide 3:1 (1080 x 360), banner 2:1 (1080 x 540), square 1:1 (1080 x 1080), tall 4:5 (1080 x 1350).</summary>
    public static readonly IReadOnlyList<string> All = ["wide", "banner", "square", "tall"];

    public static string? Normalize(string? shape) => string.IsNullOrWhiteSpace(shape) ? null : shape.Trim().ToLowerInvariant();

    public static bool IsKnown(string? shape) => Normalize(shape) is not { } value || All.Contains(value);
}

/// <summary>How wide an offer's banner is on Home: a full row of its own, or half a row shared with the next half banner.</summary>
public static class BannerSizes
{
    public const string Full = "full";
    public const string Half = "half";

    public static bool IsKnown(string? size) => string.IsNullOrWhiteSpace(size) || size.Trim().ToLowerInvariant() is Full or Half;

    public static string Normalize(string? size) => size?.Trim().ToLowerInvariant() == Half ? Half : Full;
}
