namespace QuickCommerce.Application.Services;

/// <summary>Configuration section "Orders" (see docs/CONFIGURATION.md).</summary>
public sealed class OrderSettings
{
    public const string SectionName = "Orders";

    /// <summary>
    /// Whether the platform administrator may accept, pack, change, cancel and assign orders in their own organization's stores.
    /// Off unless switched on, because it widens what that account can do.
    /// </summary>
    public bool PlatformAdminCanOperate { get; set; }
}
