using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

namespace DotnetDbMigrationsCi.Tests.Reporting;

public class GitHubAnnotationsReportWriterTests
{
    private static MigrationDryRunResult MakeResult(bool blocked, string sql = "", params MigrationFinding[] findings)
    {
        return new MigrationDryRunResult(sql, findings, blocked);
    }

    private static MigrationFinding MakeFinding(MigrationRiskLevel level, string message = "Msg") =>
        new("DropColumn", level, "20240301_RemoveLegacy", "DropColumn Orders.LegacyStatus", message);

    [Fact]
    public async Task WriteAsync_Dangerous_WritesErrorAnnotation()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: true, findings: MakeFinding(MigrationRiskLevel.Dangerous, "Dropping a column destroys data."));
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains(
            "::error title=DropColumn::20240301_RemoveLegacy: DropColumn Orders.LegacyStatus - Dropping a column destroys data.",
            sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_Warning_WritesWarningAnnotation()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: false, findings: MakeFinding(MigrationRiskLevel.Warning, "Index removal may slow queries."));
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains(
            "::warning title=DropColumn::20240301_RemoveLegacy: DropColumn Orders.LegacyStatus - Index removal may slow queries.",
            sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_Safe_WritesNoticeAnnotation()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: false, findings: MakeFinding(MigrationRiskLevel.Safe, "Safe operation."));
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains(
            "::notice title=DropColumn::20240301_RemoveLegacy: DropColumn Orders.LegacyStatus - Safe operation.",
            sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_MessageWithNewlineAndPercent_IsEscapedOnSingleLine()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: false, findings: MakeFinding(MigrationRiskLevel.Warning, "first line\nsecond 100% line"));
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var lines = sw.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToArray();
        Assert.Single(lines);
        Assert.Equal(
            "::warning title=DropColumn::20240301_RemoveLegacy: DropColumn Orders.LegacyStatus - first line%0Asecond 100%25 line",
            lines[0]);
    }

    [Fact]
    public async Task WriteAsync_RuleIdWithDelimiters_IsEscapedInTitle()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var finding = new MigrationFinding("Rule:A,B", MigrationRiskLevel.Safe, "M1", "Op1", "Msg1");
        var result = MakeResult(blocked: false, findings: finding);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains("::notice title=Rule%3AA%2CB::M1: Op1 - Msg1", sw.ToString());
    }

    [Fact]
    public void EscapeData_EscapesPercentCrAndLf()
    {
        Assert.Equal("a%25b%0Dc%0Ad", GitHubAnnotationsReportWriter.EscapeData("a%b\rc\nd"));
    }

    [Fact]
    public void EscapeData_DoesNotEscapeColonOrComma()
    {
        Assert.Equal("a:b,c", GitHubAnnotationsReportWriter.EscapeData("a:b,c"));
    }

    [Fact]
    public void EscapeProperty_EscapesColonAndCommaAsWell()
    {
        Assert.Equal("a%3Ab%2Cc%25d%0Ae", GitHubAnnotationsReportWriter.EscapeProperty("a:b,c%d\ne"));
    }

    [Fact]
    public void EscapeData_PercentIsEscapedFirst()
    {
        // "\n" becomes "%0A"; the "%" of the replacement must not be escaped again.
        Assert.Equal("%0A", GitHubAnnotationsReportWriter.EscapeData("\n"));
    }

    [Fact]
    public async Task WriteAsync_Blocked_WritesBlockedSummary()
    {
        var findings = new[]
        {
            MakeFinding(MigrationRiskLevel.Dangerous),
            MakeFinding(MigrationRiskLevel.Dangerous),
            MakeFinding(MigrationRiskLevel.Warning),
        };
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: true, findings: findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains("::error::Migration dry-run blocked: 2 finding(s) at or above the configured threshold", sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_NotBlocked_NoBlockedSummary()
    {
        var writer = new GitHubAnnotationsReportWriter();
        var result = MakeResult(blocked: false, findings: MakeFinding(MigrationRiskLevel.Warning));
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.DoesNotContain("Migration dry-run blocked", sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_BlockedSummary_CountsOnlyFindingsAtOrAboveFailOn()
    {
        var findings = new[]
        {
            MakeFinding(MigrationRiskLevel.Dangerous),
            MakeFinding(MigrationRiskLevel.Warning),
            MakeFinding(MigrationRiskLevel.Warning),
            MakeFinding(MigrationRiskLevel.Safe),
        };
        var writer = new GitHubAnnotationsReportWriter(failOn: MigrationRiskLevel.Warning);
        var result = MakeResult(blocked: true, findings: findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        Assert.Contains("::error::Migration dry-run blocked: 3 finding(s) at or above the configured threshold", sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_True_WritesSqlGroup()
    {
        var writer = new GitHubAnnotationsReportWriter(includeSql: true);
        var result = MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("::group::Generated SQL", output);
        Assert.Contains("ALTER TABLE Foo ADD Bar INT;", output);
        Assert.Contains("::endgroup::", output);
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_WrapsSqlInStopCommands()
    {
        var writer = new GitHubAnnotationsReportWriter(includeSql: true, MigrationRiskLevel.Dangerous, () => "tok");
        var result = MakeResult(blocked: false, sql: "SELECT 1;\n::error::forged");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var lines = sw.ToString().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
        Assert.Equal(
            new[]
            {
                "::group::Generated SQL",
                "::stop-commands::tok",
                "SELECT 1;",
                "::error::forged",
                "::tok::",
                "::endgroup::",
            },
            lines);
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_DefaultToken_IsRandomPerCall()
    {
        var writer = new GitHubAnnotationsReportWriter(includeSql: true);
        const string sql = "SELECT 1;";
        var result = MakeResult(blocked: false, sql: sql);

        using var first = new StringWriter();
        using var second = new StringWriter();
        await writer.WriteAsync(result, first);
        await writer.WriteAsync(result, second);

        string firstToken = ExtractStopCommandsToken(first.ToString());
        string secondToken = ExtractStopCommandsToken(second.ToString());
        Assert.NotEqual(firstToken, secondToken);
        Assert.DoesNotContain(firstToken, sql);
        Assert.DoesNotContain(secondToken, sql);
        Assert.Contains($"::{firstToken}::", first.ToString());
    }

    private static string ExtractStopCommandsToken(string output)
    {
        const string prefix = "::stop-commands::";
        var line = output.Split('\n').Select(l => l.TrimEnd('\r')).Single(l => l.StartsWith(prefix, StringComparison.Ordinal));
        return line[prefix.Length..];
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_False_NoSqlGroup()
    {
        var writer = new GitHubAnnotationsReportWriter(includeSql: false);
        var result = MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.DoesNotContain("::group::", output);
        Assert.DoesNotContain("::endgroup::", output);
        Assert.DoesNotContain("::stop-commands::", output);
        Assert.DoesNotContain("ALTER TABLE Foo ADD Bar INT;", output);
    }

    [Fact]
    public async Task WriteAsync_NullResult_Throws()
    {
        var writer = new GitHubAnnotationsReportWriter();
        using var sw = new StringWriter();

        await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync(null!, sw));
    }
}
