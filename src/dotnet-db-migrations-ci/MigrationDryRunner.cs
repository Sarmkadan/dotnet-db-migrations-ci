namespace DotnetDbMigrationsCi;

/// <summary>
/// Default <see cref="IMigrationDryRunner"/> built on top of EF Core's <c>IMigrator</c> and
/// <c>IMigrationsAssembly</c>. Never opens a connection to the target database.
/// </summary>
public sealed class MigrationDryRunner : IMigrationDryRunner
{
    private readonly MigrationSafetyOptions _options;
    private readonly IReadOnlyList<IMigrationSafetyRule> _rules;

    /// <summary>
    /// Creates a runner.
    /// </summary>
    /// <param name="options">Run configuration.</param>
    /// <param name="rules">Safety rules to apply. Rules listed in <see cref="MigrationSafetyOptions.SuppressedRules"/> are skipped.</param>
    public MigrationDryRunner(MigrationSafetyOptions options, IEnumerable<IMigrationSafetyRule> rules)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _rules = (rules ?? throw new ArgumentNullException(nameof(rules))).ToList();
    }

    /// <inheritdoc />
    public Task<string> GenerateScriptAsync(CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<MigrationFinding>> AnalyzeAsync(CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    public Task<MigrationDryRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
