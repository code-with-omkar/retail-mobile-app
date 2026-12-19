namespace QuickCommerce.Domain;

/// <summary>A customer's idea for making the app better.</summary>
public sealed class Suggestion
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid UserId { get; set; }
    public required string Text { get; set; }
    public DateTime CreatedAt { get; set; }
}
