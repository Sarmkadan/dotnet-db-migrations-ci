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
}
