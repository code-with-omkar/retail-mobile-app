using QuickCommerce.Domain;

namespace QuickCommerce.Application.Services;

/// <summary>Which documents an application needs, and how an uploaded file is recognized.</summary>
public static class StoreDocumentRules
{
    private static readonly StoreDocumentType[] Always = [StoreDocumentType.PanCard, StoreDocumentType.OwnerIdProof, StoreDocumentType.CancelledCheque];

    public static string Label(StoreDocumentType type) => type switch
    {
        StoreDocumentType.PanCard => "PAN card",
        StoreDocumentType.OwnerIdProof => "Owner ID proof",
        StoreDocumentType.CancelledCheque => "Cancelled cheque or bank proof",
        StoreDocumentType.GstCertificate => "GST certificate",
        StoreDocumentType.LicenseCertificate => "FSSAI or shop licence",
        StoreDocumentType.StorePhoto => "Store photo",
        _ => type.ToString()
    };

    /// <summary>The always-needed documents, plus the GST certificate and licence when the matching number was entered.</summary>
    public static IReadOnlyList<StoreDocumentType> Required(StoreRegistration registration)
    {
        var required = new List<StoreDocumentType>(Always);
        if (!string.IsNullOrWhiteSpace(registration.GstNumber)) required.Add(StoreDocumentType.GstCertificate);
        if (!string.IsNullOrWhiteSpace(registration.LicenseNumber)) required.Add(StoreDocumentType.LicenseCertificate);
        return required;
    }

    public static IReadOnlyList<StoreDocumentType> Missing(StoreRegistration registration) =>
        Required(registration).Where(type => registration.Documents.All(document => document.Type != type)).ToList();

    /// <summary>Identifies PDF, JPEG or PNG from the first bytes. The client's content type and extension are ignored.</summary>
    public static string? DetectContentType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 5 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46 && bytes[4] == 0x2D) return "application/pdf";
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return "image/jpeg";
        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A) return "image/png";
        return null;
    }

    /// <summary>A display-only file name: no path, no control characters, at most 100 characters, with a safe fallback.</summary>
    public static string SafeFileName(string? fileName, string contentType)
    {
        var name = Path.GetFileName((fileName ?? "").Replace('\\', '/'));
        name = new string(name.Where(c => !char.IsControl(c) && c != '"' && c != '<' && c != '>' && c != ':' && c != '|' && c != '?' && c != '*').ToArray()).Trim();
        if (name.Length > 100) name = name[^100..];
        if (name.Length > 0) return name;
        return contentType switch { "application/pdf" => "document.pdf", "image/png" => "document.png", _ => "document.jpg" };
    }
}
