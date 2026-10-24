using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationDryRunnerAnalyzeTests
{
    [Fact]
    public async Task AnalyzeAsync_WithoutOperationSource_Throws()
    {
        var runner = new MigrationDryRunner(new MigrationSafetyOptions(), Array.Empty<IMigrationSafetyRule>());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.AnalyzeAsync());
        Assert.Contains("4-argument constructor", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnalyzeAsync_EmptySource_ReturnsEmptyList()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), Array.Empty<PendingMigration>(), new RecordingRule("Any", MigrationRiskLevel.Dangerous));

        var findings = await runner.AnalyzeAsync();

        Assert.Empty(findings);
    }

    [Fact]
    public async Task AnalyzeAsync_SuppressedRule_IsNotInvoked()
    {
        var suppressed = new RecordingRule("DropColumn", MigrationRiskLevel.Dangerous);
        var active = new RecordingRule("Rename", MigrationRiskLevel.Warning);
        var options = new MigrationSafetyOptions();
        options.SuppressedRules.Add("dropcolumn");
        var runner = CreateRunner(options, OneMigration("001_Init"), suppressed, active);

        var findings = await runner.AnalyzeAsync();

        Assert.Empty(suppressed.Calls);
        Assert.Equal(new[] { "001_Init" }, active.Calls);
        Assert.Equal(new[] { "Rename" }, findings.Select(f => f.RuleId));
    }

    [Fact]
    public async Task AnalyzeAsync_SortsBySeverityThenMigrationThenRule()
    {
        var safe = new RecordingRule("SafeRule", MigrationRiskLevel.Safe);
        var warning = new RecordingRule("WarnRule", MigrationRiskLevel.Warning);
        var dangerous = new RecordingRule("DangerRule", MigrationRiskLevel.Dangerous);
        var migrations = new[]
        {
            new PendingMigration("002_Second", new object[] { new object() }),
            new PendingMigration("001_First", new object[] { new object() }),
        };
        var runner = CreateRunner(new MigrationSafetyOptions(), migrations, safe, warning, dangerous);

        var findings = await runner.AnalyzeAsync();

        Assert.Equal(
            new[]
            {
                (MigrationRiskLevel.Dangerous, "001_First", "DangerRule"),
                (MigrationRiskLevel.Dangerous, "002_Second", "DangerRule"),
                (MigrationRiskLevel.Warning, "001_First", "WarnRule"),
                (MigrationRiskLevel.Warning, "002_Second", "WarnRule"),
                (MigrationRiskLevel.Safe, "001_First", "SafeRule"),
                (MigrationRiskLevel.Safe, "002_Second", "SafeRule"),
            },
            findings.Select(f => (f.Level, f.Migration, f.RuleId)));
    }

    [Fact]
    public async Task AnalyzeAsync_EvaluatesEveryRuleForEveryOperation()
    {
        var rule = new RecordingRule("Any", MigrationRiskLevel.Safe);
        var first = new object();
        var second = new object();
        var migrations = new[]
        {
            new PendingMigration("001_Init", new[] { first, second }),
            new PendingMigration("002_Users", new[] { first }),
        };
        var runner = CreateRunner(new MigrationSafetyOptions(), migrations, rule);

        await runner.AnalyzeAsync();

        Assert.Equal(new[] { "001_Init", "001_Init", "002_Users" }, rule.Calls);
    }

    [Fact]
    public async Task AnalyzeAsync_RespectsFromAndToRange()
    {
        var rule = new RecordingRule("Any", MigrationRiskLevel.Safe);
        var migrations = new[]
        {
            new PendingMigration("001_Init", new object[] { new object() }),
            new PendingMigration("002_Users", new object[] { new object() }),
            new PendingMigration("003_Orders", new object[] { new object() }),
        };
        var options = new MigrationSafetyOptions { FromMigration = "001_Init", ToMigration = "002_Users" };
        var runner = CreateRunner(options, migrations, rule);

        await runner.AnalyzeAsync();

        Assert.Equal(new[] { "002_Users" }, rule.Calls);
    }

    private static MigrationDryRunner CreateRunner(
        MigrationSafetyOptions options,
        IEnumerable<PendingMigration> migrations,
        params IMigrationSafetyRule[] rules)
    {
        var source = new InMemoryMigrationOperationSource(migrations);
        return new MigrationDryRunner(options, rules, source, source);
    }

    private static PendingMigration[] OneMigration(string id)
    {
        return new[] { new PendingMigration(id, new object[] { new object() }) };
    }

    /// <summary>
    /// Records the migration id of every <see cref="Evaluate"/> call and returns one finding per call at a configured level.
    /// </summary>
    private sealed class RecordingRule : IMigrationSafetyRule
    {
        private readonly MigrationRiskLevel _level;

        public RecordingRule(string id, MigrationRiskLevel level)
        {
            Id = id;
            _level = level;
        }

        public string Id { get; }

        public List<string> Calls { get; } = new();

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            Calls.Add(migrationId);
            yield return new MigrationFinding(Id, _level, migrationId, Id, $"{Id} in {migrationId}");
        }
    }
}
