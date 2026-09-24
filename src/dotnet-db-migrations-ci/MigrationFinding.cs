namespace DotnetDbMigrationsCi;

/// <summary>
/// A single safety finding produced by an <see cref="IMigrationSafetyRule"/>.
/// </summary>
/// <param name="RuleId">Stable identifier of the rule that produced the finding, e.g. <c>"DropColumn"</c>.</param>
/// <param name="Level">Assessed severity.</param>
/// <param name="Migration">Migration id the offending operation belongs to.</param>
/// <param name="Operation">Short description of the operation, e.g. <c>"DropColumn Orders.LegacyStatus"</c>.</param>
/// <param name="Message">Human-readable explanation and suggested mitigation.</param>
public sealed record MigrationFinding(
    string RuleId,
    MigrationRiskLevel Level,
    string Migration,
    string Operation,
    string Message);

/// <summary>
/// Result of a full dry-run: the generated SQL plus all findings.
/// </summary>
/// <param name="Sql">Generated SQL script for the migration range.</param>
/// <param name="Findings">Findings ordered by descending severity.</param>
/// <param name="Blocked">Whether the run should fail according to <see cref="MigrationSafetyOptions.FailOn"/>.</param>
public sealed record MigrationDryRunResult(
    string Sql,
    IReadOnlyList<MigrationFinding> Findings,
    bool Blocked);
