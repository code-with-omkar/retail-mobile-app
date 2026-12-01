using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>The festival calendar: administrators make it, staff and the apps read what is published.</summary>
public sealed class FestivalService(
    IFestivalStore festivals,
    IAuthorizationScopeService scopeService,
    FestivalSettings? settings = null,
    TimeProvider? timeProvider = null,
    ICurrentUserContextResolver? userContext = null,
    IImageStore? files = null) : IFestivalService
{
    private const string NotAllowed = "Only an administrator can manage festivals.";
    private const string Missing = "Festival not found.";
    private readonly FestivalSettings settings = settings ?? new FestivalSettings();
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    /// <summary>Today in India, unless a preview date is set for testing.</summary>
    private DateOnly Today => settings.Preview ?? FestivalRules.IndianDate(clock.GetUtcNow().UtcDateTime);

    private async Task<AuthorizationScope?> AdministratorAsync(CancellationToken cancellationToken)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        return scope?.IsApplicationAdmin == true ? scope : null;
    }

    public async Task<FestivalResult<UploadedAnimation>> UploadAnimationAsync(Stream content, long length, CancellationToken cancellationToken = default)
    {
        if (await AdministratorAsync(cancellationToken) is null)
        {
            return new(FestivalStatus.Forbidden, Message: "Only an administrator can upload an animation.");
        }

        if (files is null)
        {
            return new(FestivalStatus.Conflict, Message: "Animations cannot be saved right now.");
        }

        if (length is <= 0 or > AnimationFiles.MaxVideoBytes)
        {
            return new(FestivalStatus.Invalid, Message: $"The file must be {AnimationFiles.MaxVideoBytes / 1024 / 1024} MB or smaller.");
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var (problem, accepted) = AnimationFiles.Accept(bytes);
        if (accepted is null)
        {
            return new(FestivalStatus.Invalid, Message: problem);
        }

        // The name is made here, never taken from the upload.
        var path = await files.SaveAsync(AnimationFiles.Folder, $"{Guid.NewGuid():N}", accepted.Extension, accepted.Content, cancellationToken);
        var info = accepted.Info;
        return new(FestivalStatus.Succeeded, new UploadedAnimation(path, info.Width, info.Height, info.Seconds, info.SuggestedColor));
    }

    public async Task<FestivalResult<IReadOnlyList<FestivalResponse>>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (await AdministratorAsync(cancellationToken) is not { } scope)
        {
            return new(FestivalStatus.Forbidden, Message: NotAllowed);
        }

        var today = Today;
        var all = await festivals.ListAsync(scope.OrganizationId, cancellationToken);
        return new(FestivalStatus.Succeeded, all.OrderByDescending(item => item.StartDate).ThenBy(item => item.NameEnglish).Select(item => Map(item, today)).ToArray());
    }

    public async Task<FestivalResult<FestivalResponse>> CreateAsync(SaveFestivalRequest request, CancellationToken cancellationToken = default)
    {
        if (await AdministratorAsync(cancellationToken) is not { } scope)
        {
            return new(FestivalStatus.Forbidden, Message: NotAllowed);
        }

        if (FestivalRules.Problem(request) is { } problem)
        {
            return new(FestivalStatus.Invalid, Message: problem);
        }

        var festival = New(scope, request);
        await festivals.AddAsync(festival, cancellationToken);
        return new(FestivalStatus.Succeeded, Map(festival, Today));
    }

    public async Task<FestivalResult<FestivalResponse>> UpdateAsync(Guid id, SaveFestivalRequest request, CancellationToken cancellationToken = default) =>
        await ChangeAsync(id, festival =>
        {
            if (FestivalRules.Problem(request) is { } problem)
            {
                return problem;
            }

            Fill(festival, request);
            return null;
        }, cancellationToken);

    public async Task<FestivalResult<FestivalResponse>> PublishAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var today = Today;
        return await ChangeAsync(id, festival =>
        {
            if (festival.EndDate < today)
            {
                return "This festival is over. Correct its dates before publishing it.";
            }

            festival.Status = Festival.Published;
            return null;
        }, cancellationToken);
    }

    public async Task<FestivalResult<FestivalResponse>> SwitchOffAsync(Guid id, CancellationToken cancellationToken = default) =>
        await ChangeAsync(id, festival =>
        {
            festival.Status = Festival.SwitchedOff;
            return null;
        }, cancellationToken);

    private async Task<FestivalResult<FestivalResponse>> ChangeAsync(Guid id, Func<Festival, string?> change, CancellationToken cancellationToken)
    {
        if (await AdministratorAsync(cancellationToken) is not { } scope)
        {
            return new(FestivalStatus.Forbidden, Message: NotAllowed);
        }

        if (await festivals.GetAsync(scope.OrganizationId, id, cancellationToken) is not { } festival)
        {
            return new(FestivalStatus.NotFound, Message: Missing);
        }

        if (change(festival) is { } problem)
        {
            return new(FestivalStatus.Invalid, Message: problem);
        }

        festival.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        return await festivals.SaveAsync(festival, cancellationToken) is { } inTheWay
            ? new(FestivalStatus.Conflict, Message: $"{inTheWay.NameEnglish} is already published from {inTheWay.StartDate:d MMM yyyy} to {inTheWay.EndDate:d MMM yyyy}. Published festivals cannot share a day.")
            : new(FestivalStatus.Succeeded, Map(festival, Today));
    }

    public async Task<FestivalResult<FestivalResponse>> CopyToNextYearAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await AdministratorAsync(cancellationToken) is not { } scope)
        {
            return new(FestivalStatus.Forbidden, Message: NotAllowed);
        }

        if (await festivals.GetAsync(scope.OrganizationId, id, cancellationToken) is not { } source)
        {
            return new(FestivalStatus.NotFound, Message: Missing);
        }

        var copy = New(scope, new SaveFestivalRequest(
            source.NameEnglish, source.NameMarathi, source.StartDate.AddYears(1), source.EndDate.AddYears(1), source.BackgroundColor, source.TextColor,
            source.AccentColor, source.Effect, source.Motif, source.GreetingEnglish, source.GreetingMarathi, source.LineEnglish, source.LineMarathi, source.ImageUrl, source.ShowOnWelcome,
            source.WelcomeAnimationUrl, source.WelcomeAnimationColor, source.HeaderAnimationUrl, source.HeaderAnimationColor));
        await festivals.AddAsync(copy, cancellationToken);
        return new(FestivalStatus.Succeeded, Map(copy, Today));
    }

    public async Task<FestivalResult<bool>> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (await AdministratorAsync(cancellationToken) is not { } scope)
        {
            return new(FestivalStatus.Forbidden, Message: NotAllowed);
        }

        if (await festivals.GetAsync(scope.OrganizationId, id, cancellationToken) is not { } festival)
        {
            return new(FestivalStatus.NotFound, Message: Missing);
        }

        if (festival.Status != Festival.Draft)
        {
            return new(FestivalStatus.Conflict, Message: "Only a draft can be deleted. Switch this festival off instead.");
        }

        await festivals.DeleteAsync(festival, cancellationToken);
        return new(FestivalStatus.Succeeded, true);
    }

    public async Task<FestivalResult<IReadOnlyList<PublicFestival>>> ForStaffAsync(CancellationToken cancellationToken = default)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope is null || !(scope.IsApplicationAdmin || scope.RoleCodes.Contains("StoreStaff")))
        {
            return new(FestivalStatus.Forbidden, Message: "Only administrators and store staff can see this.");
        }

        // Staff who may not use themes are given none to pick.
        if (!scope.IsApplicationAdmin && !settings.MayChooseTheme(userContext is null ? null : await userContext.ResolveAsync(cancellationToken)))
        {
            return new(FestivalStatus.Succeeded, []);
        }

        var today = Today;
        var found = await festivals.ListPublishedAsync(scope.OrganizationId, today, today.AddDays(settings.UpcomingDays), cancellationToken);
        return new(FestivalStatus.Succeeded, found.Select(FestivalMapping.Public).ToArray());
    }

    public async Task<FestivalResult<FestivalCalendar>> ForStoreAsync(Guid storeId, CancellationToken cancellationToken = default)
    {
        if (await festivals.GetStoreOrganizationAsync(storeId, cancellationToken) is not { } organizationId)
        {
            return new(FestivalStatus.NotFound, Message: "Store not found.");
        }

        var today = Today;
        var found = await festivals.ListPublishedAsync(organizationId, today, today.AddDays(settings.UpcomingDays), cancellationToken);
        var current = found.FirstOrDefault(item => item.StartDate <= today && today <= item.EndDate);
        return new(FestivalStatus.Succeeded, new FestivalCalendar(today, current is null ? null : FestivalMapping.Public(current),
            found.Where(item => item.StartDate > today).Select(FestivalMapping.Public).ToArray()));
    }

    private Festival New(AuthorizationScope scope, SaveFestivalRequest request)
    {
        var festival = new Festival
        {
            OrganizationId = scope.OrganizationId, NameEnglish = "", NameMarathi = "", BackgroundColor = "", TextColor = "", AccentColor = "", Effect = "none",
            CreatedAt = clock.GetUtcNow().UtcDateTime, CreatedBy = scope.UserId.ToString()
        };
        Fill(festival, request);
        return festival;
    }

    private static void Fill(Festival festival, SaveFestivalRequest request)
    {
        static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        festival.NameEnglish = request.NameEnglish.Trim();
        festival.NameMarathi = request.NameMarathi.Trim();
        festival.GreetingEnglish = Optional(request.GreetingEnglish);
        festival.GreetingMarathi = Optional(request.GreetingMarathi);
        festival.LineEnglish = Optional(request.LineEnglish);
        festival.LineMarathi = Optional(request.LineMarathi);
        festival.StartDate = request.StartDate;
        festival.EndDate = request.EndDate;
        festival.BackgroundColor = request.BackgroundColor.ToUpperInvariant();
        festival.TextColor = request.TextColor.ToUpperInvariant();
        festival.AccentColor = request.AccentColor.ToUpperInvariant();
        festival.Motif = FestivalRules.Key(request.Motif);
        festival.Effect = FestivalRules.Key(request.Effect) ?? "none";
        festival.ImageUrl = Optional(request.ImageUrl);
        festival.ShowOnWelcome = request.ShowOnWelcome;
        festival.WelcomeAnimationUrl = Optional(request.WelcomeAnimationUrl);
        festival.WelcomeAnimationColor = festival.WelcomeAnimationUrl is null ? null : Optional(request.WelcomeAnimationColor)?.ToUpperInvariant();
        festival.HeaderAnimationUrl = Optional(request.HeaderAnimationUrl);
        festival.HeaderAnimationColor = festival.HeaderAnimationUrl is null ? null : Optional(request.HeaderAnimationColor)?.ToUpperInvariant();
    }

    private static FestivalResponse Map(Festival item, DateOnly today) => new(
        item.Id, item.NameEnglish, item.NameMarathi, item.GreetingEnglish, item.GreetingMarathi, item.LineEnglish, item.LineMarathi, item.StartDate, item.EndDate,
        item.BackgroundColor, item.TextColor, item.AccentColor, item.Motif, item.Effect, item.ImageUrl, item.Status,
        item.EndDate < today ? "Past" : item.StartDate > today ? "Upcoming" : "Running",
        FestivalRules.Warnings(item.BackgroundColor, item.TextColor), item.ShowOnWelcome, item.WelcomeAnimationUrl, item.WelcomeAnimationColor, item.HeaderAnimationUrl, item.HeaderAnimationColor);
}

public static class FestivalMapping
{
    public static PublicFestival Public(Festival item) => new(
        item.Id, item.NameEnglish, item.NameMarathi, item.GreetingEnglish, item.GreetingMarathi, item.LineEnglish, item.LineMarathi, item.StartDate, item.EndDate,
        item.BackgroundColor, item.TextColor, item.AccentColor, item.Motif, item.Effect, item.ImageUrl, item.ShowOnWelcome, item.WelcomeAnimationUrl, item.WelcomeAnimationColor, item.HeaderAnimationUrl, item.HeaderAnimationColor);
}
