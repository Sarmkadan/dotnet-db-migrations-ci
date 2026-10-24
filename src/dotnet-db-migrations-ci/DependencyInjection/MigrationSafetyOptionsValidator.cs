using Microsoft.Extensions.Options;

namespace DotnetDbMigrationsCi.DependencyInjection;

/// <summary>
/// Validates <see cref="MigrationSafetyOptions"/> through <see cref="IOptions{TOptions}"/> using <see cref="MigrationSafetyOptions.Validate"/>.
/// </summary>
public sealed class MigrationSafetyOptionsValidator : IValidateOptions<MigrationSafetyOptions>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, MigrationSafetyOptions options)
    {
        IReadOnlyList<string> problems = options.Validate();

        return problems.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(problems);
    }
}
