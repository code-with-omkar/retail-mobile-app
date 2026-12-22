using Microsoft.AspNetCore.DataProtection;
using QuickCommerce.Application.Interfaces;

namespace QuickCommerce.Infrastructure.Security;

/// <summary>Encrypts bank account numbers with ASP.NET Core Data Protection. Keys must be persisted and shared across instances in production.</summary>
public sealed class DataProtectionSensitiveDataProtector(IDataProtectionProvider provider) : ISensitiveDataProtector
{
    private readonly IDataProtector protector = provider.CreateProtector("QuickCommerce.StoreRegistration.BankAccount.v1");

    public string Protect(string value) => protector.Protect(value);
    public string Unprotect(string protectedValue) => protector.Unprotect(protectedValue);
    public byte[] ProtectBytes(byte[] value) => protector.Protect(value);
    public byte[] UnprotectBytes(byte[] protectedValue) => protector.Unprotect(protectedValue);
}
