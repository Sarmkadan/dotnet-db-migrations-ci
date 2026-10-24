namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Flags <c>RenameColumn</c> and <c>RenameTable</c> operations as <see cref="MigrationRiskLevel.Dangerous"/>: a rename without a copy breaks
/// any code that still runs the old version during a rolling deploy. <c>RenameIndex</c> and <c>RenameSequence</c> are reported as
/// <see cref="MigrationRiskLevel.Safe"/> so the report shows them, since they do not affect application code.
/// </summary>
public sealed class RenameRule : IMigrationSafetyRule
{
    private const string RuleId = "Rename";
    private const string RenameColumnKind = "RenameColumn";
    private const string RenameTableKind = "RenameTable";
    private const string RenameIndexKind = "RenameIndex";
    private const string RenameSequenceKind = "RenameSequence";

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
            case RenameColumnKind:
            case RenameTableKind:
                yield return new MigrationFinding(
                    Id,
                    MigrationRiskLevel.Dangerous,
                    migrationId,
                    info.Describe(),
                    $"Renaming '{info.Name}' to '{info.NewName}' breaks any code that still runs the old version during a rolling deploy. "
                        + "Use expand/contract instead: add the new object, copy the data, switch the application to it, "
                        + "and drop the old one in a later migration.");
                yield break;

            case RenameIndexKind:
            case RenameSequenceKind:
                yield return new MigrationFinding(
                    Id,
                    MigrationRiskLevel.Safe,
                    migrationId,
                    info.Describe(),
                    $"Renaming '{info.Name}' to '{info.NewName}' does not affect application code.");
                yield break;

            default:
                yield break;
        }
    }
}
