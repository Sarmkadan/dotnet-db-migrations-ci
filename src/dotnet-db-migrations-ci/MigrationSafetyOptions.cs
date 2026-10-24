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

    /// <summary>
    /// Checks the options for values that would make a run fail or write to the wrong place.
    /// </summary>
    /// <returns>Human-readable problems, one per entry. An empty list means the options are valid.</returns>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();

        if (!Enum.IsDefined(FailOn))
        {
            problems.Add($"FailOn must be a defined MigrationRiskLevel value, got {(int)FailOn}.");
        }

        if (FromMigration is not null && string.IsNullOrWhiteSpace(FromMigration))
        {
            problems.Add("FromMigration must not be white-space; use null for the currently applied migration.");
        }

        if (ToMigration is not null && string.IsNullOrWhiteSpace(ToMigration))
        {
            problems.Add("ToMigration must not be white-space; use null for the latest migration.");
        }

        if (FromMigration is not null && ToMigration is not null && FromMigration == ToMigration)
        {
            problems.Add($"FromMigration and ToMigration are both '{ToMigration}', so the diff range is empty.");
        }

        if (OutputScriptPath is not null && !IsUsablePath(OutputScriptPath))
        {
            problems.Add("OutputScriptPath must not be white-space or contain invalid path characters.");
        }

        if (OutputReportPath is not null && !IsUsablePath(OutputReportPath))
        {
            problems.Add("OutputReportPath must not be white-space or contain invalid path characters.");
        }

        if (IsUsablePath(OutputScriptPath) && IsUsablePath(OutputReportPath) && PathsEqual(OutputScriptPath!, OutputReportPath!))
        {
            problems.Add($"OutputScriptPath and OutputReportPath both point to '{OutputScriptPath}'; the report would overwrite the script.");
        }

        if (SuppressedRules.Any(rule => string.IsNullOrWhiteSpace(rule)))
        {
            problems.Add("SuppressedRules must not contain null, empty or white-space rule identifiers.");
        }

        return problems;
    }

    /// <summary>
    /// Throws if <see cref="Validate"/> reports any problem.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The options are invalid. The message lists every problem, joined by <c>"; "</c>.
    /// </exception>
    public void EnsureValid()
    {
        IReadOnlyList<string> problems = Validate();
        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join("; ", problems));
        }
    }

    private static bool IsUsablePath(string? path)
    {
        return path is not null
            && !string.IsNullOrWhiteSpace(path)
            && path.IndexOfAny(Path.GetInvalidPathChars()) < 0;
    }

    private static bool PathsEqual(string first, string second)
    {
        StringComparison comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        try
        {
            return string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), comparison);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return string.Equals(first, second, comparison);
        }
    }
}
