using QuickCommerce.Application.DTOs;
using QuickCommerce.Domain;

namespace QuickCommerce.Application.Interfaces;

public sealed record AddSuggestionRequest(string? Text);

/// <summary>A suggestion as the administrator reads it, with who sent it.</summary>
public sealed record SuggestionDto(Guid Id, string Text, DateTime CreatedAt, string CustomerName, string? CustomerPhone);

public enum SuggestionStatus { Succeeded, Invalid, Forbidden, TooMany }

public sealed record SuggestionResult<T>(SuggestionStatus Status, T? Value = default, string? Message = null);

public interface ISuggestionStore
{
    Task AddAsync(Suggestion suggestion, CancellationToken cancellationToken = default);

    Task<int> CountSinceAsync(Guid userId, DateTime since, CancellationToken cancellationToken = default);

    /// <summary>Newest first.</summary>
    Task<PagedResult<SuggestionDto>> ListAsync(Guid organizationId, int page, int pageSize, CancellationToken cancellationToken = default);
}

public interface ISuggestionService
{
    Task<SuggestionResult<bool>> AddAsync(string? text, CancellationToken cancellationToken = default);

    Task<SuggestionResult<PagedResult<SuggestionDto>>> ListAsync(int page, int pageSize, CancellationToken cancellationToken = default);
}
