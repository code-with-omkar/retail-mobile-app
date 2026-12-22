using System.Text.RegularExpressions;
using FluentValidation;
using QuickCommerce.Application.DTOs;

namespace QuickCommerce.Application.Validators;

public static partial class StoreRegistrationRules
{
    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")] private static partial Regex PanPattern();
    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")] private static partial Regex GstPattern();
    [GeneratedRegex("^[A-Z]{4}0[A-Z0-9]{6}$")] private static partial Regex IfscPattern();
    [GeneratedRegex("^[0-9]{9,18}$")] private static partial Regex AccountPattern();

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    public static string? Upper(string? value) => Clean(value)?.Replace(" ", "").ToUpperInvariant();
    public static string? Digits(string? value) => Clean(value)?.Replace(" ", "").Replace("-", "");
    public static bool IsPan(string? value) => value is not null && PanPattern().IsMatch(value);
    public static bool IsGst(string? value) => value is not null && GstPattern().IsMatch(value);
    public static bool IsIfsc(string? value) => value is not null && IfscPattern().IsMatch(value);
    public static bool IsAccountNumber(string? value) => value is not null && AccountPattern().IsMatch(value);

    public static bool IsEmail(string? value) => value is not null && value.Length <= 254 && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(value);
}

/// <summary>Format rules that apply to a draft too: each field is checked only when the user has filled it in.</summary>
public class StoreRegistrationDraftValidator : AbstractValidator<StoreRegistrationRequest>
{
    public StoreRegistrationDraftValidator()
    {
        RuleFor(r => r.StoreName).MaximumLength(160).WithMessage("Store name can be at most 160 characters.");
        RuleFor(r => r.Address).MaximumLength(500).WithMessage("Address can be at most 500 characters.");
        RuleFor(r => r.OwnerName).MaximumLength(160).WithMessage("Owner name can be at most 160 characters.");
        RuleFor(r => r.Latitude).InclusiveBetween(-90, 90).When(r => r.Latitude.HasValue).WithMessage("Latitude must be between -90 and 90.");
        RuleFor(r => r.Longitude).InclusiveBetween(-180, 180).When(r => r.Longitude.HasValue).WithMessage("Longitude must be between -180 and 180.");
        RuleFor(r => r.ServiceRadiusKm).InclusiveBetween(0.5, 50).When(r => r.ServiceRadiusKm.HasValue).WithMessage("Delivery radius must be between 0.5 and 50 km.");
        RuleFor(r => r.StorePhone).Must(Phone).When(r => StoreRegistrationRules.Clean(r.StorePhone) is not null).WithMessage("Enter a store phone number with 10 to 15 digits.");
        RuleFor(r => r.OwnerPhone).Must(Phone).When(r => StoreRegistrationRules.Clean(r.OwnerPhone) is not null).WithMessage("Enter an owner phone number with 10 to 15 digits.");
        RuleFor(r => r.OwnerEmail).Must(email => StoreRegistrationRules.IsEmail(StoreRegistrationRules.Clean(email))).When(r => StoreRegistrationRules.Clean(r.OwnerEmail) is not null).WithMessage("Enter a valid email address.");
        RuleFor(r => r.Pan).Must(pan => StoreRegistrationRules.IsPan(StoreRegistrationRules.Upper(pan))).When(r => StoreRegistrationRules.Upper(r.Pan) is not null).WithMessage("PAN must look like ABCDE1234F.");
        RuleFor(r => r.GstNumber).Must(gst => StoreRegistrationRules.IsGst(StoreRegistrationRules.Upper(gst))).When(r => StoreRegistrationRules.Upper(r.GstNumber) is not null).WithMessage("GST number must be 15 characters, for example 27ABCDE1234F1Z5.");
        RuleFor(r => r.LicenseNumber).MaximumLength(50).WithMessage("Licence number can be at most 50 characters.");
        RuleFor(r => r.BankAccountHolder).MaximumLength(160).WithMessage("Account holder name can be at most 160 characters.");
        RuleFor(r => r.BankAccountNumber).Must(number => StoreRegistrationRules.IsAccountNumber(StoreRegistrationRules.Digits(number))).When(r => StoreRegistrationRules.Digits(r.BankAccountNumber) is not null).WithMessage("Account number must be 9 to 18 digits.");
        RuleFor(r => r.BankIfsc).Must(ifsc => StoreRegistrationRules.IsIfsc(StoreRegistrationRules.Upper(ifsc))).When(r => StoreRegistrationRules.Upper(r.BankIfsc) is not null).WithMessage("IFSC must look like HDFC0001234.");
    }

    private static bool Phone(string? phone) => AccountRules.IsValidPhone(AccountRules.NormalizePhone(phone));
}

/// <summary>Everything the draft rules check, plus the fields an application cannot be submitted without.</summary>
public sealed class StoreRegistrationSubmitValidator : StoreRegistrationDraftValidator
{
    public StoreRegistrationSubmitValidator()
    {
        RuleFor(r => r.StoreName).Must(Filled).WithMessage("Store name is required.");
        RuleFor(r => r.Address).Must(Filled).WithMessage("Store address is required.");
        RuleFor(r => r.Latitude).NotNull().WithMessage("Pick the store location on the map.");
        RuleFor(r => r.Longitude).NotNull().WithMessage("Pick the store location on the map.");
        RuleFor(r => r.ServiceRadiusKm).NotNull().WithMessage("Delivery radius is required.");
        RuleFor(r => r.OwnerName).Must(Filled).WithMessage("Owner name is required.");
        RuleFor(r => r.OwnerPhone).Must(Filled).WithMessage("Owner phone is required.");
        RuleFor(r => r.Pan).Must(Filled).WithMessage("PAN is required.");
        RuleFor(r => r.BankAccountHolder).Must(Filled).WithMessage("Account holder name is required.");
        RuleFor(r => r.BankAccountNumber).Must(Filled).WithMessage("Bank account number is required.");
        RuleFor(r => r.BankIfsc).Must(Filled).WithMessage("IFSC is required.");
    }

    private static bool Filled(string? value) => StoreRegistrationRules.Clean(value) is not null;
}
