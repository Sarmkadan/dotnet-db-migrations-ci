using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DotnetDbMigrationsCi.Reporting;

/// <summary>
/// Writes a machine-readable JSON migration safety report, the format referenced by
/// <see cref="MigrationSafetyOptions.OutputReportPath"/>.
/// </summary>
/// <remarks>
/// The on-disk shape is defined by a private DTO rather than by <see cref="MigrationDryRunResult"/>,
/// so changes to the public records do not silently change the report contract.
/// </remarks>
public sealed class JsonReportWriter : IMigrationReportWriter
{
    // The default encoder escapes non-ASCII and HTML-sensitive characters (<, >, &, ', +), which makes
    // migration names and SQL unreadable in the artifact. The relaxed encoder keeps them verbatim while
    // still escaping quotes, backslashes and control characters, so the output stays valid JSON. This is
    // safe because the report is a file artifact and is never embedded into HTML.
    private static readonly JsonSerializerOptions ReportOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly bool _includeSql;

    /// <summary>
    /// Creates a new <see cref="JsonReportWriter"/>.
    /// </summary>
    /// <param name="includeSql">When <c>true</c>, the generated SQL is included in the <c>sql</c> property; otherwise the property is omitted.</param>
    public JsonReportWriter(bool includeSql = true)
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
        var dto = ToDto(result);
        string json = JsonSerializer.Serialize(dto, ReportOptions);

        await output.WriteAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private ReportDto ToDto(MigrationDryRunResult result)
    {
        int dangerous = 0;
        int warning = 0;
        int safe = 0;

        var findings = new List<FindingDto>(result.Findings.Count);
        foreach (var finding in result.Findings)
        {
            switch (finding.Level)
            {
                case MigrationRiskLevel.Dangerous:
                    dangerous++;
                    break;
                case MigrationRiskLevel.Warning:
                    warning++;
                    break;
                case MigrationRiskLevel.Safe:
                    safe++;
                    break;
            }

            findings.Add(new FindingDto(
                finding.RuleId,
                finding.Level,
                finding.Migration,
                finding.Operation,
                finding.Message));
        }

        var summary = new SummaryDto(result.Findings.Count, dangerous, warning, safe);
        string? sql = _includeSql ? result.Sql : null;

        return new ReportDto(result.Blocked, summary, findings, sql);
    }

    private sealed record ReportDto(
        bool Blocked,
        SummaryDto Summary,
        IReadOnlyList<FindingDto> Findings,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Sql);

    private sealed record SummaryDto(int Total, int Dangerous, int Warning, int Safe);

    private sealed record FindingDto(
        string RuleId,
        MigrationRiskLevel Level,
        string Migration,
        string Operation,
        string Message);
}
