using Crm.SharedKernel.Security;
using Microsoft.AspNetCore.DataProtection;

namespace Crm.Infrastructure.Common.Security;

/// <summary>Field encryption with the application's Data Protection keys.</summary>
internal sealed class DataProtectionFieldProtector(IDataProtectionProvider provider) : IFieldProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Crm.FieldEncryption.v1");

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}
