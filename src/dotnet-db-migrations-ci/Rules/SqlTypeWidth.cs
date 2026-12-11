using System.Globalization;
using System.Text.RegularExpressions;

namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Decides whether a change between two SQL Server store types narrows the type, so that existing values may no longer fit.
/// Only the type families listed below are judged. Any other pair, including types with unparseable arguments and
/// different families (for example <c>varchar</c> to <c>nvarchar</c>), is reported as not narrowing rather than guessed.
/// </summary>
internal static class SqlTypeWidth
{
    private const string MaxLength = "max";

    private static readonly Regex TypePattern = new(@"^(?<name>[a-z]+)\s*(?:\(\s*(?<args>[^()]*?)\s*\))?$", RegexOptions.CultureInvariant);
    private static readonly string[] LengthTypes = ["varchar", "nvarchar", "char", "nchar", "varbinary"];

    // Ordered from narrowest to widest.
    private static readonly string[] IntegerTypes = ["tinyint", "smallint", "int", "bigint"];
    private static readonly string[] DecimalTypes = ["decimal", "numeric"];

    /// <summary>
    /// Returns <c>true</c> when <paramref name="newType"/> can hold fewer values than <paramref name="oldType"/>.
    /// Type names are matched case-insensitively.
    /// </summary>
    /// <param name="oldType">Previous store type, e.g. <c>"nvarchar(100)"</c>.</param>
    /// <param name="newType">New store type, e.g. <c>"nvarchar(50)"</c>.</param>
    /// <returns><c>true</c> if the change narrows the type; <c>false</c> if it does not or if either type is not understood.</returns>
    public static bool IsNarrowing(string? oldType, string? newType)
    {
        ParsedType? before = Parse(oldType);
        ParsedType? after = Parse(newType);
        if (before is null || after is null)
        {
            return false;
        }

        if (LengthTypes.Contains(before.Name) && before.Name == after.Name)
        {
            int? oldLength = ParseLength(before);
            int? newLength = ParseLength(after);
            return oldLength is { } oldValue && newLength is { } newValue && newValue < oldValue;
        }

        if (IsPlainInteger(before) && IsPlainInteger(after))
        {
            return Array.IndexOf(IntegerTypes, after.Name) < Array.IndexOf(IntegerTypes, before.Name);
        }

        if (DecimalTypes.Contains(before.Name) && DecimalTypes.Contains(after.Name))
        {
            (int Precision, int Scale)? oldDecimal = ParseDecimal(before);
            (int Precision, int Scale)? newDecimal = ParseDecimal(after);
            return oldDecimal is { } oldValue && newDecimal is { } newValue
                && (newValue.Scale < oldValue.Scale
                    || newValue.Precision - newValue.Scale < oldValue.Precision - oldValue.Scale);
        }

        return false;
    }

    private static ParsedType? Parse(string? storeType)
    {
        if (string.IsNullOrWhiteSpace(storeType))
        {
            return null;
        }

        Match match = TypePattern.Match(storeType.Trim().ToLowerInvariant());
        if (!match.Success)
        {
            return null;
        }

        Group args = match.Groups["args"];
        string[] parts = args.Success ? args.Value.Split(',', StringSplitOptions.TrimEntries) : [];
        return new ParsedType(match.Groups["name"].Value, parts);
    }

    private static bool IsPlainInteger(ParsedType type)
    {
        return type.Args.Length == 0 && IntegerTypes.Contains(type.Name);
    }

    private static int? ParseLength(ParsedType type)
    {
        if (type.Args.Length != 1)
        {
            return null;
        }

        if (type.Args[0] == MaxLength)
        {
            return int.MaxValue;
        }

        return TryParseDigits(type.Args[0], out int length) && length > 0 ? length : null;
    }

    private static (int Precision, int Scale)? ParseDecimal(ParsedType type)
    {
        if (type.Args.Length > 2)
        {
            return null;
        }

        // SQL Server defaults: bare decimal is decimal(18,0), and decimal(p) is decimal(p,0).
        int precision = 18;
        int scale = 0;
        if (type.Args.Length >= 1 && !TryParseDigits(type.Args[0], out precision))
        {
            return null;
        }

        if (type.Args.Length == 2 && !TryParseDigits(type.Args[1], out scale))
        {
            return null;
        }

        if (precision <= 0 || scale < 0 || scale > precision)
        {
            return null;
        }

        return (precision, scale);
    }

    // Plain unsigned digits only: no sign, no exponent, no culture-specific separators.
    private static bool TryParseDigits(string text, out int value)
    {
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private sealed record ParsedType(string Name, string[] Args);
}
