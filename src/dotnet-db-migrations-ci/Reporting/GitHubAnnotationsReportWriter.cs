namespace DotnetDbMigrationsCi.Reporting;

/// <summary>
/// Writes GitHub Actions workflow commands so that each finding appears as an annotation on the pull request.
/// </summary>
/// <remarks>
/// Output goes only to the supplied <see cref="TextWriter"/>; no files are written. Annotations are emitted in the
/// order of <see cref="MigrationDryRunResult.Findings"/>.
/// </remarks>
public sealed class GitHubAnnotationsReportWriter : IMigrationReportWriter
{
    private readonly bool _includeSql;
    private readonly MigrationRiskLevel _failOn;
    private readonly Func<string> _tokenFactory;

    /// <summary>
    /// Creates a new <see cref="GitHubAnnotationsReportWriter"/>.
    /// </summary>
    /// <param name="includeSql">When <c>true</c>, the generated SQL is written inside a <c>Generated SQL</c> log group.</param>
    /// <param name="failOn">Threshold used to count findings in the blocked summary; should match <see cref="MigrationSafetyOptions.FailOn"/>.</param>
    public GitHubAnnotationsReportWriter(bool includeSql = false, MigrationRiskLevel failOn = MigrationRiskLevel.Dangerous)
        : this(includeSql, failOn, NewStopCommandsToken)
    {
    }

    /// <summary>
    /// Creates a writer that takes the <c>stop-commands</c> token from <paramref name="tokenFactory"/> instead of a random value.
    /// </summary>
    /// <param name="includeSql">See the public constructor.</param>
    /// <param name="failOn">See the public constructor.</param>
    /// <param name="tokenFactory">Called once per <see cref="WriteAsync"/> call that writes SQL. The returned token must not occur in the SQL.</param>
    internal GitHubAnnotationsReportWriter(bool includeSql, MigrationRiskLevel failOn, Func<string> tokenFactory)
    {
        _includeSql = includeSql;
        _failOn = failOn;
        _tokenFactory = tokenFactory;
    }

    /// <inheritdoc />
    public Task WriteAsync(MigrationDryRunResult result, TextWriter output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        return WriteCoreAsync(result, output, cancellationToken);
    }

    private async Task WriteCoreAsync(MigrationDryRunResult result, TextWriter output, CancellationToken cancellationToken)
    {
        int atOrAboveThreshold = 0;

        foreach (var finding in result.Findings)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string command = GetCommand(finding.Level);
            string title = EscapeProperty(finding.RuleId);
            string message = EscapeData($"{finding.Migration}: {finding.Operation} - {finding.Message}");
            string line = $"::{command} title={title}::{message}";
            await output.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);

            if (finding.Level >= _failOn)
            {
                atOrAboveThreshold++;
            }
        }

        if (result.Blocked)
        {
            string summary = $"::error::Migration dry-run blocked: {atOrAboveThreshold} finding(s) at or above the configured threshold";
            await output.WriteLineAsync(summary.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        if (_includeSql)
        {
            // SQL can contain text from PR-authored migrations (for example "::error::" in a comment).
            // stop-commands keeps the runner from interpreting it until the matching token line resumes them.
            string token = _tokenFactory();
            await output.WriteLineAsync("::group::Generated SQL".AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync($"::stop-commands::{token}".AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync(result.Sql.AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync($"::{token}::".AsMemory(), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync("::endgroup::".AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string GetCommand(MigrationRiskLevel level)
    {
        return level switch
        {
            MigrationRiskLevel.Dangerous => "error",
            MigrationRiskLevel.Warning => "warning",
            MigrationRiskLevel.Safe => "notice",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown risk level."),
        };
    }

    private static string NewStopCommandsToken() => Guid.NewGuid().ToString("N");

    /// <summary>
    /// Escapes a workflow command message so it stays on one line and cannot be misread as a property delimiter.
    /// </summary>
    /// <param name="value">Raw message text.</param>
    /// <returns>The escaped text.</returns>
    internal static string EscapeData(string value)
    {
        return value
            .Replace("%", "%25")
            .Replace("\r", "%0D")
            .Replace("\n", "%0A");
    }

    /// <summary>
    /// Escapes a workflow command property value (such as <c>title</c>), which additionally cannot contain <c>:</c> or <c>,</c>.
    /// </summary>
    /// <param name="value">Raw property text.</param>
    /// <returns>The escaped text.</returns>
    internal static string EscapeProperty(string value)
    {
        return EscapeData(value)
            .Replace(":", "%3A")
            .Replace(",", "%2C");
    }
}
