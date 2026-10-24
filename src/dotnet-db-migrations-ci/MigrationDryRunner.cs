namespace DotnetDbMigrationsCi;

/// <summary>
/// Default <see cref="IMigrationDryRunner"/> built on top of EF Core's <c>IMigrator</c> and
/// <c>IMigrationsAssembly</c>. Never opens a connection to the target database.
/// </summary>
public sealed class MigrationDryRunner : IMigrationDryRunner
{
    private readonly MigrationSafetyOptions _options;
    private readonly IReadOnlyList<IMigrationSafetyRule> _rules;
    private readonly IMigrationOperationSource? _operationSource;
    private readonly IMigrationScriptGenerator? _scriptGenerator;

    /// <summary>
    /// Creates a runner without an operation source or script generator.
    /// </summary>
    /// <param name="options">Run configuration.</param>
    /// <param name="rules">Safety rules to apply. Rules listed in <see cref="MigrationSafetyOptions.SuppressedRules"/> are skipped.</param>
    public MigrationDryRunner(MigrationSafetyOptions options, IEnumerable<IMigrationSafetyRule> rules)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _rules = (rules ?? throw new ArgumentNullException(nameof(rules))).ToList();
    }

    /// <summary>
    /// Creates a runner that reads pending operations from <paramref name="operationSource"/> and renders SQL with <paramref name="scriptGenerator"/>.
    /// </summary>
    /// <param name="options">Run configuration.</param>
    /// <param name="rules">Safety rules to apply. Rules listed in <see cref="MigrationSafetyOptions.SuppressedRules"/> are skipped.</param>
    /// <param name="operationSource">Source of the pending migrations and their operations.</param>
    /// <param name="scriptGenerator">Generator for the SQL script of the configured range.</param>
    public MigrationDryRunner(
        MigrationSafetyOptions options,
        IEnumerable<IMigrationSafetyRule> rules,
        IMigrationOperationSource operationSource,
        IMigrationScriptGenerator scriptGenerator)
        : this(options, rules)
    {
        _operationSource = operationSource ?? throw new ArgumentNullException(nameof(operationSource));
        _scriptGenerator = scriptGenerator ?? throw new ArgumentNullException(nameof(scriptGenerator));
    }

    /// <inheritdoc />
    public Task<string> GenerateScriptAsync(CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The runner was created with the 2-argument constructor and therefore has no <see cref="IMigrationOperationSource"/>.
    /// </exception>
    public async Task<IReadOnlyList<MigrationFinding>> AnalyzeAsync(CancellationToken cancellationToken = default)
    {
        if (_operationSource is null)
        {
            throw new InvalidOperationException(
                "AnalyzeAsync requires an IMigrationOperationSource. Create the runner with the 4-argument constructor that takes an operation source and a script generator.");
        }

        IReadOnlyList<PendingMigration> migrations = await _operationSource
            .GetPendingAsync(_options.FromMigration, _options.ToMigration, cancellationToken)
            .ConfigureAwait(false);

        List<IMigrationSafetyRule> effectiveRules = _rules
            .Where(rule => !_options.SuppressedRules.Contains(rule.Id))
            .ToList();

        var findings = new List<MigrationFinding>();
        foreach (PendingMigration migration in migrations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (object operation in migration.Operations)
            {
                foreach (IMigrationSafetyRule rule in effectiveRules)
                {
                    findings.AddRange(rule.Evaluate(migration.Id, operation));
                }
            }
        }

        return findings
            .OrderByDescending(finding => finding.Level)
            .ThenBy(finding => finding.Migration, StringComparer.Ordinal)
            .ThenBy(finding => finding.RuleId, StringComparer.Ordinal)
            .ToList();
    }

    /// <inheritdoc />
    public Task<MigrationDryRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }
}
