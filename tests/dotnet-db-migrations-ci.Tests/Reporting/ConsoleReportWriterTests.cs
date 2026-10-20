using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

namespace DotnetDbMigrationsCi.Tests.Reporting;

public class ConsoleReportWriterTests
{
    private static MigrationDryRunResult MakeResult(bool blocked, string sql = "", params MigrationFinding[] findings)
    {
        return new MigrationDryRunResult(sql, findings, blocked);
    }

    [Fact]
    public async Task WriteAsync_HeaderPresent()
    {
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: false);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("Migration safety report", output);
        Assert.Contains("=======================", output);
    }

    [Fact]
    public async Task WriteAsync_NoFindings_PrintsNoFindings()
    {
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: false);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("No findings.", output);
    }

    [Fact]
    public async Task WriteAsync_NoFindings_ResultOk()
    {
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: false);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("Result: OK", output);
    }

    [Fact]
    public async Task WriteAsync_Blocked_ResultBlocked()
    {
        var findings = new[]
        {
            new MigrationFinding("DropColumn", MigrationRiskLevel.Dangerous, "20240301_RemoveLegacy", "DropColumn Orders.LegacyStatus", "Dropping a column destroys data."),
        };
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: true, sql: "", findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("Result: BLOCKED", output);
        Assert.DoesNotContain("Result: OK", output);
    }

    [Fact]
    public async Task WriteAsync_FindingsContainRuleIds()
    {
        var findings = new[]
        {
            new MigrationFinding("DropColumn", MigrationRiskLevel.Dangerous, "20240301_RemoveLegacy", "DropColumn Orders.LegacyStatus", "Dropping a column destroys data."),
            new MigrationFinding("DropIndex", MigrationRiskLevel.Warning, "20240301_RemoveLegacy", "DropIndex Orders.IX_Legacy", "Index removal may slow queries."),
        };
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: true, sql: "", findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("DropColumn", output);
        Assert.Contains("DropIndex", output);
    }

    [Fact]
    public async Task WriteAsync_FindingsSummaryLine()
    {
        var findings = new[]
        {
            new MigrationFinding("DropColumn", MigrationRiskLevel.Dangerous, "M1", "Op1", "Msg1"),
            new MigrationFinding("DropIndex", MigrationRiskLevel.Warning, "M1", "Op2", "Msg2"),
            new MigrationFinding("AddColumn", MigrationRiskLevel.Safe, "M2", "Op3", "Msg3"),
        };
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: true, sql: "", findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("Findings: 3 (dangerous 1, warning 1, safe 1)", output);
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_True_ShowsSqlSection()
    {
        var writer = new ConsoleReportWriter(includeSql: true);
        var result = MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("--- SQL ---", output);
        Assert.Contains("ALTER TABLE Foo ADD Bar INT;", output);
    }

    [Fact]
    public async Task WriteAsync_IncludeSql_False_NoSqlSection()
    {
        var writer = new ConsoleReportWriter(includeSql: false);
        var result = MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.DoesNotContain("--- SQL ---", output);
        Assert.DoesNotContain("ALTER TABLE Foo ADD Bar INT;", output);
    }

    [Fact]
    public async Task WriteAsync_NotBlocked_ResultOk()
    {
        var findings = new[]
        {
            new MigrationFinding("AddColumn", MigrationRiskLevel.Safe, "M1", "Op1", "Safe operation."),
        };
        var writer = new ConsoleReportWriter();
        var result = MakeResult(blocked: false, sql: "", findings);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        var output = sw.ToString();
        Assert.Contains("Result: OK", output);
        Assert.DoesNotContain("Result: BLOCKED", output);
    }
}
