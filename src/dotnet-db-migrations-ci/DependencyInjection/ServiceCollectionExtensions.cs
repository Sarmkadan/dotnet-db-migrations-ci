using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DotnetDbMigrationsCi.DependencyInjection;

/// <summary>
/// Registers the migration dry-run pipeline with the Microsoft dependency injection container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="MigrationSafetyOptions"/>, every rule from <see cref="DefaultRules.All"/>, and <see cref="IMigrationDryRunner"/>.
    /// The caller must also register an <see cref="IMigrationOperationSource"/> and an <see cref="IMigrationScriptGenerator"/>,
    /// for example <see cref="InMemoryMigrationOperationSource"/> registered as both.
    /// Calling this method more than once does not duplicate rules.
    /// </summary>
    /// <param name="services">The service collection to add to.</param>
    /// <param name="configure">Optional configuration of <see cref="MigrationSafetyOptions"/>.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddMigrationSafety(this IServiceCollection services, Action<MigrationSafetyOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        OptionsBuilder<MigrationSafetyOptions> optionsBuilder = services.AddOptions<MigrationSafetyOptions>();
        if (configure is not null)
        {
            optionsBuilder.Configure(configure);
        }

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<MigrationSafetyOptions>, MigrationSafetyOptionsValidator>());
        optionsBuilder.ValidateOnStart();

        foreach (IMigrationSafetyRule rule in DefaultRules.All())
        {
            services.TryAddEnumerable(ServiceDescriptor.Singleton(typeof(IMigrationSafetyRule), rule.GetType()));
        }

        services.TryAddScoped<IMigrationDryRunner>(serviceProvider => new MigrationDryRunner(
            serviceProvider.GetRequiredService<IOptions<MigrationSafetyOptions>>().Value,
            serviceProvider.GetServices<IMigrationSafetyRule>(),
            serviceProvider.GetRequiredService<IMigrationOperationSource>(),
            serviceProvider.GetRequiredService<IMigrationScriptGenerator>()));

        return services;
    }

    /// <summary>
    /// Adds a custom <see cref="IMigrationSafetyRule"/> to the rules run by <see cref="IMigrationDryRunner"/>.
    /// The rule is registered as a singleton, and adding the same rule type twice has no effect.
    /// </summary>
    /// <typeparam name="TRule">Rule type. Must be constructible by the container and have a unique <see cref="IMigrationSafetyRule.Id"/>.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddMigrationSafetyRule<TRule>(this IServiceCollection services)
        where TRule : class, IMigrationSafetyRule
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IMigrationSafetyRule, TRule>());

        return services;
    }

    /// <summary>
    /// Adds an <see cref="IMigrationReportWriter"/> to the registered writers. The writer is registered as a singleton,
    /// and adding the same writer type twice has no effect.
    /// </summary>
    /// <typeparam name="TWriter">Writer type. Must be constructible by the container.</typeparam>
    /// <param name="services">The service collection to add to.</param>
    /// <returns>The same service collection, so calls can be chained.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddMigrationReportWriter<TWriter>(this IServiceCollection services)
        where TWriter : class, IMigrationReportWriter
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IMigrationReportWriter, TWriter>());

        return services;
    }
}
