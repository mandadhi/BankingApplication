namespace Banking.Platform.Observability;

/// <summary>Masking helpers for values that may reach logs, traces or audit records.</summary>
public static class SensitiveDataMasker
{
    /// <summary>Shows only the last four characters: <c>123456789012</c> → <c>********9012</c>.</summary>
    public static string MaskTrailing(string? value, int visible = 4)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= visible ? new string('*', value.Length) : new string('*', value.Length - visible) + value[^visible..];
    }
}
