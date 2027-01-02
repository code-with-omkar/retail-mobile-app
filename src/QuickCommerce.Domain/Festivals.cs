namespace QuickCommerce.Domain;

/// <summary>
/// A festival an organization celebrates: when it runs and how the customer app looks while it does. Dates are days in India, both included.
/// Only a published festival is shown to customers, and published festivals never share a day, so there is one look at a time.
/// </summary>
public sealed class Festival
{
	public const string Draft = "Draft";
	public const string Published = "Published";
	public const string SwitchedOff = "Off";

	public Guid Id { get; set; } = Guid.NewGuid();
	public Guid OrganizationId { get; set; }
	public required string NameEnglish { get; set; }
	public required string NameMarathi { get; set; }

	/// <summary>The greeting on Home, such as "Merry Christmas". Without one the name is used.</summary>
	public string? GreetingEnglish { get; set; }
	public string? GreetingMarathi { get; set; }
	public string? LineEnglish { get; set; }
	public string? LineMarathi { get; set; }

	public DateOnly StartDate { get; set; }
	public DateOnly EndDate { get; set; }

	/// <summary>Colours as #RRGGBB.</summary>
	public required string BackgroundColor { get; set; }
	public required string TextColor { get; set; }
	public required string AccentColor { get; set; }

	/// <summary>One of the drawings the apps know. Null draws none.</summary>
	public string? Motif { get; set; }

	/// <summary>What falls over the Home screen: petals, sparkles, confetti or none.</summary>
	public required string Effect { get; set; }

	/// <summary>A banner picture this API saved under /media/offers; it replaces the drawing.</summary>
	public string? ImageUrl { get; set; }

	/// <summary>Whether the customer app opens with this festival's welcome screen while it runs.</summary>
	public bool ShowOnWelcome { get; set; }

	/// <summary>A Lottie animation for the welcome screen, and the colour painted around it.</summary>
	public string? WelcomeAnimationUrl { get; set; }
	public string? WelcomeAnimationColor { get; set; }

	/// <summary>A Lottie animation for the top of Home, and the colour painted around it.</summary>
	public string? HeaderAnimationUrl { get; set; }
	public string? HeaderAnimationColor { get; set; }
	public string Status { get; set; } = Draft;
	public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
	public string? CreatedBy { get; set; }
	public DateTime? UpdatedAt { get; set; }
}
