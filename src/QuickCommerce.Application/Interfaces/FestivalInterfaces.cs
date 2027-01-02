using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

/// <summary>What an administrator sends to make or change a festival.</summary>
public sealed record SaveFestivalRequest(
    string NameEnglish,
    string NameMarathi,
    DateOnly StartDate,
    DateOnly EndDate,
    string BackgroundColor,
    string TextColor,
    string AccentColor,
    string Effect = "none",
    string? Motif = null,
    string? GreetingEnglish = null,
    string? GreetingMarathi = null,
    string? LineEnglish = null,
    string? LineMarathi = null,
    string? ImageUrl = null,
    bool ShowOnWelcome = false,
    string? WelcomeAnimationUrl = null,
    string? WelcomeAnimationColor = null,
    string? HeaderAnimationUrl = null,
    string? HeaderAnimationColor = null);

/// <summary>A festival as the portal shows it.</summary>
/// <param name="Status">Draft, Published or Off.</param>
/// <param name="When">Running, Upcoming or Past, by today's date in India.</param>
/// <param name="Warnings">Things worth a second look, such as text that is hard to read. They do not stop saving.</param>
public sealed record FestivalResponse(
    Guid Id,
    string NameEnglish,
    string NameMarathi,
    string? GreetingEnglish,
    string? GreetingMarathi,
    string? LineEnglish,
    string? LineMarathi,
    DateOnly StartDate,
    DateOnly EndDate,
    string BackgroundColor,
    string TextColor,
    string AccentColor,
    string? Motif,
    string Effect,
    string? ImageUrl,
    string Status,
    string When,
    IReadOnlyList<string> Warnings,
    bool ShowOnWelcome = false,
    string? WelcomeAnimationUrl = null,
    string? WelcomeAnimationColor = null,
    string? HeaderAnimationUrl = null,
    string? HeaderAnimationColor = null);

/// <summary>A published festival as the apps show it.</summary>
public sealed record PublicFestival(
    Guid Id,
    string NameEnglish,
    string NameMarathi,
    string? GreetingEnglish,
    string? GreetingMarathi,
    string? LineEnglish,
    string? LineMarathi,
    DateOnly StartDate,
    DateOnly EndDate,
    string BackgroundColor,
    string TextColor,
    string AccentColor,
    string? Motif,
    string Effect,
    string? ImageUrl,
    bool ShowOnWelcome = false,
    string? WelcomeAnimationUrl = null,
    string? WelcomeAnimationColor = null,
    string? HeaderAnimationUrl = null,
    string? HeaderAnimationColor = null);

/// <summary>
/// What a store's customers see. <see cref="Today"/> is the date the server counts with, <see cref="Current"/> the festival on that day, and
/// <see cref="Upcoming"/> the ones starting soon, so the app can keep them for a poor connection.
/// </summary>
public sealed record FestivalCalendar(DateOnly Today, PublicFestival? Current, IReadOnlyList<PublicFestival> Upcoming);

/// <summary>A saved animation. <paramref name="SuggestedColor"/> is a background taken from the file, or null.</summary>
public sealed record UploadedAnimation(string Url, int Width, int Height, double Seconds, string? SuggestedColor);

public enum FestivalStatus
{
    Succeeded,
    Invalid,
    Forbidden,
    NotFound,
    Conflict,
}

public sealed record FestivalResult<T>(FestivalStatus Status, T? Value = default, string? Message = null);

public interface IFestivalService
{
    Task<FestivalResult<IReadOnlyList<FestivalResponse>>> ListAsync(CancellationToken cancellationToken = default);
    Task<FestivalResult<FestivalResponse>> CreateAsync(SaveFestivalRequest request, CancellationToken cancellationToken = default);
    Task<FestivalResult<FestivalResponse>> UpdateAsync(Guid id, SaveFestivalRequest request, CancellationToken cancellationToken = default);
    Task<FestivalResult<FestivalResponse>> PublishAsync(Guid id, CancellationToken cancellationToken = default);
    Task<FestivalResult<FestivalResponse>> SwitchOffAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>A draft of the same festival one year later, to correct the dates of.</summary>
    Task<FestivalResult<FestivalResponse>> CopyToNextYearAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Checks and keeps a Lottie file, answering its address and what it is like. Administrators only.</summary>
    Task<FestivalResult<UploadedAnimation>> UploadAnimationAsync(Stream content, long length, CancellationToken cancellationToken = default);

    /// <summary>Only a draft can be deleted.</summary>
    Task<FestivalResult<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>For staff: the published festivals running now or starting soon.</summary>
    Task<FestivalResult<IReadOnlyList<PublicFestival>>> ForStaffAsync(CancellationToken cancellationToken = default);

    Task<FestivalResult<FestivalCalendar>> ForStoreAsync(Guid storeId, CancellationToken cancellationToken = default);
}

public interface IFestivalStore
{
    Task<IReadOnlyList<Festival>> ListAsync(Guid organizationId, CancellationToken cancellationToken = default);
    Task<Festival?> GetAsync(Guid organizationId, Guid id, CancellationToken cancellationToken = default);
    Task<Guid?> GetStoreOrganizationAsync(Guid storeId, CancellationToken cancellationToken = default);

    /// <summary>Published festivals with at least one day between <paramref name="from"/> and <paramref name="to"/>, earliest first.</summary>
    Task<IReadOnlyList<Festival>> ListPublishedAsync(Guid organizationId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default);

    Task AddAsync(Festival festival, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves the festival. When it is published, the save happens only if no other published festival of the organization shares a day with it,
    /// checked and saved as one step; otherwise the one in the way is returned and nothing changes.
    /// </summary>
    Task<Festival?> SaveAsync(Festival festival, CancellationToken cancellationToken = default);

    Task DeleteAsync(Festival festival, CancellationToken cancellationToken = default);
}
