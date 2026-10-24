namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Reports index and constraint changes that are not data-destructive but can affect performance or integrity.
/// <c>DropIndex</c> can cause query plan regressions and table scans, and <c>DropPrimaryKey</c> / <c>DropUniqueConstraint</c>
/// may allow duplicate rows until the constraint is re-added (all <see cref="MigrationRiskLevel.Warning"/>).
/// <c>CreateIndex</c> is reported as <see cref="MigrationRiskLevel.Safe"/> as information: building an index locks the table
/// on non-Enterprise SQL Server.
/// </summary>
public sealed class DropIndexRule : IMigrationSafetyRule
{
    private const string RuleId = "DropIndex";
    private const string DropIndexKind = "DropIndex";
    private const string DropPrimaryKeyKind = "DropPrimaryKey";
    private const string DropUniqueConstraintKind = "DropUniqueConstraint";
    private const string CreateIndexKind = "CreateIndex";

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
        switch (info.Kind)
        {
            case DropIndexKind:
                yield return new MigrationFinding(
                    Id,
                    MigrationRiskLevel.Warning,
                    migrationId,
                    info.Describe(),
                    $"Dropping index '{info.Name}' is not data-destructive, but queries that relied on it can regress to table scans. "
                        + "Confirm that no query or report depends on it, or replace it with an equivalent index first.");
                yield break;

            case DropPrimaryKeyKind:
            case DropUniqueConstraintKind:
                yield return new MigrationFinding(
                    Id,
                    MigrationRiskLevel.Warning,
                    migrationId,
                    info.Describe(),
                    $"Dropping constraint '{info.Name}' may allow duplicate rows until it is added back. "
                        + "Re-add the constraint in the same migration or deployment, and check that existing data satisfies it.");
                yield break;

            case CreateIndexKind:
                yield return new MigrationFinding(
                    Id,
                    MigrationRiskLevel.Safe,
                    migrationId,
                    info.Describe(),
                    $"Creating index '{info.Name}' locks the table while it is built on non-Enterprise SQL Server. "
                        + "Use ONLINE = ON where the edition supports it, or run the migration off-peak.");
                yield break;

            default:
                yield break;
        }
    }
}
