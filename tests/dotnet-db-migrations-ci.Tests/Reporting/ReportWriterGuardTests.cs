using DotnetDbMigrationsCi;
using DotnetDbMigrationsCi.Reporting;

namespace DotnetDbMigrationsCi.Tests.Reporting;

/// <summary>
/// Argument and cancellation guards that every <see cref="IMigrationReportWriter"/> must apply before writing.
/// </summary>
public class ReportWriterGuardTests
{
    private static readonly MigrationFinding Finding = new(
        "DropColumn",
        MigrationRiskLevel.Dangerous,
        "20240301_RemoveLegacy",
        "DropColumn Orders.Legacy",
        "Dropping a column destroys data.");

    private static MigrationDryRunResult SampleResult() =>
        new("-- sql marker", new[] { Finding }, Blocked: true);

    public static IEnumerable<object[]> Writers()
    {
        yield return new object[] { new JsonReportWriter() };
        yield return new object[] { new ConsoleReportWriter() };
        yield return new object[] { new GitHubAnnotationsReportWriter() };
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_NullResult_ThrowsArgumentNullException(IMigrationReportWriter writer)
    {
        using var sw = new StringWriter();

        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync(null!, sw));

        Assert.Equal("result", ex.ParamName);
        Assert.Empty(sw.ToString());
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_NullOutput_ThrowsArgumentNullException(IMigrationReportWriter writer)
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() => writer.WriteAsync(SampleResult(), null!));

        Assert.Equal("output", ex.ParamName);
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public void WriteAsync_NullArgument_ThrowsBeforeReturningTask(IMigrationReportWriter writer)
    {
        // The public method validates eagerly rather than inside an async state machine.
        using var sw = new StringWriter();

        Assert.Throws<ArgumentNullException>(() => { _ = writer.WriteAsync(null!, sw); });
        Assert.Throws<ArgumentNullException>(() => { _ = writer.WriteAsync(SampleResult(), null!); });
    }

    [Theory]
    [MemberData(nameof(Writers))]
    public async Task WriteAsync_PreCancelledToken_ThrowsOperationCanceledAndWritesNothing(IMigrationReportWriter writer)
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        using var sw = new StringWriter();

        await Assert.ThrowsAsync<OperationCanceledException>(() => writer.WriteAsync(SampleResult(), sw, cts.Token));

        Assert.Empty(sw.ToString());
    }
}
