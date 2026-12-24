using QuickCommerce.Domain;

namespace QuickCommerce.Application.DTOs;

/// <summary>The application form. Every field is optional on a draft; submitting requires the mandatory ones.</summary>
public sealed record StoreRegistrationRequest(
    string? StoreName, string? Address, double? Latitude, double? Longitude, double? ServiceRadiusKm, string? StorePhone,
    string? OwnerName, string? OwnerPhone, string? OwnerEmail,
    string? Pan, string? GstNumber, string? LicenseNumber,
    string? BankAccountHolder, string? BankAccountNumber, string? BankIfsc);

public sealed record ReviewNoteRequest(string Note);

/// <summary>What an admin or reviewer sees. The bank account number is never returned, only its last four digits.</summary>
public sealed record StoreRegistrationResponse(
    Guid Id, string ReferenceCode, StoreRegistrationSource Source, StoreRegistrationStatus Status,
    string? StoreName, string? Address, double? Latitude, double? Longitude, double? ServiceRadiusKm, string? StorePhone,
    string? OwnerName, string? OwnerPhone, string? OwnerEmail,
    string? Pan, string? GstNumber, string? LicenseNumber,
    string? BankAccountHolder, string? BankAccountLast4, string? BankIfsc,
    Guid? RegisteredByUserId, DateTime? SubmittedAt, DateTime? ReviewedAt, string? ReviewNote, Guid? StoreId, DateTime CreatedAt,
    bool PhoneVerified, IReadOnlyList<StoreDocumentResponse> Documents, IReadOnlyList<StoreDocumentType> MissingDocuments);

public sealed record StoreDocumentResponse(Guid Id, StoreDocumentType Type, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt);

public sealed record SendCodeRequest(string Phone);
public sealed record VerifyCodeRequest(string Phone, string Code);

/// <summary>Returned after a correct code. The token goes in the X-Applicant-Token header on later calls.</summary>
public sealed record ApplicantSessionResponse(string Token, DateTime ExpiresAt, string Phone);

/// <summary>What an anonymous applicant can look up with their reference and owner phone.</summary>
public sealed record StoreRegistrationStatusResponse(string ReferenceCode, StoreRegistrationStatus Status, DateTime? SubmittedAt, string? ReviewNote);

public sealed record StoreRegistrationStatusQuery(string Reference, string Phone);
