using QuickCommerce.Application.DTOs;
using QuickCommerce.Application.Interfaces;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>The suggestion box: customers write, administrators read.</summary>
public sealed class SuggestionService(ISuggestionStore store, ICurrentUserContextResolver userContext, TimeProvider? timeProvider = null) : ISuggestionService
{
    public const int MaxLength = 1000;
    public const int PerDay = 5;
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public async Task<SuggestionResult<bool>> AddAsync(string? text, CancellationToken cancellationToken = default)
    {
        var context = await userContext.ResolveAsync(cancellationToken);
        if (context is null || context.Role != Role.Customer)
        {
            return new(SuggestionStatus.Forbidden, Message: "Only customers can send a suggestion.");
        }

        var trimmed = text?.Trim() ?? "";
        if (trimmed.Length is < 5 or > MaxLength)
        {
            return new(SuggestionStatus.Invalid, Message: "Write between 5 and 1000 characters.");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        if (await store.CountSinceAsync(context.UserId, now.AddDays(-1), cancellationToken) >= PerDay)
        {
            return new(SuggestionStatus.TooMany, Message: "You have sent several suggestions today. Please try again tomorrow.");
        }

        await store.AddAsync(new Suggestion { Id = Guid.NewGuid(), OrganizationId = context.OrganizationId, UserId = context.UserId, Text = trimmed, CreatedAt = now }, cancellationToken);
        return new(SuggestionStatus.Succeeded, true);
    }

    public async Task<SuggestionResult<PagedResult<SuggestionDto>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var context = await userContext.ResolveAsync(cancellationToken);
        if (context is null || context.Role is not (Role.ApplicationAdmin or Role.Admin))
        {
            return new(SuggestionStatus.Forbidden, Message: "Only administrators can read suggestions.");
        }

        return new(SuggestionStatus.Succeeded, await store.ListAsync(context.OrganizationId, Math.Max(page, 1), Math.Clamp(pageSize, 1, 100), cancellationToken));
    }
}
