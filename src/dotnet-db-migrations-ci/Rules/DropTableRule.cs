namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Flags <c>DropTable</c> operations as <see cref="MigrationRiskLevel.Dangerous"/>: dropping a table destroys all of its data.
/// </summary>
public sealed class DropTableRule : IMigrationSafetyRule
{
    private const string RuleId = "DropTable";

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
        if (info.Kind != "DropTable")
        {
            yield break;
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Dangerous,
            migrationId,
            info.Describe(),
            "Dropping a table permanently destroys all of its data. Rename or archive the table first "
                + "(for example to <name>_archived), deploy, and drop it in a later release once the old table is confirmed unused.");
    }
}
