using System.Text.Json;
using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

namespace DotnetDbMigrationsCi.Tests.Reporting;

public class JsonReportWriterTests
{
    private static MigrationDryRunResult MakeResult(bool blocked, string sql = "", params MigrationFinding[] findings)
    {
        return new MigrationDryRunResult(sql, findings, blocked);
    }

    private static MigrationFinding[] SampleFindings() =>
    [
        new MigrationFinding("DropColumn", MigrationRiskLevel.Dangerous, "20240101_Init", "DropColumn Orders.Legacy", "Dropping a column destroys data."),
        new MigrationFinding("DropIndex", MigrationRiskLevel.Warning, "20240101_Init", "DropIndex Orders.IX_Legacy", "Index removal may slow queries."),
        new MigrationFinding("AddColumn", MigrationRiskLevel.Safe, "20240102_Add", "AddColumn Orders.Note", "Safe operation."),
    ];

    private static async Task<JsonDocument> WriteToDocumentAsync(MigrationDryRunResult result, bool includeSql = true)
    {
        var writer = new JsonReportWriter(includeSql);
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        return JsonDocument.Parse(sw.ToString());
    }

    [Fact]
    public async Task WriteAsync_Blocked_SetsBlockedTrue()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: true, findings: SampleFindings()));

        Assert.True(doc.RootElement.GetProperty("blocked").GetBoolean());
    }

    [Fact]
    public async Task WriteAsync_NotBlocked_SetsBlockedFalse()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: false));

        Assert.False(doc.RootElement.GetProperty("blocked").GetBoolean());
    }

    [Fact]
    public async Task WriteAsync_Summary_CountsEachLevel()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: true, findings: SampleFindings()));

        var summary = doc.RootElement.GetProperty("summary");
        Assert.Equal(3, summary.GetProperty("total").GetInt32());
        Assert.Equal(1, summary.GetProperty("dangerous").GetInt32());
        Assert.Equal(1, summary.GetProperty("warning").GetInt32());
        Assert.Equal(1, summary.GetProperty("safe").GetInt32());
    }

    [Fact]
    public async Task WriteAsync_NoFindings_EmptySummaryAndArray()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: false));

        var root = doc.RootElement;
        Assert.Equal(0, root.GetProperty("summary").GetProperty("total").GetInt32());
        Assert.Equal(0, root.GetProperty("findings").GetArrayLength());
    }

    [Fact]
    public async Task WriteAsync_Finding_HasCamelCaseFields()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: true, findings: SampleFindings()));

        var finding = doc.RootElement.GetProperty("findings")[0];
        Assert.Equal("DropColumn", finding.GetProperty("ruleId").GetString());
        Assert.Equal("20240101_Init", finding.GetProperty("migration").GetString());
        Assert.Equal("DropColumn Orders.Legacy", finding.GetProperty("operation").GetString());
        Assert.Equal("Dropping a column destroys data.", finding.GetProperty("message").GetString());
    }

    [Fact]
    public async Task WriteAsync_Finding_LevelIsStringName()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: true, findings: SampleFindings()));

        var finding = doc.RootElement.GetProperty("findings")[0];
        Assert.Equal(JsonValueKind.String, finding.GetProperty("level").ValueKind);
        Assert.Equal("Dangerous", finding.GetProperty("level").GetString());
    }

    [Fact]
    public async Task WriteAsync_IncludeSqlTrue_WritesSql()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;"), includeSql: true);

        Assert.Equal("ALTER TABLE Foo ADD Bar INT;", doc.RootElement.GetProperty("sql").GetString());
    }

    [Fact]
    public async Task WriteAsync_IncludeSqlFalse_OmitsSqlProperty()
    {
        using var doc = await WriteToDocumentAsync(MakeResult(blocked: false, sql: "ALTER TABLE Foo ADD Bar INT;"), includeSql: false);

        Assert.False(doc.RootElement.TryGetProperty("sql", out _));
    }

    [Fact]
    public async Task WriteAsync_DefaultConstructor_IncludesSql()
    {
        var writer = new JsonReportWriter();
        var result = MakeResult(blocked: false, sql: "SELECT 1;");
        using var sw = new StringWriter();

        await writer.WriteAsync(result, sw);

        using var doc = JsonDocument.Parse(sw.ToString());
        Assert.Equal("SELECT 1;", doc.RootElement.GetProperty("sql").GetString());
    }

    [Fact]
    public async Task WriteAsync_CyrillicMigrationId_IsWrittenVerbatim()
    {
        var findings = new[]
        {
            new MigrationFinding("AddColumn", MigrationRiskLevel.Safe, "20260101_AddСтатус", "AddColumn Orders.Status", "Safe operation."),
        };
        var writer = new JsonReportWriter();
        using var sw = new StringWriter();

        await writer.WriteAsync(MakeResult(blocked: false, findings: findings), sw);

        string raw = sw.ToString();
        Assert.Contains("AddСтатус", raw);
        using var doc = JsonDocument.Parse(raw);
        Assert.Equal("20260101_AddСтатус", doc.RootElement.GetProperty("findings")[0].GetProperty("migration").GetString());
    }

    [Fact]
    public async Task WriteAsync_SqlWithAngleBracketsAndQuotes_IsReadable()
    {
        var writer = new JsonReportWriter();
        using var sw = new StringWriter();

        await writer.WriteAsync(MakeResult(blocked: false, sql: "SELECT 1 WHERE a <> 'x';"), sw);

        string raw = sw.ToString();
        Assert.Contains("a <> 'x'", raw);
        using var doc = JsonDocument.Parse(raw);
        Assert.Equal("SELECT 1 WHERE a <> 'x';", doc.RootElement.GetProperty("sql").GetString());
    }

    [Fact]
    public async Task WriteAsync_SqlWithQuoteAndControlChars_RoundTrips()
    {
        const string sql = "a\"b\u0001c\n";
        var writer = new JsonReportWriter();
        using var sw = new StringWriter();

        await writer.WriteAsync(MakeResult(blocked: false, sql: sql), sw);

        using var doc = JsonDocument.Parse(sw.ToString());
        Assert.Equal(sql, doc.RootElement.GetProperty("sql").GetString());
    }

    [Fact]
    public async Task WriteAsync_NullResult_Throws()
    {
        var writer = new JsonReportWriter();
        using var sw = new StringWriter();

        await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync(null!, sw));
    }
}
