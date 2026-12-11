namespace DotnetDbMigrationsCi.Reporting;

/// <summary>
/// Writes a human-readable migration safety report suitable for CI logs.
/// </summary>
public sealed class ConsoleReportWriter : IMigrationReportWriter
{
    private const int MinRuleIdWidth = 12;
    private const int MinLevelWidth = 12;

    private readonly bool _includeSql;

    /// <summary>
    /// Creates a new <see cref="ConsoleReportWriter"/>.
    /// </summary>
    /// <param name="includeSql">When <c>true</c>, appends the generated SQL after the result line.</param>
    public ConsoleReportWriter(bool includeSql = false)
    {
        _includeSql = includeSql;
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
        await output.WriteLineAsync("Migration safety report".AsMemory(), cancellationToken).ConfigureAwait(false);
        await output.WriteLineAsync("=======================".AsMemory(), cancellationToken).ConfigureAwait(false);

        if (result.Findings.Count == 0)
        {
            await output.WriteLineAsync("No findings.".AsMemory(), cancellationToken).ConfigureAwait(false);
        }
        else
        {
            int dangerousCount = 0;
            int warningCount = 0;
            int safeCount = 0;

            int ruleIdWidth = Math.Max(MinRuleIdWidth, result.Findings.Max(f => f.RuleId.Length));
            int levelWidth = Math.Max(MinLevelWidth, result.Findings.Max(f => $"[{f.Level}]".Length));
            string messageIndent = new string(' ', levelWidth + 1);

            foreach (var finding in result.Findings)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string level = $"[{finding.Level}]";
                string line = $"{level.PadRight(levelWidth)} {finding.RuleId.PadRight(ruleIdWidth)} {finding.Migration}  {finding.Operation}";
                await output.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);

                foreach (var messageLine in finding.Message.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
                {
                    await output.WriteLineAsync($"{messageIndent}{messageLine}".AsMemory(), cancellationToken).ConfigureAwait(false);
                }

                switch (finding.Level)
                {
                    case MigrationRiskLevel.Dangerous:
                        dangerousCount++;
                        break;
                    case MigrationRiskLevel.Warning:
                        warningCount++;
                        break;
                    case MigrationRiskLevel.Safe:
                        safeCount++;
                        break;
                }
            }

            await output.WriteLineAsync(default(ReadOnlyMemory<char>), cancellationToken).ConfigureAwait(false);
            string summary = $"Findings: {result.Findings.Count} (dangerous {dangerousCount}, warning {warningCount}, safe {safeCount})";
            await output.WriteLineAsync(summary.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        string resultLine = result.Blocked ? "Result: BLOCKED" : "Result: OK";
        await output.WriteLineAsync(resultLine.AsMemory(), cancellationToken).ConfigureAwait(false);

        if (_includeSql)
        {
            await output.WriteLineAsync(default(ReadOnlyMemory<char>), cancellationToken).ConfigureAwait(false);
            await output.WriteLineAsync("--- SQL ---".AsMemory(), cancellationToken).ConfigureAwait(false);
            string sqlText = string.IsNullOrWhiteSpace(result.Sql) ? "(empty script)" : result.Sql;
            await output.WriteLineAsync(sqlText.AsMemory(), cancellationToken).ConfigureAwait(false);
        }

        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
