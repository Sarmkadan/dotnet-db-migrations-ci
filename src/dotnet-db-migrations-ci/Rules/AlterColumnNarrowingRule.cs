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
        // EF often leaves ColumnType null and sets only facets, so compare them when the type text does not decide.
        bool facetsNarrowed = !narrowed
            && string.Equals(oldType, newType, StringComparison.OrdinalIgnoreCase)
            && FacetsNarrow(info.OldColumn, info);
        bool becomesNotNull = info.OldColumn.IsNullable == true && info.IsNullable == false;
        if (!narrowed && !facetsNarrowed && !becomesNotNull)
        {
            yield break;
        }

        string from = facetsNarrowed ? DescribeFacets(info.OldColumn) : oldType ?? "(unspecified)";
        string to = facetsNarrowed ? DescribeFacets(info) : newType ?? "(unspecified)";

        var reasons = new List<string>();
        if (narrowed || facetsNarrowed)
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
            $"Altering '{info.Name}' from {from} to {to}. " + string.Join(" ", reasons));
    }

    private static bool FacetsNarrow(MigrationOperationInfo oldColumn, MigrationOperationInfo newColumn)
    {
        if (LengthNarrows(oldColumn.MaxLength, newColumn.MaxLength))
        {
            return true;
        }

        if (oldColumn.Precision is not int oldPrecision || oldColumn.Scale is not int oldScale
            || newColumn.Precision is not int newPrecision || newColumn.Scale is not int newScale)
        {
            return false;
        }

        return newScale < oldScale || newPrecision - newScale < oldPrecision - oldScale;
    }

    // A null length is unbounded (max): going from unbounded to bounded narrows, going to unbounded widens.
    private static bool LengthNarrows(int? oldLength, int? newLength)
    {
        if (newLength is null)
        {
            return false;
        }

        return oldLength is null || newLength < oldLength;
    }

    private static string DescribeFacets(MigrationOperationInfo column)
    {
        if (column.Precision is int precision && column.Scale is int scale)
        {
            return $"precision {precision}, scale {scale}";
        }

        return $"maxLength {column.MaxLength?.ToString() ?? "max"}";
    }
}
