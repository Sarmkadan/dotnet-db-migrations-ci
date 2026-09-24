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
    public void Options_DefaultFailOn_IsDangerous()
    {
        var options = new MigrationSafetyOptions();
        Assert.Equal(MigrationRiskLevel.Dangerous, options.FailOn);
    }
}
