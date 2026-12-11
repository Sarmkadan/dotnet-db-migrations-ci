using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DotnetDbMigrationsCi;

/// <summary>
/// Default <see cref="IMigrationDryRunner"/> built on top of EF Core's <c>IMigrator</c> and
/// <c>IMigrationsAssembly</c>. Never opens a connection to the target database.
/// </summary>
public sealed class MigrationDryRunner : IMigrationDryRunner
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly JsonSerializerOptions ReportJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly MigrationSafetyOptions _options;
    private readonly IReadOnlyList<IMigrationSafetyRule> _rules;
    private readonly IMigrationOperationSource? _operationSource;
    private readonly IMigrationScriptGenerator? _scriptGenerator;

    /// <summary>
    /// Creates a runner without an operation source or script generator.
    /// </summary>
    /// <param name="options">Run configuration. Copied when the runner is created; later changes to it have no effect.</param>
    /// <param name="rules">Safety rules to apply. Rules listed in <see cref="MigrationSafetyOptions.SuppressedRules"/> are skipped.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> or <paramref name="rules"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="rules"/> contains a <c>null</c> element, a rule whose <see cref="IMigrationSafetyRule.Id"/> is <c>null</c> or white-space,
    /// or two rules whose ids are equal ignoring case.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="MigrationSafetyOptions.FailOn"/> is not a defined <see cref="MigrationRiskLevel"/> value.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="options"/> has other problems; see <see cref="MigrationSafetyOptions.EnsureValid"/>.</exception>
    public MigrationDryRunner(MigrationSafetyOptions options, IEnumerable<IMigrationSafetyRule> rules)
    {
        _options = Snapshot(options ?? throw new ArgumentNullException(nameof(options)));
        ValidateFailOn(_options);
        _options.EnsureValid();

        List<IMigrationSafetyRule> materialised = (rules ?? throw new ArgumentNullException(nameof(rules))).ToList();
        ValidateRules(materialised);
        _rules = materialised;
    }

    /// <summary>
    /// Creates a runner that reads pending operations from <paramref name="operationSource"/> and renders SQL with <paramref name="scriptGenerator"/>.
    /// </summary>
    /// <param name="options">Run configuration. Copied when the runner is created; later changes to it have no effect.</param>
    /// <param name="rules">Safety rules to apply. Rules listed in <see cref="MigrationSafetyOptions.SuppressedRules"/> are skipped.</param>
    /// <param name="operationSource">Source of the pending migrations and their operations.</param>
    /// <param name="scriptGenerator">Generator for the SQL script of the configured range.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="options"/>, <paramref name="rules"/>, <paramref name="operationSource"/> or <paramref name="scriptGenerator"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="rules"/> contains a <c>null</c> element, a rule whose <see cref="IMigrationSafetyRule.Id"/> is <c>null</c> or white-space,
    /// or two rules whose ids are equal ignoring case.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="MigrationSafetyOptions.FailOn"/> is not a defined <see cref="MigrationRiskLevel"/> value.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="options"/> has other problems; see <see cref="MigrationSafetyOptions.EnsureValid"/>.</exception>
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
    /// <exception cref="InvalidOperationException">
    /// The runner was created with the 2-argument constructor and therefore has no <see cref="IMigrationScriptGenerator"/>.
    /// </exception>
    public async Task<string> GenerateScriptAsync(CancellationToken cancellationToken = default)
    {
        if (_scriptGenerator is null)
        {
            throw new InvalidOperationException(
                "GenerateScriptAsync requires an IMigrationScriptGenerator. Create the runner with the 4-argument constructor that takes an operation source and a script generator.");
        }

        return await _scriptGenerator
            .GenerateAsync(_options.FromMigration, _options.ToMigration, _options.Idempotent, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// The runner was created with the 2-argument constructor and therefore has no <see cref="IMigrationOperationSource"/>.
    /// </exception>
    /// <exception cref="MigrationRuleException">
    /// A rule threw while evaluating an operation. The original exception is <see cref="Exception.InnerException"/>.
    /// <see cref="OperationCanceledException"/> is not wrapped.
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
                    try
                    {
                        // Enumerate inside the try: rules may return lazy iterators that throw during AddRange.
                        findings.AddRange(rule.Evaluate(migration.Id, operation));
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        throw new MigrationRuleException(rule.Id, migration.Id, operation.GetType().Name, ex);
                    }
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
    /// <exception cref="InvalidOperationException">
    /// The runner was created with the 2-argument constructor; see <see cref="GenerateScriptAsync"/> and <see cref="AnalyzeAsync"/>.
    /// </exception>
    public async Task<MigrationDryRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        string sql = await GenerateScriptAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MigrationFinding> findings = await AnalyzeAsync(cancellationToken).ConfigureAwait(false);
        bool blocked = findings.Any(finding => finding.Level >= _options.FailOn);

        if (_options.OutputScriptPath is not null)
        {
            EnsureParentDirectory(_options.OutputScriptPath);
            await File.WriteAllTextAsync(_options.OutputScriptPath, sql, Utf8NoBom, cancellationToken).ConfigureAwait(false);
        }

        var result = new MigrationDryRunResult(sql, findings, blocked);

        if (_options.OutputReportPath is not null)
        {
            EnsureParentDirectory(_options.OutputReportPath);
            await using var stream = File.Create(_options.OutputReportPath);
            await JsonSerializer.SerializeAsync(stream, result, ReportJsonOptions, cancellationToken).ConfigureAwait(false);
        }

        return result;
    }

    private static MigrationSafetyOptions Snapshot(MigrationSafetyOptions options)
    {
        var copy = new MigrationSafetyOptions
        {
            FromMigration = options.FromMigration,
            ToMigration = options.ToMigration,
            Idempotent = options.Idempotent,
            FailOn = options.FailOn,
            OutputScriptPath = options.OutputScriptPath,
            OutputReportPath = options.OutputReportPath,
        };

        foreach (string ruleId in options.SuppressedRules)
        {
            copy.SuppressedRules.Add(ruleId);
        }

        return copy;
    }

    private static void ValidateFailOn(MigrationSafetyOptions options)
    {
        if (!Enum.IsDefined(options.FailOn))
        {
            throw new ArgumentOutOfRangeException(
                nameof(options),
                options.FailOn,
                "FailOn must be a defined MigrationRiskLevel value.");
        }
    }

    private static void ValidateRules(List<IMigrationSafetyRule> rules)
    {
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (IMigrationSafetyRule rule in rules)
        {
            if (rule is null)
            {
                throw new ArgumentException("Rules must not contain null.", nameof(rules));
            }

            if (string.IsNullOrWhiteSpace(rule.Id))
            {
                throw new ArgumentException($"Rule {rule.GetType().Name} has an empty Id.", nameof(rules));
            }

            if (!seenIds.Add(rule.Id))
            {
                throw new ArgumentException($"Duplicate rule id '{rule.Id}'.", nameof(rules));
            }
        }
    }

    private static void EnsureParentDirectory(string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
