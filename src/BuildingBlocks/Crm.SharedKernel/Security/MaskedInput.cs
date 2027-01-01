namespace Crm.SharedKernel.Security;

/// <summary>Keeps a stored value when a form sends its masked form back unchanged.</summary>
public static class MaskedInput
{
    /// <returns>The value to store, or null when a masked value was sent that is not the current one.</returns>
    public static string? Resolve(string? submitted, string? current, Func<string?, string> mask)
    {
        var value = submitted?.Trim() ?? string.Empty;
        if (!string.IsNullOrEmpty(current) && value == mask(current))
        {
            return current;
        }

        return value.Contains('X', StringComparison.Ordinal) && value.Contains("XX", StringComparison.Ordinal) ? null : value;
    }
}
