using System.Text.RegularExpressions;

namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Inspects raw SQL operations (EF Core <c>SqlOperation</c>). Statements that destroy data or change every row are
/// <see cref="MigrationRiskLevel.Dangerous"/>: <c>DROP TABLE</c>, <c>DROP COLUMN</c>, <c>TRUNCATE TABLE</c>, and
/// <c>DELETE FROM</c> or <c>UPDATE ... SET</c> without a <c>WHERE</c> clause at the top level of the same statement (a
/// <c>WHERE</c> inside a subquery does not count). Comments, string literals and quoted identifiers are ignored when
/// looking for keywords. Any other raw SQL cannot be analysed structurally and is reported as
/// <see cref="MigrationRiskLevel.Warning"/>. An operation with no SQL is <see cref="MigrationRiskLevel.Safe"/>.
/// </summary>
public sealed class RawSqlRule : IMigrationSafetyRule
{
    private const string RuleId = "RawSql";
    private const string SqlKind = "Sql";
    private const int SnippetLength = 60;
    private const string Ellipsis = "...";

    private static readonly Regex Separators = new(@";|^[^\S\n]*GO[^\S\n]*$", RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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

        (string code, string masked) = Lex(info.Sql ?? string.Empty);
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
        foreach (string statement in SplitStatements(masked))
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
    /// Single pass over raw SQL. The first string is the input with comments blanked; the second is that text with string
    /// literal and quoted identifier contents blanked too, so keyword searches never match inside them. Both keep the input
    /// length, so positions line up.
    /// </summary>
    private static (string Code, string Masked) Lex(string sql)
    {
        char[] code = sql.ToCharArray();
        char[] masked = sql.ToCharArray();
        int i = 0;
        while (i < sql.Length)
        {
            char c = sql[i];
            char next = i + 1 < sql.Length ? sql[i + 1] : '\0';
            if (c == '-' && next == '-')
            {
                int end = i + 2;
                while (end < sql.Length && sql[end] is not ('\r' or '\n'))
                {
                    end++;
                }

                Blank(code, i, end);
                Blank(masked, i, end);
                i = end;
            }
            else if (c == '/' && next == '*')
            {
                int close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                int end = close < 0 ? sql.Length : close + 2;
                Blank(code, i, end);
                Blank(masked, i, end);
                i = end;
            }
            else if (c is '\'' or '"' or '[')
            {
                i = SkipQuoted(sql, i, c == '[' ? ']' : c, masked);
            }
            else
            {
                i++;
            }
        }

        return (new string(code), new string(masked));
    }

    /// <summary>
    /// Skips the literal or identifier that opens at <paramref name="open"/>, blanking its contents in <paramref name="masked"/>.
    /// A doubled closing character is an escape. Returns the index just past the closing character, or the end of input if it is unterminated.
    /// </summary>
    private static int SkipQuoted(string sql, int open, char close, char[] masked)
    {
        int i = open + 1;
        while (i < sql.Length)
        {
            if (sql[i] == close)
            {
                if (i + 1 < sql.Length && sql[i + 1] == close)
                {
                    i += 2;
                    continue;
                }

                break;
            }

            i++;
        }

        Blank(masked, open + 1, i);
        return Math.Min(i + 1, sql.Length);
    }

    private static void Blank(char[] buffer, int start, int end)
    {
        Array.Fill(buffer, ' ', start, end - start);
    }

    /// <summary>
    /// Splits masked SQL on <c>;</c> and on <c>GO</c> lines. Separators inside literals, identifiers and comments are already blanked.
    /// </summary>
    private static IEnumerable<string> SplitStatements(string masked)
    {
        int start = 0;
        foreach (Match separator in Separators.Matches(masked))
        {
            yield return masked[start..separator.Index];
            start = separator.Index + separator.Length;
        }

        yield return masked[start..];
    }

    /// <summary>
    /// Returns the normalised keyword of the first dangerous construct in <paramref name="statement"/>, or <c>null</c> if there is none.
    /// <paramref name="statement"/> must be masked by <see cref="Lex"/>. <c>WHERE</c>, <c>DELETE FROM</c> and <c>UPDATE ... SET</c>
    /// are matched only outside parentheses.
    /// </summary>
    private static string? FindDangerousKeyword(string statement)
    {
        Match destructive = DestructiveKeyword.Match(statement);
        if (destructive.Success)
        {
            return Whitespace.Replace(destructive.Value.ToUpperInvariant(), " ");
        }

        string topLevel = BlankParenthesised(statement);
        if (Where.IsMatch(topLevel))
        {
            return null;
        }

        if (DeleteFrom.IsMatch(topLevel))
        {
            return "DELETE FROM";
        }

        return UpdateSet.IsMatch(topLevel) ? "UPDATE ... SET" : null;
    }

    /// <summary>
    /// Returns <paramref name="statement"/> with every character inside parentheses replaced by a space. The parentheses themselves are kept.
    /// Unbalanced closing parentheses are ignored.
    /// </summary>
    private static string BlankParenthesised(string statement)
    {
        char[] chars = statement.ToCharArray();
        int depth = 0;
        for (int i = 0; i < chars.Length; i++)
        {
            if (chars[i] == '(')
            {
                depth++;
            }
            else if (chars[i] == ')')
            {
                depth = Math.Max(0, depth - 1);
            }
            else if (depth > 0)
            {
                chars[i] = ' ';
            }
        }

        return new string(chars);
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
