namespace DotnetDbMigrationsCi;

/// <summary>
/// Configuration for the migration dry-run and safety analysis.
/// </summary>
public sealed class MigrationSafetyOptions
{
    /// <summary>
    /// Migration to diff from. <c>null</c> means the currently applied migration (or the empty database if none).
    /// </summary>
    public string? FromMigration { get; set; }

    /// <summary>
    /// Migration to diff to. <c>null</c> means the latest migration in the assembly.
    /// </summary>
    public string? ToMigration { get; set; }

    /// <summary>
    /// Generate an idempotent script (<c>IF NOT EXISTS</c> guards) instead of a plain one.
    /// </summary>
    public bool Idempotent { get; set; }

    /// <summary>
    /// Minimum severity that fails the run. Findings below this level are reported but do not block.
    /// </summary>
    public MigrationRiskLevel FailOn { get; set; } = MigrationRiskLevel.Dangerous;

    /// <summary>
    /// Rule identifiers to suppress entirely, e.g. <c>"DropColumn"</c>.
    /// </summary>
    public ISet<string> SuppressedRules { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Path to write the generated SQL script to. <c>null</c> disables writing.
    /// </summary>
    public string? OutputScriptPath { get; set; }

    /// <summary>
    /// Path to write the machine-readable report (JSON) to. <c>null</c> disables writing.
    /// </summary>
    public string? OutputReportPath { get; set; }
}
