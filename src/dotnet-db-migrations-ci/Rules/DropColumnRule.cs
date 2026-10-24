namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Flags <c>DropColumn</c> operations as <see cref="MigrationRiskLevel.Dangerous"/>: dropping a column destroys its data and breaks any code that still reads or writes it.
/// </summary>
public sealed class DropColumnRule : IMigrationSafetyRule
{
    private const string RuleId = "DropColumn";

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
        if (info.Kind != "DropColumn")
        {
            yield break;
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Dangerous,
            migrationId,
            info.Describe(),
            "Dropping a column permanently destroys its data. Deploy a release that stops reading and writing the column first, "
                + "then drop it in a later migration after a backup has been taken.");
    }
}
