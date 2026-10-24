using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationDryRunnerTests
{
    [Fact]
    public void Constructor_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MigrationDryRunner(null!, Array.Empty<IMigrationSafetyRule>()));
    }

    [Fact]
    public void Constructor_NullRules_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), null!));
    }

    [Fact]
    public void Constructor_WithSources_NullOperationSource_Throws()
    {
        var source = new InMemoryMigrationOperationSource(Array.Empty<PendingMigration>());
        Assert.Throws<ArgumentNullException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), Array.Empty<IMigrationSafetyRule>(), null!, source));
    }

    [Fact]
    public void Constructor_WithSources_NullScriptGenerator_Throws()
    {
        var source = new InMemoryMigrationOperationSource(Array.Empty<PendingMigration>());
        Assert.Throws<ArgumentNullException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), Array.Empty<IMigrationSafetyRule>(), source, null!));
    }

    [Fact]
    public void Options_DefaultFailOn_IsDangerous()
    {
        var options = new MigrationSafetyOptions();
        Assert.Equal(MigrationRiskLevel.Dangerous, options.FailOn);
    }

    [Fact]
    public void Constructor_RulesContainNull_ThrowsArgumentException()
    {
        var rules = new IMigrationSafetyRule[] { new FakeRule("DropColumn"), null! };

        var ex = Assert.Throws<ArgumentException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), rules));
        Assert.Equal("rules", ex.ParamName);
        Assert.StartsWith("Rules must not contain null.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_DuplicateIdsDifferingByCase_ThrowsArgumentException()
    {
        var rules = new IMigrationSafetyRule[] { new FakeRule("DropColumn"), new FakeRule("dropcolumn") };

        var ex = Assert.Throws<ArgumentException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), rules));
        Assert.Equal("rules", ex.ParamName);
        Assert.Contains("dropcolumn", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_RuleWithEmptyId_ThrowsArgumentExceptionNamingRuleType(string? id)
    {
        var rules = new IMigrationSafetyRule[] { new FakeRule(id) };

        var ex = Assert.Throws<ArgumentException>(() => new MigrationDryRunner(new MigrationSafetyOptions(), rules));
        Assert.Equal("rules", ex.ParamName);
        Assert.StartsWith("Rule FakeRule has an empty Id.", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_FailOnNotDefined_ThrowsArgumentOutOfRangeException()
    {
        var options = new MigrationSafetyOptions { FailOn = (MigrationRiskLevel)42 };

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new MigrationDryRunner(options, Array.Empty<IMigrationSafetyRule>()));
        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void Constructor_WithSources_FailOnNotDefined_ThrowsArgumentOutOfRangeException()
    {
        var source = new InMemoryMigrationOperationSource(Array.Empty<PendingMigration>());
        var options = new MigrationSafetyOptions { FailOn = (MigrationRiskLevel)42 };

        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => new MigrationDryRunner(options, Array.Empty<IMigrationSafetyRule>(), source, source));
        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void Constructor_DistinctValidRules_Constructs()
    {
        var rules = new IMigrationSafetyRule[] { new FakeRule("DropColumn"), new FakeRule("DropTable"), new FakeRule("RawSql") };

        var runner = new MigrationDryRunner(new MigrationSafetyOptions(), rules);

        Assert.NotNull(runner);
    }

    [Fact]
    public void Constructor_LazyRules_EnumeratedExactlyOnce()
    {
        var rules = new CountingRules(new FakeRule("DropColumn"), new FakeRule("DropTable"));

        _ = new MigrationDryRunner(new MigrationSafetyOptions(), rules);

        Assert.Equal(1, rules.Enumerations);
    }

    private sealed class FakeRule : IMigrationSafetyRule
    {
        public FakeRule(string? id)
        {
            Id = id!;
        }

        public string Id { get; }

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            return Array.Empty<MigrationFinding>();
        }
    }

    private sealed class CountingRules : IEnumerable<IMigrationSafetyRule>
    {
        private readonly IReadOnlyList<IMigrationSafetyRule> _rules;

        public CountingRules(params IMigrationSafetyRule[] rules)
        {
            _rules = rules;
        }

        public int Enumerations { get; private set; }

        public IEnumerator<IMigrationSafetyRule> GetEnumerator()
        {
            Enumerations++;
            return _rules.GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
