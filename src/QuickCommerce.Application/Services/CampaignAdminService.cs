using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Offers for customers. An administrator can create an offer for chosen stores (or all) and manage every offer; store staff announce
/// offers for their own store only and see and cancel only those that are for their store. Anything else about another store is "not found".
/// </summary>
public sealed class CampaignAdminService(
    ICampaignStore store,
    IAuthorizationScopeService scopeService,
    ICurrentUserContextResolver userContext,
    TimeProvider? timeProvider = null,
    IOfferFeeStore? fees = null,
    PaymentSettings? payments = null,
    IImageStore? images = null,
    IFestivalStore? festivals = null,
    FestivalSettings? festivalSettings = null) : ICampaignAdminService
{
    private const int TitleMax = 160;
    private const int BodyMax = 500;
    private const int MaxProducts = 50;
    private const int MaxDiscountDays = 90;
    private const string NotAllowed = "Only an administrator or a store can manage offers";
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly FestivalSettings themes = festivalSettings ?? new FestivalSettings();

    /// <summary>Who is asking: an administrator (any store), or store staff of one store.</summary>
    private sealed record Actor(bool Admin, Guid OrganizationId, Guid? StoreId, bool Themes);

    private async Task<Actor?> ResolveAsync(CancellationToken cancellationToken)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope?.IsApplicationAdmin == true)
        {
            return new Actor(true, scope.OrganizationId, null, true);
        }

        var context = await userContext.ResolveAsync(cancellationToken);
        return context is { Role: Role.StoreStaff, StoreId: { } storeId } ? new Actor(false, context.OrganizationId, storeId, themes.MayChooseTheme(context)) : null;
    }

    public async Task<CampaignOperationResult<IReadOnlyList<CampaignResponse>>> ListAsync(CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var campaigns = await store.ListCampaignsAsync(cancellationToken);
        var kept = campaigns.Where(campaign => campaign.RemovedAt is null);
        var visible = actor.Admin ? kept : kept.Where(campaign => campaign.Stores.Any(link => link.StoreId == actor.StoreId));
        var shown = visible.OrderByDescending(item => item.StartsAt).ToArray();
        var names = await store.GetProductNamesAsync(shown.SelectMany(item => item.Products).Select(link => link.ProductId).Distinct().ToArray(), cancellationToken);
        return new(CampaignOperationStatus.Succeeded, shown.Select(item => CampaignMapping.ToResponse(item, names)).ToArray());
    }

    public async Task<CampaignOperationResult<CampaignResponse>> CreateAsync(CampaignRequest request, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var problem = Validate(request);
        if (problem is not null)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: problem);
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var startsAt = request.StartsAt is { } at ? at.ToUniversalTime() : now;
        // A start time already past means "now".
        startsAt = startsAt < now ? now : startsAt;

        Festival? festival = null;
        var window = (From: DateTime.MinValue, Until: DateTime.MaxValue);
        if (request.FestivalId is { } festivalId)
        {
            if (!actor.Themes)
            {
                return new(CampaignOperationStatus.Unauthorized, Message: "Only a store manager can use a festival theme");
            }

            festival = festivals is null ? null : await festivals.GetAsync(actor.OrganizationId, festivalId, cancellationToken);
            if (festival is null || festival.Status != Festival.Published)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "That festival is not available");
            }

            window = FestivalRules.Window(festival);
            if (window.Until <= now)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "That festival is over");
            }

            if (festival.StartDate > (themes.Preview ?? FestivalRules.IndianDate(now)).AddDays(themes.UpcomingDays))
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: $"A festival theme can be used from {themes.UpcomingDays} days before the festival");
            }

            if (OfferCardDesigns.Normalize(request.CardDesign) is not null)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "Choose either a festival theme or a card design");
            }

            // An offer made ahead of time without a start begins with the festival.
            if (request.StartsAt is null && startsAt < window.From)
            {
                startsAt = window.From;
            }
        }

        var outside = festival is null ? null : $"Dates must be inside {festival.NameEnglish}: {festival.StartDate:d MMM yyyy} to {festival.EndDate:d MMM yyyy}";
        if (startsAt < window.From || startsAt >= window.Until)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: outside);
        }
        var productIds = (request.ProductIds ?? []).Distinct().ToArray();
        DateTime? endsAt = null;
        if (request.DiscountPercent > 0)
        {
            // With a festival, a discount without an end stops when the festival does.
            endsAt = request.EndsAt?.ToUniversalTime() ?? (festival is null ? null : window.Until);
            if (endsAt is null || endsAt <= startsAt)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "A discount needs an end time after its start");
            }

            if (endsAt > window.Until)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: outside);
            }

            if (endsAt > startsAt.AddDays(MaxDiscountDays))
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: $"A discount can run for up to {MaxDiscountDays} days");
            }

            var products = await store.GetActiveProductsAsync(productIds, cancellationToken);
            if (products.Count != productIds.Length)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "One of the products is not known");
            }
        }

        if (request.ShowCountdown && endsAt is null)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "A countdown needs a discount with an end time");
        }

        var design = OfferCardDesigns.Normalize(request.CardDesign);
        if (!OfferCardDesigns.IsKnown(design))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "That card design is not known");
        }

        if (!BannerSizes.IsKnown(request.BannerSize))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "Banner size must be full or half.");
        }

        if (!PictureShapes.IsKnown(request.PictureShape))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "That picture size is not known");
        }

        if (design is not null && !actor.Admin)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: "Only an administrator can choose a card design");
        }

        if (CardExtras.Problem(request.Ribbon, request.Animation) is { } extras)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: extras);
        }

        var ribbon = CardExtras.NormalizeRibbon(request.Ribbon);
        var animation = CardExtras.NormalizeAnimation(request.Animation);
        if ((ribbon is not null || animation is not null) && !actor.Admin)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: "Only an administrator can add a ribbon or an animation");
        }

        if (request.ShowOnWelcome)
        {
            if (!actor.Admin)
            {
                return new(CampaignOperationStatus.Unauthorized, Message: "Only an administrator can put an offer on the welcome screen");
            }

            // The app learns of offers from its list of banners, which holds discounts and picture messages.
            if (request.DiscountPercent <= 0 && request.ImageUrl is null)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "An offer on the welcome screen needs a discount or a picture");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.WelcomeAnimationUrl) && !request.ShowOnWelcome)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "An animation is for an offer shown on the welcome screen");
        }

        if (AnimationFiles.Problem(request.WelcomeAnimationUrl, request.WelcomeAnimationColor) is { } animationProblem)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: animationProblem);
        }

        if (request.ImageUrl is not null && !OfferImages.IsOwnPath(request.ImageUrl))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "Upload the picture first and use the path it returns");
        }

        var wanted = (request.StoreIds ?? []).Distinct().ToArray();
        if (!actor.Admin)
        {
            // Store staff announce for their own store, and only that.
            if (wanted.Length > 0 && (wanted.Length != 1 || wanted[0] != actor.StoreId))
            {
                return new(CampaignOperationStatus.Unauthorized, Message: "You can only announce offers for your own store");
            }

            wanted = [actor.StoreId!.Value];
        }

        if (wanted.Length > 0)
        {
            var found = await store.GetStoresAsync(wanted, actor.OrganizationId, cancellationToken);
            if (found.Count != wanted.Length)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "One of the stores is not known");
            }
        }

        // Store staff pay a fee to publish (their store's own setting, else the default); an administrator announces for the business, free.
        var fee = !actor.Admin && fees is not null ? await OfferFeeService.EffectiveAsync(fees, actor.StoreId!.Value, cancellationToken) : 0;
        // Showing the offer when the app opens costs an extra fee the administrator sets.
        if (!actor.Admin && fees is not null && request.ShowOnLoad)
        {
            fee += await fees.GetLoadFeeAsync(cancellationToken);
        }

        if (fee > 0 && payments?.Enabled != true)
        {
            return new(CampaignOperationStatus.Conflict, Message: "Online payment is not available right now, so an offer with a fee cannot be published.", Reason: PaymentReasons.PaymentsUnavailable);
        }

        var campaign = new Campaign
        {
            TitleEn = request.TitleEn.Trim(),
            BodyEn = Clean(request.BodyEn) ?? string.Empty,
            TitleMr = Clean(request.TitleMr),
            BodyMr = Clean(request.BodyMr),
            StartsAt = startsAt,
            CreatedAt = now,
            Stores = wanted.Select(id => new CampaignStore { StoreId = id }).ToList(),
            FeePaise = fee,
            PaymentStatus = fee > 0 ? PaymentState.Created : PaymentState.NotRequired,
            Notify = request.Notify,
            ShowOnLoad = request.ShowOnLoad,
            ShowOnWelcome = request.ShowOnWelcome,
            WelcomeAnimationUrl = Clean(request.WelcomeAnimationUrl),
            WelcomeAnimationColor = Clean(request.WelcomeAnimationUrl) is null ? null : Clean(request.WelcomeAnimationColor),
            DiscountPercent = request.DiscountPercent,
            EndsAt = endsAt,
            ImageUrl = request.ImageUrl,
            // The festival's drawing doubles as the card design, which the apps already know how to draw.
            CardDesign = festival is null ? design : OfferCardDesigns.IsKnown(festival.Motif) ? festival.Motif : null,
            FestivalId = festival?.Id,
            Ribbon = ribbon,
            Animation = animation,
            PictureShape = PictureShapes.Normalize(request.PictureShape),
            BannerSize = BannerSizes.Normalize(request.BannerSize),
            // Only an administrator decides where a banner sits among the others.
            BannerOrder = actor.Admin ? request.BannerOrder : 0,
            ShowCountdown = request.ShowCountdown,
            Products = request.DiscountPercent > 0 ? productIds.Select(id => new CampaignProduct { ProductId = id }).ToList() : []
        };
        await store.AddCampaignAsync(campaign, cancellationToken);
        var saved = await store.GetCampaignAsync(campaign.Id, cancellationToken) ?? campaign;
        return new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(saved, await store.GetProductNamesAsync(productIds, cancellationToken)));
    }

    public async Task<CampaignOperationResult<CampaignResponse>> UpdateCardAsync(Guid id, CampaignCardRequest request, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null || !actor.Admin)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: "Only an administrator can change a card design");
        }

        var design = OfferCardDesigns.Normalize(request.CardDesign);
        if (!OfferCardDesigns.IsKnown(design))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "That card design is not known");
        }

        if (!string.IsNullOrWhiteSpace(request.ImageUrl) && !OfferImages.IsOwnPath(request.ImageUrl))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "The picture must be one uploaded here");
        }

        if (CardExtras.Problem(request.Ribbon, request.Animation) is { } extras)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: extras);
        }

        if (AnimationFiles.Problem(request.CardAnimationUrl, request.CardAnimationColor) is { } animationProblem)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: animationProblem);
        }

        if (!BannerSizes.IsKnown(request.BannerSize))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "Banner size must be full or half.");
        }

        if (!PictureShapes.IsKnown(request.PictureShape))
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "That picture size is not known");
        }

        var existing = await store.GetCampaignAsync(id, cancellationToken);
        if (existing is null)
        {
            return new(CampaignOperationStatus.NotFound, Message: "Offer not found");
        }

        if (!existing.IsActive)
        {
            return new(CampaignOperationStatus.Conflict, Message: "A cancelled offer cannot be changed.");
        }

        if (request.ShowCountdown == true && existing.EndsAt is null)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "A countdown needs a discount with an end time");
        }

        var image = string.IsNullOrWhiteSpace(request.ImageUrl) ? null : request.ImageUrl;
        var updated = await store.TrySetCardAsync(id, design, image, CardExtras.NormalizeRibbon(request.Ribbon), CardExtras.NormalizeAnimation(request.Animation),
            keepFestival: design == existing.CardDesign && image == existing.ImageUrl, cancellationToken) ?? existing;
        // Not sent keeps the size; empty goes back to the default.
        if (request.PictureShape is not null)
        {
            updated = await store.SetPictureShapeAsync(id, PictureShapes.Normalize(request.PictureShape), cancellationToken) ?? updated;
        }

        if (request.BannerSize is not null || request.BannerOrder is not null)
        {
            updated = await store.SetBannerLayoutAsync(id, request.BannerSize is null ? updated.BannerSize : BannerSizes.Normalize(request.BannerSize), request.BannerOrder ?? updated.BannerOrder, cancellationToken) ?? updated;
        }

        if (request.ShowCountdown is { } countdown)
        {
            updated = await store.SetShowCountdownAsync(id, countdown, cancellationToken) ?? updated;
        }

        // A colour can be chosen on its own (the card, the top of Home and the product block take it); an animation goes with the colour sent.
        if (request.CardAnimationUrl is not null || request.CardAnimationColor is not null)
        {
            var file = request.CardAnimationUrl is null ? updated.CardAnimationUrl : string.IsNullOrWhiteSpace(request.CardAnimationUrl) ? null : request.CardAnimationUrl.Trim();
            var color = string.IsNullOrWhiteSpace(request.CardAnimationColor) ? null : request.CardAnimationColor.Trim().ToUpperInvariant();
            updated = await store.SetCardAnimationAsync(id, file, color, cancellationToken) ?? updated;
        }

        return new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(updated, await store.GetProductNamesAsync(updated.Products.Select(link => link.ProductId).ToArray(), cancellationToken)));
    }

    public async Task<CampaignOperationResult<CampaignResponse>> EndDiscountAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var existing = await store.GetCampaignAsync(id, cancellationToken);
        if (existing is null || (!actor.Admin && !(existing.Stores.Count == 1 && existing.Stores[0].StoreId == actor.StoreId)))
        {
            return new(CampaignOperationStatus.NotFound, Message: "Offer not found");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var running = existing.IsActive && existing.DiscountPercent > 0 && existing.EndsAt > now;
        if (!running)
        {
            return new(CampaignOperationStatus.Conflict, Message: "This offer has no discount running.", Reason: CampaignReasons.DiscountAlreadyEnded);
        }

        var ended = await store.TryEndDiscountAsync(id, now, cancellationToken) ?? existing;
        return new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(ended, await store.GetProductNamesAsync(ended.Products.Select(link => link.ProductId).ToArray(), cancellationToken)));
    }

    public async Task<CampaignOperationResult<CampaignResponse>> UpdateScheduleAsync(Guid id, CampaignScheduleRequest request, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var existing = await store.GetCampaignAsync(id, cancellationToken);
        if (existing is null || existing.RemovedAt is not null || (!actor.Admin && !(existing.Stores.Count == 1 && existing.Stores[0].StoreId == actor.StoreId)))
        {
            return new(CampaignOperationStatus.NotFound, Message: "Offer not found");
        }

        if (!existing.IsActive)
        {
            return new(CampaignOperationStatus.Conflict, Message: "A cancelled offer cannot be changed.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var sent = existing.PublishedAt is not null;
        var startsAt = existing.StartsAt;
        if (request.StartsAt is { } wantedStart)
        {
            var start = wantedStart.ToUniversalTime();
            if (sent && start != existing.StartsAt)
            {
                return new(CampaignOperationStatus.Conflict, Message: "This offer was already sent, so its start cannot change.", Reason: CampaignReasons.AlreadySent);
            }

            // A start already past means now, as when an offer is made.
            startsAt = sent ? existing.StartsAt : start < now ? now : start;
        }

        var endsAt = existing.EndsAt;
        if (request.EndsAt is { } wantedEnd)
        {
            if (existing.DiscountPercent <= 0)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "Only an offer with a discount has an end time");
            }

            if (existing.EndsAt <= now)
            {
                return new(CampaignOperationStatus.Conflict, Message: "This discount is over.", Reason: CampaignReasons.DiscountAlreadyEnded);
            }

            endsAt = wantedEnd.ToUniversalTime();
        }

        if (existing.DiscountPercent > 0)
        {
            if (endsAt is null || endsAt <= startsAt || endsAt <= now)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: "A discount needs an end time after its start");
            }

            if (endsAt > startsAt.AddDays(MaxDiscountDays))
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: $"A discount can run for up to {MaxDiscountDays} days");
            }
        }

        if (existing.FestivalId is { } festivalId && festivals is not null && await festivals.GetAsync(actor.OrganizationId, festivalId, cancellationToken) is { } festival)
        {
            var window = FestivalRules.Window(festival);
            if (startsAt < window.From || startsAt >= window.Until || endsAt > window.Until)
            {
                return new(CampaignOperationStatus.InvalidRequest, Message: $"Dates must be inside {festival.NameEnglish}: {festival.StartDate:d MMM yyyy} to {festival.EndDate:d MMM yyyy}");
            }
        }

        var updated = await store.TrySetScheduleAsync(id, startsAt, endsAt, cancellationToken) ?? existing;
        return new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(updated, await store.GetProductNamesAsync(updated.Products.Select(link => link.ProductId).ToArray(), cancellationToken)));
    }

    public async Task<CampaignOperationResult<IReadOnlyList<OfferProductChoice>>> SearchProductsAsync(string? search, CancellationToken cancellationToken = default)
    {
        if (await ResolveAsync(cancellationToken) is not { } actor)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var found = await store.SearchActiveProductsAsync(term?.Length > 80 ? term[..80] : term, 30, cancellationToken);
        // A store's own products are offered only to that store (and listed for administrators).
        return new(CampaignOperationStatus.Succeeded, found.Where(item => actor.StoreId is null || item.StoreId is null || item.StoreId == actor.StoreId).Select(item => new OfferProductChoice(item.Id, item.Name, item.Price, item.ImageUrl)).ToArray());
    }

    public async Task<CampaignOperationResult<string>> UploadImageAsync(Stream content, long length, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        if (images is null)
        {
            return new(CampaignOperationStatus.Conflict, Message: "Pictures cannot be saved right now.");
        }

        if (length <= 0 || length > CatalogAdminService.MaxImageBytes)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: "The picture must be 2 MB or smaller.");
        }

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        var extension = CatalogAdminService.ImageType(bytes);
        if (bytes.Length > CatalogAdminService.MaxImageBytes || extension is null)
        {
            return new(CampaignOperationStatus.InvalidRequest, Message: bytes.Length > CatalogAdminService.MaxImageBytes ? "The picture must be 2 MB or smaller." : "Use a JPEG, PNG or WebP picture.");
        }

        // The name is made here, never taken from the upload.
        var path = await images.SaveAsync(OfferImages.Folder, $"{Guid.NewGuid():N}", extension, bytes, cancellationToken);
        return new(CampaignOperationStatus.Succeeded, path);
    }

    public async Task<CampaignOperationResult<CampaignResponse>> CancelAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var existing = await store.GetCampaignAsync(id, cancellationToken);
        // Another store's offer, or an offer for several stores, is not the store's to cancel: it looks like there is none.
        if (existing is null || (!actor.Admin && !(existing.Stores.Count == 1 && existing.Stores[0].StoreId == actor.StoreId)))
        {
            return new(CampaignOperationStatus.NotFound, Message: "Offer not found");
        }

        var campaign = await store.TryCancelCampaignAsync(id, cancellationToken) ?? existing;
        return campaign.PublishedAt is not null
            ? new(CampaignOperationStatus.Conflict, CampaignMapping.ToResponse(campaign), "This offer was already sent and cannot be taken back.", CampaignReasons.AlreadySent)
            : new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(campaign));
    }

    public async Task<CampaignOperationResult<CampaignResponse>> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var actor = await ResolveAsync(cancellationToken);
        if (actor is null)
        {
            return new(CampaignOperationStatus.Unauthorized, Message: NotAllowed);
        }

        var existing = await store.GetCampaignAsync(id, cancellationToken);
        // The same reach as cancelling: staff only an offer for their own store alone. A removed offer is gone.
        if (existing is null || existing.RemovedAt is not null || (!actor.Admin && !(existing.Stores.Count == 1 && existing.Stores[0].StoreId == actor.StoreId)))
        {
            return new(CampaignOperationStatus.NotFound, Message: "Offer not found");
        }

        // One not sent yet is cancelled first, so a fee already paid is refunded. A sent one keeps its fee.
        if (existing.IsActive && existing.PublishedAt is null)
        {
            existing = await store.TryCancelCampaignAsync(id, cancellationToken) ?? existing;
        }

        await store.RemoveCampaignAsync(id, clock.GetUtcNow().UtcDateTime, cancellationToken);
        return new(CampaignOperationStatus.Succeeded, CampaignMapping.ToResponse(await store.GetCampaignAsync(id, cancellationToken) ?? existing));
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private string? Validate(CampaignRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.TitleEn) || (request.Notify && string.IsNullOrWhiteSpace(request.BodyEn)))
        {
            return request.Notify ? "An offer needs an English title and message" : "An offer needs an English title";
        }

        if (request.DiscountPercent is < 0 or > OfferPricing.MaxPercent)
        {
            return $"A discount is between 1 and {OfferPricing.MaxPercent} percent";
        }

        if (request.DiscountPercent == 0 && !request.Notify)
        {
            return "An offer that sends no notification needs a discount";
        }

        if (request.DiscountPercent > 0 && ((request.ProductIds?.Count ?? 0) is 0 or > MaxProducts))
        {
            return $"Choose between 1 and {MaxProducts} products for the discount";
        }

        if (request.TitleEn.Trim().Length > TitleMax || (Clean(request.BodyEn)?.Length ?? 0) > BodyMax || (Clean(request.TitleMr)?.Length ?? 0) > TitleMax || (Clean(request.BodyMr)?.Length ?? 0) > BodyMax)
        {
            return $"A title can be up to {TitleMax} characters and a message up to {BodyMax}";
        }

        if (request.Notify && (Clean(request.TitleMr) is null) != (Clean(request.BodyMr) is null))
        {
            return "Give both the Marathi title and message, or neither";
        }

        if (request.StartsAt is { } startsAt && startsAt.ToUniversalTime() > clock.GetUtcNow().UtcDateTime.AddYears(1))
        {
            return "The start time is too far ahead";
        }

        if ((request.StoreIds?.Count ?? 0) > 200)
        {
            return "Too many stores";
        }

        return null;
    }
}
