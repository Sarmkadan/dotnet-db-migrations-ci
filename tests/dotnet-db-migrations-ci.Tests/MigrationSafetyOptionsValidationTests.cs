using DotnetDbMigrationsCi.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationSafetyOptionsValidationTests
{
    [Fact]
    public void Validate_DefaultOptions_ReturnsNoProblems()
    {
        var options = new MigrationSafetyOptions();

        Assert.Empty(options.Validate());
    }

    [Fact]
    public void Validate_FailOnNotDefined_ReportsProblem()
    {
        var options = new MigrationSafetyOptions { FailOn = (MigrationRiskLevel)7 };

        IReadOnlyList<string> problems = options.Validate();

        Assert.Contains(problems, problem => problem.Contains("FailOn", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_FromEqualsTo_ReportsEmptyRange()
    {
        var options = new MigrationSafetyOptions { FromMigration = "001_Init", ToMigration = "001_Init" };

        IReadOnlyList<string> problems = options.Validate();

        Assert.Single(problems);
        Assert.Contains("empty", problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_ScriptPathEqualsReportPath_ReportsOverwrite()
    {
        var options = new MigrationSafetyOptions
        {
            OutputScriptPath = "out/result.sql",
            OutputReportPath = "out/result.sql",
        };

        IReadOnlyList<string> problems = options.Validate();

        Assert.Single(problems);
        Assert.Contains("overwrite", problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_ScriptPathEqualsReportPathWithDifferentSpelling_ReportsOverwrite()
    {
        var options = new MigrationSafetyOptions
        {
            OutputScriptPath = "out/result.sql",
            OutputReportPath = "out/../out/result.sql",
        };

        Assert.Contains(options.Validate(), problem => problem.Contains("overwrite", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_WhitespaceToMigration_ReportsProblem()
    {
        var options = new MigrationSafetyOptions { ToMigration = "   " };

        IReadOnlyList<string> problems = options.Validate();

        Assert.Single(problems);
        Assert.Contains("ToMigration", problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_WhitespaceFromMigration_ReportsProblem()
    {
        var options = new MigrationSafetyOptions { FromMigration = "\t" };

        Assert.Contains(options.Validate(), problem => problem.Contains("FromMigration", StringComparison.Ordinal));
    }

    [Fact]
    public void Validate_InvalidPathCharacters_ReportsProblem()
    {
        string invalidPath = "out" + Path.GetInvalidPathChars()[0] + "x.sql";
        var options = new MigrationSafetyOptions { OutputScriptPath = invalidPath };

        IReadOnlyList<string> problems = options.Validate();

        Assert.Single(problems);
        Assert.Contains("OutputScriptPath", problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_WhitespaceSuppressedRule_ReportsProblem()
    {
        var options = new MigrationSafetyOptions();
        options.SuppressedRules.Add(" ");

        IReadOnlyList<string> problems = options.Validate();

        Assert.Single(problems);
        Assert.Contains("SuppressedRules", problems[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_MultipleProblems_ReportsAll()
    {
        var options = new MigrationSafetyOptions
        {
            FailOn = (MigrationRiskLevel)7,
            FromMigration = "001_Init",
            ToMigration = "001_Init",
            OutputReportPath = "  ",
        };

        IReadOnlyList<string> problems = options.Validate();

        Assert.True(problems.Count >= 2, $"Expected at least 2 problems, got {problems.Count}.");
    }

    [Fact]
    public void EnsureValid_DefaultOptions_DoesNotThrow()
    {
        var options = new MigrationSafetyOptions();

        options.EnsureValid();
    }

    [Fact]
    public void EnsureValid_MultipleProblems_ThrowsWithAllMessagesJoined()
    {
        var options = new MigrationSafetyOptions
        {
            FromMigration = "001_Init",
            ToMigration = "001_Init",
            OutputScriptPath = "same.sql",
            OutputReportPath = "same.sql",
        };
        IReadOnlyList<string> problems = options.Validate();

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(options.EnsureValid);

        Assert.Equal(string.Join("; ", problems), ex.Message);
        Assert.Equal(2, problems.Count);
    }

    [Fact]
    public void Validator_DefaultOptions_Succeeds()
    {
        var validator = new MigrationSafetyOptionsValidator();

        ValidateOptionsResult result = validator.Validate(null, new MigrationSafetyOptions());

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Validator_InvalidOptions_FailsWithProblems()
    {
        var validator = new MigrationSafetyOptionsValidator();
        var options = new MigrationSafetyOptions { FromMigration = "001_Init", ToMigration = "001_Init" };

        ValidateOptionsResult result = validator.Validate(null, options);

        Assert.True(result.Failed);
        Assert.Equal(options.Validate(), result.Failures);
    }

    [Fact]
    public void Container_InvalidOptions_OptionsValueThrowsValidationException()
    {
        var services = new ServiceCollection();
        services.AddMigrationSafety(o => o.ToMigration = "   ");
        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<MigrationSafetyOptions>>().Value);
    }

    [Fact]
    public void Constructor_InvalidOptions_Throws()
    {
        var options = new MigrationSafetyOptions { FromMigration = "001_Init", ToMigration = "001_Init" };

        Assert.Throws<InvalidOperationException>(() => new MigrationDryRunner(options, Array.Empty<IMigrationSafetyRule>()));
    }
}
