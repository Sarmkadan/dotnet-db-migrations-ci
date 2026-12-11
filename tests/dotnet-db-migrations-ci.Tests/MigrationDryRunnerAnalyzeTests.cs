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
    public async Task AnalyzeAsync_EmptySource_ReturnsEmptyFindingsAndNeverCallsRules()
    {
        var rule = new RecordingRule("Any", MigrationRiskLevel.Dangerous);
        var runner = CreateRunner(new MigrationSafetyOptions(), Array.Empty<PendingMigration>(), rule);

        var findings = await runner.AnalyzeAsync();

        Assert.Empty(findings);
        Assert.Empty(rule.Calls);
    }

    [Fact]
    public async Task AnalyzeAsync_SuppressedRule_IsNeverInvoked_CaseInsensitively()
    {
        var suppressed = new RecordingRule("DropColumn", MigrationRiskLevel.Dangerous);
        var active = new RecordingRule("Rename", MigrationRiskLevel.Warning);
        var options = new MigrationSafetyOptions();
        options.SuppressedRules.Add("dropcolumn");
        var runner = CreateRunner(options, OneMigration("001_Init", "AddTable Users"), suppressed, active);

        var findings = await runner.AnalyzeAsync();

        Assert.Empty(suppressed.Calls);
        Assert.Equal(new[] { "Rename" }, findings.Select(f => f.RuleId));
    }

    [Fact]
    public async Task AnalyzeAsync_NonSuppressedRules_ReceiveEveryOperationOfEveryMigrationExactlyOnce_InMigrationOrder()
    {
        var first = new RecordingRule("First", MigrationRiskLevel.Safe);
        var second = new RecordingRule("Second", MigrationRiskLevel.Safe);
        var migrations = new[]
        {
            new PendingMigration("001_Init", new object[] { "AddTable Users", "AddColumn Users.Name" }),
            new PendingMigration("002_Orders", new object[] { "AddTable Orders" }),
        };
        var runner = CreateRunner(new MigrationSafetyOptions(), migrations, first, second);

        await runner.AnalyzeAsync();

        var expected = new[]
        {
            ("001_Init", (object)"AddTable Users"),
            ("001_Init", (object)"AddColumn Users.Name"),
            ("002_Orders", (object)"AddTable Orders"),
        };
        Assert.Equal(expected, first.Calls);
        Assert.Equal(expected, second.Calls);
    }

    [Fact]
    public async Task AnalyzeAsync_FindingsFromSafeDangerousWarning_AreOrderedBySeverityDescending()
    {
        var safe = new RecordingRule("SafeRule", MigrationRiskLevel.Safe);
        var dangerous = new RecordingRule("DangerRule", MigrationRiskLevel.Dangerous);
        var warning = new RecordingRule("WarnRule", MigrationRiskLevel.Warning);
        var runner = CreateRunner(new MigrationSafetyOptions(), OneMigration("001_Init", "op"), safe, dangerous, warning);

        var findings = await runner.AnalyzeAsync();

        Assert.Equal(
            new[] { MigrationRiskLevel.Dangerous, MigrationRiskLevel.Warning, MigrationRiskLevel.Safe },
            findings.Select(f => f.Level));
    }

    [Fact]
    public async Task AnalyzeAsync_SameSeverity_IsSortedByMigrationOrdinally()
    {
        var rule = new RecordingRule("DangerRule", MigrationRiskLevel.Dangerous);
        var migrations = new[]
        {
            new PendingMigration("B", new object[] { "op" }),
            new PendingMigration("A", new object[] { "op" }),
        };
        var runner = CreateRunner(new MigrationSafetyOptions(), migrations, rule);

        var findings = await runner.AnalyzeAsync();

        Assert.Equal(new[] { "A", "B" }, findings.Select(f => f.Migration));
    }

    [Fact]
    public async Task AnalyzeAsync_WithFromAndTo_OnlyEvaluatesMigrationsInRange()
    {
        var rule = new RecordingRule("Any", MigrationRiskLevel.Safe);
        var migrations = new[]
        {
            new PendingMigration("M1", new object[] { "op1" }),
            new PendingMigration("M2", new object[] { "op2" }),
            new PendingMigration("M3", new object[] { "op3" }),
        };
        var options = new MigrationSafetyOptions { FromMigration = "M1", ToMigration = "M2" };
        var runner = CreateRunner(options, migrations, rule);

        await runner.AnalyzeAsync();

        Assert.Equal(new[] { ("M2", (object)"op2") }, rule.Calls);
    }

    [Fact]
    public async Task AnalyzeAsync_RuleThatThrows_PropagatesException()
    {
        var thrower = new ThrowingRule("Boom");
        var runner = CreateRunner(new MigrationSafetyOptions(), OneMigration("001_Init", "op"), thrower);

        var ex = await Assert.ThrowsAsync<MigrationRuleException>(() => runner.AnalyzeAsync());

        Assert.Equal("Boom", ex.RuleId);
        Assert.Equal("001_Init", ex.MigrationId);
        Assert.Equal("String", ex.OperationKind);
        var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Equal("rule failed", inner.Message);
        Assert.Equal(
            "Rule 'Boom' failed on migration '001_Init', operation 'String': rule failed",
            ex.Message);
    }

    [Fact]
    public async Task AnalyzeAsync_RuleThrowsOperationCanceled_IsNotWrapped()
    {
        var rule = new CancelingRule("Cancel");
        var runner = CreateRunner(new MigrationSafetyOptions(), OneMigration("001_Init", "op"), rule);

        await Assert.ThrowsAsync<OperationCanceledException>(() => runner.AnalyzeAsync());
    }

    [Fact]
    public async Task AnalyzeAsync_LazyRuleThrowsDuringEnumeration_IsWrapped()
    {
        var rule = new LazyThrowingRule("Lazy");
        var runner = CreateRunner(new MigrationSafetyOptions(), OneMigration("001_Init", "op"), rule);

        var ex = await Assert.ThrowsAsync<MigrationRuleException>(() => runner.AnalyzeAsync());

        Assert.Equal("Lazy", ex.RuleId);
        Assert.Equal("001_Init", ex.MigrationId);
        Assert.Equal("String", ex.OperationKind);
        var inner = Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Equal("lazy rule failed", inner.Message);
    }

    [Fact]
    public async Task AnalyzeAsync_AlreadyCancelled_ThrowsOperationCanceledException()
    {
        var rule = new RecordingRule("Any", MigrationRiskLevel.Safe);
        var runner = CreateRunner(new MigrationSafetyOptions(), OneMigration("001_Init", "op"), rule);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.AnalyzeAsync(cts.Token));
        Assert.Empty(rule.Calls);
    }

    [Fact]
    public async Task AnalyzeAsync_SuppressedRuleAddedAfterConstruction_IsIgnored()
    {
        var rule = new RecordingRule("DropColumn", MigrationRiskLevel.Dangerous);
        var options = new MigrationSafetyOptions();
        var runner = CreateRunner(options, OneMigration("001_Init", "DropColumn Orders.Legacy"), rule);

        options.SuppressedRules.Add("DropColumn");
        var findings = await runner.AnalyzeAsync();

        Assert.Single(rule.Calls);
        Assert.Single(findings);
    }

    private static MigrationDryRunner CreateRunner(
        MigrationSafetyOptions options,
        IEnumerable<PendingMigration> migrations,
        params IMigrationSafetyRule[] rules)
    {
        var source = new InMemoryMigrationOperationSource(migrations);
        return new MigrationDryRunner(options, rules, source, source);
    }

    private static PendingMigration[] OneMigration(string id, object operation)
    {
        return new[] { new PendingMigration(id, new[] { operation }) };
    }

    /// <summary>
    /// Records every <see cref="Evaluate"/> call as a <c>(migrationId, operation)</c> pair and returns one finding
    /// per call at a configured level. An optional predicate limits which operations produce a finding.
    /// </summary>
    private sealed class RecordingRule : IMigrationSafetyRule
    {
        private readonly MigrationRiskLevel _level;
        private readonly Func<object, bool>? _predicate;

        public RecordingRule(string id, MigrationRiskLevel level, Func<object, bool>? predicate = null)
        {
            Id = id;
            _level = level;
            _predicate = predicate;
        }

        public string Id { get; }

        public List<(string MigrationId, object Operation)> Calls { get; } = new();

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            Calls.Add((migrationId, operation));

            if (_predicate is not null && !_predicate(operation))
            {
                return Array.Empty<MigrationFinding>();
            }

            return new[] { new MigrationFinding(Id, _level, migrationId, operation.ToString()!, $"{Id} in {migrationId}") };
        }
    }

    private sealed class ThrowingRule : IMigrationSafetyRule
    {
        public ThrowingRule(string id)
        {
            Id = id;
        }

        public string Id { get; }

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            throw new InvalidOperationException("rule failed");
        }
    }

    private sealed class CancelingRule : IMigrationSafetyRule
    {
        public CancelingRule(string id)
        {
            Id = id;
        }

        public string Id { get; }

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            throw new OperationCanceledException();
        }
    }

    private sealed class LazyThrowingRule : IMigrationSafetyRule
    {
        public LazyThrowingRule(string id)
        {
            Id = id;
        }

        public string Id { get; }

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            yield return new MigrationFinding(Id, MigrationRiskLevel.Safe, migrationId, operation.ToString()!, "first");
            throw new InvalidOperationException("lazy rule failed");
        }
    }
}
