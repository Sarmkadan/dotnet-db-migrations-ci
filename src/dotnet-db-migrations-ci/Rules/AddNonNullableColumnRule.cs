namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Flags <c>AddColumn</c> operations for non-nullable columns. Without a default the <c>ALTER TABLE ... ADD</c> fails on any non-empty table
/// (<see cref="MigrationRiskLevel.Dangerous"/>). With a default it succeeds, but backfilling every existing row can lock a large table (<see cref="MigrationRiskLevel.Warning"/>).
/// </summary>
public sealed class AddNonNullableColumnRule : IMigrationSafetyRule
{
    private const string RuleId = "AddNonNullableColumn";
    private const string AddColumnKind = "AddColumn";

    /// <inheritdoc />
    public string Id => RuleId;

    /// <inheritdoc />
    /// <exception cref="ArgumentNullException"><paramref name="migrationId"/> or <paramref name="operation"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="migrationId"/> is empty or consists only of white-space characters.</exception>
    public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
    {
        RuleGuard.Validate(migrationId, operation);
        return EvaluateCore(migrationId, operation);
    }

    private IEnumerable<MigrationFinding> EvaluateCore(string migrationId, object operation)
    {
        MigrationOperationInfo info = MigrationOperationInfo.From(operation);
        if (info.Kind != AddColumnKind || info.IsNullable != false)
        {
            yield break;
        }

        // Computed and identity columns are filled by the database for existing rows, so adding them does not fail.
        if (info.IsComputed || info.IsIdentity)
        {
            yield break;
        }

        if (info.HasDefault)
        {
            yield return new MigrationFinding(
                Id,
                MigrationRiskLevel.Warning,
                migrationId,
                info.Describe(),
                "Adding a non-nullable column with a default rewrites every existing row to backfill it, which can lock a large table. "
                    + "Run this migration off-peak, or add the column as nullable, backfill in batches, then make it non-nullable.");
            yield break;
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Dangerous,
            migrationId,
            info.Describe(),
            "Adding a non-nullable column without a default fails on any non-empty table. "
                + "Add a default value, or add the column as nullable, backfill it, and then make it non-nullable in a later migration.");
    }
}
