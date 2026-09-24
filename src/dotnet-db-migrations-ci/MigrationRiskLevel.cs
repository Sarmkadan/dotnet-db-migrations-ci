namespace DotnetDbMigrationsCi;

/// <summary>
/// Severity of a migration operation as judged by the safety rules.
/// </summary>
public enum MigrationRiskLevel
{
    /// <summary>Additive or otherwise harmless change (add table, add nullable column, create index).</summary>
    Safe = 0,

    /// <summary>Potentially slow or locking, but not data-destructive (add non-nullable column with default, rebuild index).</summary>
    Warning = 1,

    /// <summary>Data-destructive or irreversible change (drop table, drop column, narrow type, rename without copy).</summary>
    Dangerous = 2,
}
