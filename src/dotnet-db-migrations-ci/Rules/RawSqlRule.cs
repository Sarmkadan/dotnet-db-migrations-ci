using System.Text.RegularExpressions;

namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Inspects raw SQL operations (EF Core <c>SqlOperation</c>). Statements that destroy data or change every row are
/// <see cref="MigrationRiskLevel.Dangerous"/>: <c>DROP TABLE</c>, <c>DROP COLUMN</c>, <c>TRUNCATE TABLE</c>, and
/// <c>DELETE FROM</c> or <c>UPDATE ... SET</c> without a <c>WHERE</c> clause in the same statement. Any other raw SQL cannot be
/// analysed structurally and is reported as <see cref="MigrationRiskLevel.Warning"/>. An operation with no SQL is
/// <see cref="MigrationRiskLevel.Safe"/>.
/// </summary>
public sealed class RawSqlRule : IMigrationSafetyRule
{
    private const string RuleId = "RawSql";
    private const string SqlKind = "Sql";
    private const int SnippetLength = 60;
    private const string Ellipsis = "...";

    private static readonly Regex Comments = new(@"/\*[\s\S]*?\*/|--[^\r\n]*", RegexOptions.CultureInvariant);
    private static readonly Regex Separators = new(@";|^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant);
    private static readonly Regex DestructiveKeyword = new(@"\b(?:DROP\s+TABLE|DROP\s+COLUMN|TRUNCATE\s+TABLE)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex DeleteFrom = new(@"\bDELETE\s+FROM\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex UpdateSet = new(@"\bUPDATE\b.*?\bSET\b", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex Where = new(@"\bWHERE\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public string Id => RuleId;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="migrationId"/> or <paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="migrationId"/> is empty or consists only of white-space characters.</exception>
    public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
    {
        RuleGuard.Validate(migrationId, operation);
        return EvaluateCore(migrationId, operation);
    }

    private IEnumerable<MigrationFinding> EvaluateCore(string migrationId, object operation)
    {
        MigrationOperationInfo info = MigrationOperationInfo.From(operation);
        if (info.Kind != SqlKind)
        {
            yield break;
        }

        string code = Comments.Replace(info.Sql ?? string.Empty, " ");
        if (string.IsNullOrWhiteSpace(code))
        {
            yield return new MigrationFinding(
                Id,
                MigrationRiskLevel.Safe,
                migrationId,
                SqlKind,
                "empty SQL operation: there is no statement to analyse.");
            yield break;
        }

        string operationDescription = Describe(code);
        foreach (string statement in Separators.Split(code))
        {
            string? keyword = FindDangerousKeyword(statement);
            if (keyword is null)
            {
                continue;
            }

            yield return new MigrationFinding(
                Id,
                MigrationRiskLevel.Dangerous,
                migrationId,
                operationDescription,
                $"Raw SQL contains '{keyword}' in a statement that can destroy data or change every row. "
                    + "Review the statement, add a WHERE clause where it applies, and keep it in a separate reviewed migration.");
            yield break;
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Warning,
            migrationId,
            operationDescription,
            "Raw SQL cannot be analysed structurally, so its effect on data and schema is unknown. "
                + "Keep raw SQL in a separate, reviewed migration.");
    }

    /// <summary>
    /// Returns the normalised keyword of the first dangerous construct in <paramref name="statement"/>, or <c>null</c> if there is none.
    /// </summary>
    private static string? FindDangerousKeyword(string statement)
    {
        Match destructive = DestructiveKeyword.Match(statement);
        if (destructive.Success)
        {
            return Whitespace.Replace(destructive.Value.ToUpperInvariant(), " ");
        }

        if (Where.IsMatch(statement))
        {
            return null;
        }

        if (DeleteFrom.IsMatch(statement))
        {
            return "DELETE FROM";
        }

        return UpdateSet.IsMatch(statement) ? "UPDATE ... SET" : null;
    }

    /// <summary>
    /// Builds the <see cref="MigrationFinding.Operation"/> text: the SQL on one line, cut to 60 characters with an ellipsis.
    /// </summary>
    private static string Describe(string code)
    {
        string singleLine = Whitespace.Replace(code, " ").Trim();
        string snippet = singleLine.Length <= SnippetLength
            ? singleLine
            : singleLine[..SnippetLength] + Ellipsis;

        return $"{SqlKind} {snippet}";
    }
}
