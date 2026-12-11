using System.Text;
using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Rules;

namespace DotnetDbMigrationsCi.Tests.Rules;

/// <summary>
/// Seeded random inputs for <see cref="RawSqlRule"/>. Each seed is fixed, so a failure reproduces by running the same test again;
/// the assertion message names the seed and the input.
/// </summary>
public class RawSqlRulePropertyTests
{
    private const int SeedCount = 500;
    private const string MigrationId = "20261024_Property";
    private const string DangerousSuffix = "; DROP TABLE x";

    private static readonly string[] Fragments =
    {
        "DROP TABLE x", "delete from t", "WHERE", ";", "\nGO\n", "--", "/*", "*/", "'", "\r\n", "Größe", "\u0000",
    };

    private static readonly char[] NoiseChars = "abcXYZ 0123()[]\"'-*/;\t\r\nGO".ToCharArray();

    private sealed class SqlOperation
    {
        public string? Sql { get; set; }
    }

    [Fact]
    public void Evaluate_RandomSql_NeverThrowsAndReturnsExactlyOneFinding()
    {
        var rule = new RawSqlRule();

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed));

            List<MigrationFinding> findings = rule.Evaluate(MigrationId, new SqlOperation { Sql = input }).ToList();

            Assert.True(findings.Count == 1, $"seed={seed}, input={Show(input)}: expected one finding, got {findings.Count}.");
        }
    }

    [Fact]
    public void Evaluate_RandomSql_OperationIsBoundedSqlPrefix()
    {
        var rule = new RawSqlRule();

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed));

            MigrationFinding finding = Single(rule, input);

            Assert.True(finding.Operation.StartsWith("Sql", StringComparison.Ordinal),
                $"seed={seed}, input={Show(input)}: Operation '{Show(finding.Operation)}' does not start with 'Sql'.");
            Assert.True(finding.Operation.Length <= 3 + 1 + 60 + 3,
                $"seed={seed}, input={Show(input)}: Operation is {finding.Operation.Length} chars.");
        }
    }

    [Fact]
    public void Evaluate_RandomSql_OperationHasNoLineBreaks()
    {
        var rule = new RawSqlRule();

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed));

            MigrationFinding finding = Single(rule, input);

            Assert.True(finding.Operation.IndexOfAny(['\n', '\r']) < 0,
                $"seed={seed}, input={Show(input)}: Operation '{Show(finding.Operation)}' contains a line break.");
        }
    }

    [Fact]
    public void Evaluate_RandomSqlWithDangerousSuffix_ReturnsDangerous()
    {
        var rule = new RawSqlRule();
        int checkedCount = 0;

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed));
            if (EndsInsideCommentOrQuote(input))
            {
                continue;
            }

            string extended = input + DangerousSuffix;
            MigrationFinding finding = Single(rule, extended);
            checkedCount++;

            Assert.True(finding.Level == MigrationRiskLevel.Dangerous,
                $"seed={seed}, input={Show(extended)}: expected Dangerous, got {finding.Level}.");
        }

        Assert.True(checkedCount >= SeedCount / 10, $"Only {checkedCount} of {SeedCount} seeds were checked; the generator is too often unterminated.");
    }

    [Fact]
    public void Evaluate_RandomSingleLineSqlPrefixedWithLineComment_ReturnsSafe()
    {
        var rule = new RawSqlRule();

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed)).Replace("\r", string.Empty).Replace("\n", string.Empty);
            string commented = "-- " + input;

            MigrationFinding finding = Single(rule, commented);

            Assert.True(finding.Level == MigrationRiskLevel.Safe,
                $"seed={seed}, input={Show(commented)}: expected Safe, got {finding.Level}.");
        }
    }

    [Fact]
    public void Evaluate_RandomSql_UpperAndLowerCaseInputGiveSameResult()
    {
        var rule = new RawSqlRule();

        for (int seed = 0; seed < SeedCount; seed++)
        {
            string input = Generate(new Random(seed));

            MigrationFinding upper = Single(rule, input.ToUpperInvariant());
            MigrationFinding lower = Single(rule, input.ToLowerInvariant());

            Assert.True(upper.Level == lower.Level && upper.Message == lower.Message,
                $"seed={seed}, input={Show(input)}: upper gave {upper.Level} '{Show(upper.Message)}', lower gave {lower.Level} '{Show(lower.Message)}'.");
        }
    }

    private static MigrationFinding Single(RawSqlRule rule, string sql)
    {
        return Assert.Single(rule.Evaluate(MigrationId, new SqlOperation { Sql = sql }));
    }

    /// <summary>
    /// Concatenates random fragments from <see cref="Fragments"/> with up to 200 random characters, in random order.
    /// </summary>
    private static string Generate(Random random)
    {
        var sb = new StringBuilder();
        int fragments = random.Next(0, 13);
        int noise = random.Next(0, 201);
        while (fragments > 0 || noise > 0)
        {
            bool pickFragment = noise == 0 || (fragments > 0 && random.Next(2) == 0);
            if (pickFragment)
            {
                sb.Append(Fragments[random.Next(Fragments.Length)]);
                fragments--;
            }
            else
            {
                sb.Append(NoiseChars[random.Next(NoiseChars.Length)]);
                noise--;
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// True if the input ends inside a <c>--</c> comment without a line break or inside an unterminated <c>/*</c> comment.
    /// Appending text to such an input cannot produce code.
    /// </summary>
    private static bool EndsInsideCommentOrQuote(string sql)
    {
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

                if (end == sql.Length)
                {
                    return true;
                }

                i = end;
            }
            else if (c == '/' && next == '*')
            {
                int close = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0)
                {
                    return true;
                }

                i = close + 2;
            }
            else if (c is '\'' or '"' or '[')
            {
                char closeQuote = c == '[' ? ']' : c;
                int end = i + 1;
                while (end < sql.Length && !(sql[end] == closeQuote && !(end + 1 < sql.Length && sql[end + 1] == closeQuote)))
                {
                    end += sql[end] == closeQuote ? 2 : 1;
                }

                if (end == sql.Length)
                {
                    return true;
                }

                i = end + 1;
            }
            else
            {
                i++;
            }
        }

        return false;
    }

    private static string Show(string text)
    {
        return text.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\0", "\\0");
    }
}
