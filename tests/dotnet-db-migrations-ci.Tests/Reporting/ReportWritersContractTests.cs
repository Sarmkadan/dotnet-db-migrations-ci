using System.Text.Json;
using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

namespace DotnetDbMigrationsCi.Tests.Reporting;

/// <summary>
/// Contract checks that every <see cref="IMigrationReportWriter"/> implementation must satisfy,
/// regardless of its output format.
/// </summary>
public class ReportWritersContractTests
{
    private const string SqlMarker = "-- sql marker";

    private static readonly MigrationFinding DangerousFinding = new(
        "DropColumn",
        MigrationRiskLevel.Dangerous,
        "20240301_RemoveLegacy",
        "DropColumn Orders.Legacy",
        "Dropping a column destroys data.");

    private static readonly MigrationFinding WarningFinding = new(
        "DropIndex",
        MigrationRiskLevel.Warning,
        "20240302_DropIndex",
        "DropIndex Orders.IX_Legacy",
        "Index removal may slow queries.");

    private static readonly MigrationFinding SafeFinding = new(
        "Rename",
        MigrationRiskLevel.Safe,
        "20240303_RenameTable",
        "Rename Orders.Note",
        "Rename is metadata-only on this provider.");

    /// <summary>Fixture 1: three findings, blocked.</summary>
    private static MigrationDryRunResult BlockedFixture() =>
        new(SqlMarker, new[] { DangerousFinding, WarningFinding, SafeFinding }, Blocked: true);

    /// <summary>Fixture 2: no findings, not blocked.</summary>
    private static MigrationDryRunResult EmptyFixture() =>
        new(SqlMarker, Array.Empty<MigrationFinding>(), Blocked: false);

    /// <summary>Fixture 3: a single finding whose message spans two lines.</summary>
    private static MigrationDryRunResult MultilineFixture() =>
        new(
            SqlMarker,
            new[]
            {
                DangerousFinding with { Message = "line1\nline2" },
                WarningFinding,
                SafeFinding,
            },
            Blocked: true);

    public static IEnumerable<object[]> Writers()
    {
        yield return new object[] { new JsonReportWriter() };
        yield return new object[] { new ConsoleReportWriter() };
        yield return new object[] { new GitHubAnnotationsReportWriter() };
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_ContainsEveryRuleIdAndMigrationId(IMigrationReportWriter writer)
    {
        using var sw = new StringWriter();

        await writer.WriteAsync(BlockedFixture(), sw);

        string text = sw.ToString();
        Assert.False(string.IsNullOrWhiteSpace(text));

        foreach (var finding in BlockedFixture().Findings)
        {
            Assert.Contains(finding.RuleId, text, StringComparison.Ordinal);
            Assert.Contains(finding.Migration, text, StringComparison.Ordinal);
        }
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_EmptyFixture_DoesNotThrowAndOmitsFindings(IMigrationReportWriter writer)
    {
        using var sw = new StringWriter();

        var ex = await Record.ExceptionAsync(() => writer.WriteAsync(EmptyFixture(), sw));

        Assert.Null(ex);
        Assert.DoesNotContain("DropColumn", sw.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_MessageWithNewline_DoesNotBreakFormat(IMigrationReportWriter writer)
    {
        using var sw = new StringWriter();

        await writer.WriteAsync(MultilineFixture(), sw);

        string text = sw.ToString();

        switch (writer)
        {
            case JsonReportWriter:
                using (var doc = JsonDocument.Parse(text))
                {
                    var message = doc.RootElement
                        .GetProperty("findings")[0]
                        .GetProperty("message")
                        .GetString();

                    Assert.Equal("line1\nline2", message);
                }

                break;

            case GitHubAnnotationsReportWriter:
                var errorLines = text
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Where(line => line.StartsWith("::error title=DropColumn", StringComparison.Ordinal))
                    .ToList();

                Assert.Single(errorLines);
                Assert.Contains("line1", errorLines[0], StringComparison.Ordinal);
                Assert.Contains("line2", errorLines[0], StringComparison.Ordinal);
                break;

            case ConsoleReportWriter:
                Assert.Contains("line1", text, StringComparison.Ordinal);
                break;

            default:
                Assert.Fail($"No newline contract defined for {writer.GetType().Name}.");
                break;
        }
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_IsReusable_SameOutputForRepeatedWrites(IMigrationReportWriter writer)
    {
        using var first = new StringWriter();
        using var second = new StringWriter();

        await writer.WriteAsync(BlockedFixture(), first);
        await writer.WriteAsync(BlockedFixture(), second);

        Assert.False(string.IsNullOrEmpty(first.ToString()));
        Assert.Equal(first.ToString(), second.ToString());
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_CancelledToken_CompletesOrThrowsWithoutPartialOutput(IMigrationReportWriter writer)
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var sw = new StringWriter();

        try
        {
            await writer.WriteAsync(BlockedFixture(), sw, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Cancellation is an accepted outcome; the output check below still applies.
        }

        string text = sw.ToString();
        if (text.Length == 0)
        {
            return;
        }

        switch (writer)
        {
            case JsonReportWriter:
                using (var doc = JsonDocument.Parse(text))
                {
                    Assert.Equal(JsonValueKind.Object, doc.RootElement.ValueKind);
                }

                break;

            case GitHubAnnotationsReportWriter:
                foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    Assert.StartsWith("::", line, StringComparison.Ordinal);
                }

                break;

            case ConsoleReportWriter:
                // A complete console report always ends with its result line.
                Assert.Matches(@"Result: (BLOCKED|OK)\r?\n?$", text);
                break;

            default:
                Assert.Fail($"No cancellation contract defined for {writer.GetType().Name}.");
                break;
        }
    }

    [Fact]
    public async Task JsonReportWriter_Summary_CountsDangerousAndTotal()
    {
        var writer = new JsonReportWriter();
        using var sw = new StringWriter();

        await writer.WriteAsync(BlockedFixture(), sw);

        using var doc = JsonDocument.Parse(sw.ToString());
        var summary = doc.RootElement.GetProperty("summary");

        Assert.Equal(1, summary.GetProperty("dangerous").GetInt32());
        Assert.Equal(3, summary.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task ConsoleReportWriter_ReportsBlockedOrOk()
    {
        var writer = new ConsoleReportWriter();

        using var blocked = new StringWriter();
        await writer.WriteAsync(BlockedFixture(), blocked);
        Assert.Contains("Result: BLOCKED", blocked.ToString(), StringComparison.Ordinal);

        using var ok = new StringWriter();
        await writer.WriteAsync(EmptyFixture(), ok);
        Assert.Contains("Result: OK", ok.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task GitHubAnnotationsReportWriter_EmitsOneLinePerSeverity()
    {
        var writer = new GitHubAnnotationsReportWriter();
        using var sw = new StringWriter();

        await writer.WriteAsync(BlockedFixture(), sw);

        var lines = sw.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);

        Assert.Single(lines.Where(l => l.StartsWith("::error title=DropColumn", StringComparison.Ordinal)));
        Assert.Single(lines.Where(l => l.StartsWith("::warning title=DropIndex", StringComparison.Ordinal)));
        Assert.Single(lines.Where(l => l.StartsWith("::notice title=Rename", StringComparison.Ordinal)));
    }
}
