namespace DotnetDbMigrationsCi.Rules;

/// <summary>
/// Flags <c>AlterColumn</c> operations that can fail on existing data as <see cref="MigrationRiskLevel.Dangerous"/>:
/// narrowing the store type (values that no longer fit are truncated or rejected) and making a nullable column non-nullable
/// (existing NULLs make the <c>ALTER</c> fail). When both apply, a single finding describes both.
/// </summary>
public sealed class AlterColumnNarrowingRule : IMigrationSafetyRule
{
    private const string RuleId = "NarrowColumn";
    private const string AlterColumnKind = "AlterColumn";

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
        if (info.Kind != AlterColumnKind || info.OldColumn is null)
        {
            yield break;
        }

        string? oldType = info.OldColumn.ColumnType;
        string? newType = info.ColumnType;
        bool narrowed = SqlTypeWidth.IsNarrowing(oldType, newType);
        bool becomesNotNull = info.OldColumn.IsNullable == true && info.IsNullable == false;
        if (!narrowed && !becomesNotNull)
        {
            yield break;
        }

        var reasons = new List<string>();
        if (narrowed)
        {
            reasons.Add("Narrowing the type truncates or rejects existing values that do not fit. "
                + "Widen the type, or copy the data into a new column of the target type and drop the old one in a later migration.");
        }

        if (becomesNotNull)
        {
            reasons.Add("Making the column NOT NULL fails while any existing row holds NULL. "
                + "Backfill the NULLs first, then make the column non-nullable in a later migration.");
        }

        yield return new MigrationFinding(
            Id,
            MigrationRiskLevel.Dangerous,
            migrationId,
            info.Describe(),
            $"Altering '{info.Name}' from {oldType ?? "(unspecified)"} to {newType ?? "(unspecified)"}. " + string.Join(" ", reasons));
    }
}
