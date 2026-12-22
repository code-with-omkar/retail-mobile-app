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
    Guid? RegisteredByUserId, DateTime? SubmittedAt, DateTime? ReviewedAt, string? ReviewNote, Guid? StoreId, DateTime CreatedAt);

/// <summary>What an anonymous applicant gets back after submitting.</summary>
public sealed record StoreRegistrationReceipt(string ReferenceCode, StoreRegistrationStatus Status);

/// <summary>What an anonymous applicant can look up with their reference and owner phone.</summary>
public sealed record StoreRegistrationStatusResponse(string ReferenceCode, StoreRegistrationStatus Status, DateTime? SubmittedAt, string? ReviewNote);

public sealed record StoreRegistrationStatusQuery(string Reference, string Phone);
