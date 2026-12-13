using QuickCommerce.Application.DTOs;
using System.Security.Cryptography;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>
/// Refer a friend. A customer shares a code; a friend who has not ordered yet enters it and gets a personal coupon; when that friend's first
/// order is delivered the referrer gets one too. What each coupon is worth is the administrator's setting.
/// </summary>
public sealed class ReferralService(
    IReferralStore store,
    ICouponStore coupons,
    IAuthorizationScopeService scopeService,
    ICurrentUserContextResolver userContext,
    TimeProvider? timeProvider = null) : IReferralService
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public static ReferralSettingsDto Off { get; } = new(false, 0, 0, 0, 30);

    private static ReferralSettingsDto Dto(ReferralSettings? row) => row is null ? Off : new(row.IsEnabled, row.FriendAmount, row.ReferrerAmount, row.MinOrder, row.ValidDays);

    /// <summary>Null when the settings are fine.</summary>
    public static string? Problem(ReferralSettingsDto request)
    {
        if (request.FriendAmount is < 0 or > 10_000 || request.ReferrerAmount is < 0 or > 10_000 || decimal.Round(request.FriendAmount, 2) != request.FriendAmount || decimal.Round(request.ReferrerAmount, 2) != request.ReferrerAmount)
        {
            return "Each bonus must be between 0 and 10,000 rupees, with at most 2 decimals.";
        }

        if (request.MinOrder is < 0 or > 100_000 || decimal.Round(request.MinOrder, 2) != request.MinOrder)
        {
            return "The minimum order must be between 0 and 1,00,000 rupees, with at most 2 decimals.";
        }

        if (request.ValidDays is < 1 or > 365)
        {
            return "A coupon can last 1 to 365 days.";
        }

        return request.IsEnabled && request.FriendAmount == 0 && request.ReferrerAmount == 0 ? "Give at least one of the two a bonus, or switch referrals off." : null;
    }

    private static string NewCode(string prefix, int length)
    {
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return prefix + new string(chars);
    }

    private async Task<UserContext?> CustomerAsync(CancellationToken cancellationToken)
    {
        var context = await userContext.ResolveAsync(cancellationToken);
        return context is { Role: Role.Customer } ? context : null;
    }

    public async Task<ReferralResult<ReferralSummary>> MineAsync(CancellationToken cancellationToken = default)
    {
        if (await CustomerAsync(cancellationToken) is not { } me)
        {
            return new(ReferralStatus.Forbidden, Message: "Sign in to refer a friend.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var settings = Dto(await store.GetSettingsAsync(me.OrganizationId, cancellationToken));
        var code = settings.IsEnabled ? await store.GetOrCreateCodeAsync(me.UserId, cancellationToken) : null;
        var invited = await store.ListByReferrerAsync(me.UserId, cancellationToken);
        var mine = await store.GetByReferredAsync(me.UserId, cancellationToken);
        var canEnter = settings.IsEnabled && mine is null && !await coupons.HasOrdersAsync(me.UserId, cancellationToken);
        var list = new List<ReferralCouponDto>();
        foreach (var coupon in await store.ListCouponsAsync(me.UserId, cancellationToken))
        {
            var reason = mine?.FriendCouponId == coupon.Id ? "Welcome" : "Friend";
            var status = coupon.UsedCount > 0 ? "Used" : coupon.EndsAt is { } ends && ends <= now ? "Expired" : "Available";
            list.Add(new ReferralCouponDto(coupon.Code, coupon.Value, coupon.MinSubtotal, coupon.EndsAt is { } e ? DateTime.SpecifyKind(e, DateTimeKind.Utc) : null, status, reason));
        }

        return new(ReferralStatus.Succeeded, new ReferralSummary(code, settings, invited.Count, invited.Count(item => item.RewardedAt is not null), canEnter, list));
    }

    public async Task<ReferralResult<ApplyReferralResult>> ApplyAsync(string? code, CancellationToken cancellationToken = default)
    {
        if (await CustomerAsync(cancellationToken) is not { } me)
        {
            return new(ReferralStatus.Forbidden, Message: "Sign in to enter a friend's code.");
        }

        var settingsRow = await store.GetSettingsAsync(me.OrganizationId, cancellationToken);
        if (settingsRow is not { IsEnabled: true })
        {
            return new(ReferralStatus.Invalid, Message: "Referrals are not available right now.");
        }

        var typed = CouponRules.Normalize(code);
        if (typed.Length is < 4 or > 12 || await store.FindUserIdByCodeAsync(me.OrganizationId, typed, cancellationToken) is not { } referrer)
        {
            return new(ReferralStatus.NotFound, Message: "That code is not valid.");
        }

        if (referrer == me.UserId)
        {
            return new(ReferralStatus.Invalid, Message: "You cannot use your own code.");
        }

        if (await store.GetByReferredAsync(me.UserId, cancellationToken) is not null)
        {
            return new(ReferralStatus.Conflict, Message: "You have already entered a friend's code.");
        }

        if (await coupons.HasOrdersAsync(me.UserId, cancellationToken))
        {
            return new(ReferralStatus.Invalid, Message: "A friend's code works before your first order.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var coupon = Personal(me, settingsRow, settingsRow.FriendAmount, "Welcome bonus: a friend's code", now);
            var referral = new Referral { OrganizationId = me.OrganizationId, ReferrerUserId = referrer, ReferredUserId = me.UserId, CreatedAt = now, FriendCouponId = coupon.Id };
            if (await store.AddAsync(referral, coupon, cancellationToken))
            {
                return new(ReferralStatus.Succeeded, new ApplyReferralResult(coupon.Code, coupon.Value, coupon.MinSubtotal, coupon.EndsAt!.Value));
            }

            // Either a clash of random codes (try again) or the same friend entered a code twice at once.
            if (await store.GetByReferredAsync(me.UserId, cancellationToken) is not null)
            {
                return new(ReferralStatus.Conflict, Message: "You have already entered a friend's code.");
            }
        }

        return new(ReferralStatus.Conflict, Message: "Could not give the bonus. Please try again.");
    }

    /// <summary>A coupon only <paramref name="owner"/> can use: a flat amount off an order of at least the minimum, used once, for the set days.</summary>
    private static Coupon Personal(UserContext owner, ReferralSettings settings, decimal amount, string description, DateTime now) => new()
    {
        OrganizationId = owner.OrganizationId,
        Code = NewCode("RF", 8),
        Description = description,
        Kind = CouponKinds.Flat,
        Value = amount,
        MinSubtotal = settings.MinOrder,
        StartsAt = now,
        EndsAt = now.AddDays(settings.ValidDays),
        TotalLimit = 1,
        PerCustomerLimit = 1,
        OwnerUserId = owner.UserId,
        CreatedAt = now,
        CreatedBy = "referral",
    };

    public async Task OrderDeliveredAsync(Guid customerUserId, CancellationToken cancellationToken = default)
    {
        if (await store.GetByReferredAsync(customerUserId, cancellationToken) is not { RewardedAt: null } referral)
        {
            return;
        }

        var settings = await store.GetSettingsAsync(referral.OrganizationId, cancellationToken);
        if (settings is not { IsEnabled: true } || settings.ReferrerAmount <= 0)
        {
            return;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var owner = new UserContext(referral.ReferrerUserId, referral.OrganizationId, null, Role.Customer);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var coupon = Personal(owner, settings, settings.ReferrerAmount, "Referral bonus: your friend's first order", now);
            if (await store.RewardAsync(referral.Id, coupon, now, cancellationToken))
            {
                return;
            }

            if (await store.GetByReferredAsync(customerUserId, cancellationToken) is { RewardedAt: not null })
            {
                return;
            }
        }
    }

    public async Task<ReferralResult<ReferralSettingsDto>> GetSettingsAsync(CancellationToken cancellationToken = default)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope?.IsApplicationAdmin != true)
        {
            return new(ReferralStatus.Forbidden, Message: "Only an administrator can manage referrals.");
        }

        return new(ReferralStatus.Succeeded, Dto(await store.GetSettingsAsync(scope.OrganizationId, cancellationToken)));
    }

    public async Task<ReferralResult<ReferralSettingsDto>> SaveSettingsAsync(ReferralSettingsDto request, CancellationToken cancellationToken = default)
    {
        var scope = await scopeService.ResolveAsync(cancellationToken);
        if (scope?.IsApplicationAdmin != true)
        {
            return new(ReferralStatus.Forbidden, Message: "Only an administrator can manage referrals.");
        }

        if (Problem(request) is { } problem)
        {
            return new(ReferralStatus.Invalid, Message: problem);
        }

        await store.SaveSettingsAsync(new ReferralSettings
        {
            OrganizationId = scope.OrganizationId,
            IsEnabled = request.IsEnabled,
            FriendAmount = request.FriendAmount,
            ReferrerAmount = request.ReferrerAmount,
            MinOrder = request.MinOrder,
            ValidDays = request.ValidDays,
            UpdatedAt = clock.GetUtcNow().UtcDateTime,
        }, cancellationToken);
        return new(ReferralStatus.Succeeded, request);
    }
}
