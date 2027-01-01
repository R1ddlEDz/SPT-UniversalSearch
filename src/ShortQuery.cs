namespace SPT.UniversalSearch;

internal static class ShortQuery
{
    // U+200B is zero-width but not whitespace under .NET Trim. It is internal
    // to the browse Filter argument; it must not participate in scoring.
    private const char Marker = '\u200B';

    public static bool IsTwoHan(string? value) =>
        value?.Length == 2 && IsHan(value[0]) && IsHan(value[1]);

    private static bool IsHan(char c) =>
        c is >= '\u3400' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF';

    public static string Forward(string value) => IsTwoHan(value) ? value + Marker : value;

    public static bool TryDecode(string? value, out string decoded)
    {
        decoded = "";
        if (value?.Length != 3 || value[2] != Marker || !IsHan(value[0]) || !IsHan(value[1]))
            return false;
        decoded = value[..2];
        return true;
    }
}
