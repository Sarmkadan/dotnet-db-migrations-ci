using DotnetDbMigrationsCi.DependencyInjection;
using DotnetDbMigrationsCi.Reporting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DotnetDbMigrationsCi.Tests.DependencyInjection;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void AddMigrationSafety_NullServices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddMigrationSafety());
    }

    [Fact]
    public void AddMigrationSafety_ResolvesDryRunnerAsMigrationDryRunner()
    {
        using ServiceProvider provider = BuildProvider(o => o.FailOn = MigrationRiskLevel.Warning);
        using IServiceScope scope = provider.CreateScope();

        IMigrationDryRunner runner = scope.ServiceProvider.GetRequiredService<IMigrationDryRunner>();

        Assert.IsType<MigrationDryRunner>(runner);
    }

    [Fact]
    public void AddMigrationSafety_RegistersEveryDefaultRule()
    {
        using ServiceProvider provider = BuildProvider();

        List<IMigrationSafetyRule> rules = provider.GetServices<IMigrationSafetyRule>().ToList();

        Assert.Equal(DefaultRules.All().Count, rules.Count);
    }

    [Fact]
    public void AddMigrationSafety_CalledTwice_DoesNotDuplicateRules()
    {
        var services = new ServiceCollection();
        AddSources(services);
        services.AddMigrationSafety(o => o.FailOn = MigrationRiskLevel.Warning);
        services.AddMigrationSafety();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Equal(DefaultRules.All().Count, provider.GetServices<IMigrationSafetyRule>().Count());
    }

    [Fact]
    public void AddMigrationSafety_AppliesOptions()
    {
        using ServiceProvider provider = BuildProvider(o => o.FailOn = MigrationRiskLevel.Warning);

        MigrationSafetyOptions options = provider.GetRequiredService<IOptions<MigrationSafetyOptions>>().Value;

        Assert.Equal(MigrationRiskLevel.Warning, options.FailOn);
    }

    [Fact]
    public void AddMigrationSafetyRule_AddsExactlyOneRule()
    {
        var services = new ServiceCollection();
        AddSources(services);
        services.AddMigrationSafety();
        services.AddMigrationSafetyRule<CustomMigrationSafetyRule>();

        using ServiceProvider provider = services.BuildServiceProvider();
        List<IMigrationSafetyRule> rules = provider.GetServices<IMigrationSafetyRule>().ToList();

        Assert.Equal(DefaultRules.All().Count + 1, rules.Count);
        Assert.Single(rules.OfType<CustomMigrationSafetyRule>());
    }

    [Fact]
    public void AddMigrationSafetyRule_NullServices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddMigrationSafetyRule<CustomMigrationSafetyRule>());
    }

    [Fact]
    public void AddMigrationReportWriter_CalledTwice_RegistersOneWriter()
    {
        var services = new ServiceCollection();
        services.AddMigrationReportWriter<JsonReportWriter>();
        services.AddMigrationReportWriter<JsonReportWriter>();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Single(provider.GetServices<IMigrationReportWriter>());
    }

    [Fact]
    public void AddMigrationReportWriter_NullServices_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => ((IServiceCollection)null!).AddMigrationReportWriter<JsonReportWriter>());
    }

    private static ServiceProvider BuildProvider(Action<MigrationSafetyOptions>? configure = null)
    {
        var services = new ServiceCollection();
        AddSources(services);
        services.AddMigrationSafety(configure);

        return services.BuildServiceProvider();
    }

    private static void AddSources(IServiceCollection services)
    {
        var source = new InMemoryMigrationOperationSource(Array.Empty<PendingMigration>());
        services.AddSingleton<IMigrationOperationSource>(source);
        services.AddSingleton<IMigrationScriptGenerator>(source);
    }
}

public sealed class CustomMigrationSafetyRule : IMigrationSafetyRule
{
    public string Id => "CustomTest";

    public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
    {
        yield break;
    }
}
