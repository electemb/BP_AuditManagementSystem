namespace Crm.SharedKernel.Security;

/// <summary>Encrypts single values, such as a document number, before they are stored.</summary>
public interface IFieldProtector
{
    string Protect(string plainText);

    string Unprotect(string protectedText);
}
