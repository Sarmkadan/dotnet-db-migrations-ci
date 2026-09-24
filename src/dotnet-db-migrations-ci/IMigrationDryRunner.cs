namespace DotnetDbMigrationsCi;

/// <summary>
/// Entry point: generates the SQL diff for a migration range and runs safety rules over it.
/// </summary>
public interface IMigrationDryRunner
{
    /// <summary>
    /// Produces the SQL script for the configured migration range without touching the database.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The SQL script text.</returns>
    Task<string> GenerateScriptAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Runs all registered <see cref="IMigrationSafetyRule"/>s over the pending operations.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Findings ordered by descending severity.</returns>
    Task<IReadOnlyList<MigrationFinding>> AnalyzeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates the script, analyzes it, writes any configured outputs and returns the combined result.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The combined result; <see cref="MigrationDryRunResult.Blocked"/> tells CI whether to fail.</returns>
    Task<MigrationDryRunResult> RunAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Formats a <see cref="MigrationDryRunResult"/> for a specific sink (console, JSON, GitHub annotations, ...).
/// </summary>
public interface IMigrationReportWriter
{
    /// <summary>
    /// Writes the result to the given output.
    /// </summary>
    /// <param name="result">Dry-run result.</param>
    /// <param name="output">Destination writer.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task WriteAsync(MigrationDryRunResult result, TextWriter output, CancellationToken cancellationToken = default);
}
