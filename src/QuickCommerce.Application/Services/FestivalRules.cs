using System.Globalization;
using System.Text.RegularExpressions;
using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>Configuration section "Festivals" (see docs/CONFIGURATION.md).</summary>
public sealed class FestivalSettings
{
    public const string SectionName = "Festivals";

    /// <summary>How far ahead staff and apps are told about festivals.</summary>
    public int UpcomingDays { get; set; } = 30;

    /// <summary>
    /// For testing only: a date (yyyy-MM-dd) the festival lists count as today, to see a festival's look before its day. Refused in
    /// Production. Nothing else (prices, offers, orders) is affected.
    /// </summary>
    public string? PreviewDate { get; set; }

    public DateOnly? Preview => string.IsNullOrWhiteSpace(PreviewDate) ? null
        : DateOnly.ParseExact(PreviewDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Whether store employees may put a festival theme on an offer too. Off: only the store's manager (and administrators).</summary>
    public bool AllStaffCanChooseTheme { get; set; }

    /// <summary>Whether this member of a store's staff may use festival themes.</summary>
    public bool MayChooseTheme(UserContext? staff) =>
        staff is { Role: Role.StoreStaff, StoreId: not null } && (AllStaffCanChooseTheme || staff.StaffCategory == Domain.StaffCategory.StoreManager);

    public void Validate(bool production)
    {
        if (UpcomingDays is < 1 or > 180)
        {
            throw new InvalidOperationException("Festivals:UpcomingDays must be from 1 to 180.");
        }

        if (!string.IsNullOrWhiteSpace(PreviewDate))
        {
            if (!DateOnly.TryParseExact(PreviewDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            {
                throw new InvalidOperationException("Festivals:PreviewDate must be a date written yyyy-MM-dd, or empty.");
            }

            if (production)
            {
                throw new InvalidOperationException("Festivals:PreviewDate is for testing and cannot be used in Production.");
            }
        }
    }
}

public static partial class FestivalRules
{
    /// <summary>Today's date in India at this moment.</summary>
    public static DateOnly IndianDate(DateTime utc) => DateOnly.FromDateTime(utc + SlotRules.India);

    /// <summary>The moments a festival covers, in UTC: from the start of its first day in India up to, not including, the day after its last.</summary>
    public static (DateTime From, DateTime Until) Window(Festival festival) =>
        (DateTime.SpecifyKind(festival.StartDate.ToDateTime(TimeOnly.MinValue) - SlotRules.India, DateTimeKind.Utc),
         DateTime.SpecifyKind(festival.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue) - SlotRules.India, DateTimeKind.Utc));

    public const int MaxDays = 60;
    private const int MaxName = 60;
    private const int MaxGreeting = 80;
    private const int MaxLine = 120;

    /// <summary>The drawings the apps have: those of the eight festival cards.</summary>
    public static readonly string[] Motifs = ["diwali", "ganesh", "navratri", "holi", "sankranti", "padwa", "eid", "christmas"];

    public static readonly string[] Effects = ["none", "petals", "sparkles", "confetti"];

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex Color();

    public static string? Problem(SaveFestivalRequest request)
    {
        if ((AnimationFiles.Problem(request.WelcomeAnimationUrl, request.WelcomeAnimationColor) ?? AnimationFiles.Problem(request.HeaderAnimationUrl, request.HeaderAnimationColor)) is { } animation)
        {
            return animation + ".";
        }

        if (Text(request.NameEnglish, MaxName, required: true) is false || Text(request.NameMarathi, MaxName, required: true) is false)
        {
            return $"Give the name in English and Marathi, up to {MaxName} characters, without < or >.";
        }

        if (!Text(request.GreetingEnglish, MaxGreeting) || !Text(request.GreetingMarathi, MaxGreeting))
        {
            return $"A greeting can be up to {MaxGreeting} characters, without < or >.";
        }

        if (!Text(request.LineEnglish, MaxLine) || !Text(request.LineMarathi, MaxLine))
        {
            return $"The short line can be up to {MaxLine} characters, without < or >.";
        }

        if (request.StartDate.Year < 2020 || request.EndDate < request.StartDate)
        {
            return "Choose a start date, and an end date on or after it.";
        }

        if (request.EndDate.DayNumber - request.StartDate.DayNumber + 1 > MaxDays)
        {
            return $"A festival can run for up to {MaxDays} days.";
        }

        if (!IsColor(request.BackgroundColor) || !IsColor(request.TextColor) || !IsColor(request.AccentColor))
        {
            return "Colours are written like #B71C1C.";
        }

        if (Key(request.Motif) is { } motif && !Motifs.Contains(motif))
        {
            return "That artwork is not known.";
        }

        if (!Effects.Contains(Key(request.Effect) ?? "none"))
        {
            return "The falling effect is none, petals, sparkles or confetti.";
        }

        return !string.IsNullOrWhiteSpace(request.ImageUrl) && !OfferImages.IsOwnPath(request.ImageUrl) ? "The picture must be one uploaded here." : null;
    }

    private static bool IsColor(string? value) => value is not null && Color().IsMatch(value);

    private static bool Text(string? value, int max, bool required = false) => string.IsNullOrWhiteSpace(value)
        ? !required
        : value.Trim().Length <= max && !value.Any(c => c is '<' or '>' || char.IsControl(c));

    /// <summary>A key as stored: lower case, null for empty.</summary>
    public static string? Key(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    /// <summary>Things to look at again; they never stop a festival being saved.</summary>
    public static IReadOnlyList<string> Warnings(string background, string text)
    {
        var ratio = Contrast(background, text);
        return ratio < 4.5 ? [$"The text colour is hard to read on this background (contrast {ratio.ToString("0.0", CultureInfo.InvariantCulture)}, aim for 4.5 or more)."] : [];
    }

    /// <summary>The WCAG contrast of two colours, from 1 (the same) to 21 (black on white).</summary>
    public static double Contrast(string first, string second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(string color)
    {
        double Channel(int at)
        {
            var value = int.Parse(color.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Channel(1) + 0.7152 * Channel(3) + 0.0722 * Channel(5);
    }

    public static bool Overlap(DateOnly start, DateOnly end, DateOnly otherStart, DateOnly otherEnd) => start <= otherEnd && otherStart <= end;
}
