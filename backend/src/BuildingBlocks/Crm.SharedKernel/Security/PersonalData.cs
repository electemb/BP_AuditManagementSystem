namespace Crm.SharedKernel.Security;

/// <summary>
/// How personal data looks until someone with the right gives a reason to see it in full.
/// </summary>
public static class PersonalData
{
    /// <summary>+91 98XXXXXX10: country code, first two and last two digits.</summary>
    public static string MaskPhone(string? phone)
    {
        var digits = new string([.. (phone ?? string.Empty).Where(char.IsAsciiDigit)]);
        if (digits.Length < 4)
        {
            return digits.Length == 0 ? string.Empty : "XXXX";
        }

        var national = digits.Length > 10 ? digits[^10..] : digits;
        var country = digits.Length > 10 ? digits[..^10] : "91";
        return $"+{country} {national[..2]}{new string('X', national.Length - 4)}{national[^2..]}";
    }

    /// <summary>seXXXX@company.com: the first two characters and the domain.</summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return string.Empty;
        }

        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at < 0 ? "XXXX" : $"{email[..Math.Min(2, at)]}XXXX{email[at..]}";
    }

    /// <summary>Everything but the last four characters replaced by X.</summary>
    public static string MaskTail(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= 4 ? new string('X', value.Length) : new string('X', value.Length - 4) + value[^4..];
    }
}
