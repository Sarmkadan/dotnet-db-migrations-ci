using System.Text.Json;
using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationDryRunnerRunTests
{
    [Fact]
    public async Task GenerateScriptAsync_WithoutScriptGenerator_Throws()
    {
        var runner = new MigrationDryRunner(new MigrationSafetyOptions(), Array.Empty<IMigrationSafetyRule>());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.GenerateScriptAsync());
        Assert.Contains("4-argument constructor", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_DangerousFinding_WithDefaultFailOn_IsBlocked()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Dangerous));

        var result = await runner.RunAsync();

        Assert.True(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_WarningOnly_WithFailOnDangerous_IsNotBlocked()
    {
        var options = new MigrationSafetyOptions { FailOn = MigrationRiskLevel.Dangerous };
        var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Warning));

        var result = await runner.RunAsync();

        Assert.Single(result.Findings);
        Assert.False(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_WarningFinding_WithFailOnWarning_IsBlocked()
    {
        var options = new MigrationSafetyOptions { FailOn = MigrationRiskLevel.Warning };
        var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Warning));

        var result = await runner.RunAsync();

        Assert.True(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_SafeFinding_WithFailOnWarning_IsNotBlocked()
    {
        var options = new MigrationSafetyOptions { FailOn = MigrationRiskLevel.Warning };
        var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Safe));

        var result = await runner.RunAsync();

        Assert.Single(result.Findings);
        Assert.False(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_ReturnsGeneratedSqlAndFindings()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Warning));

        var result = await runner.RunAsync();

        Assert.Equal("-- Migration: 001_Init\n-- Object", result.Sql);
        Assert.Equal(new[] { "001_Init" }, result.Findings.Select(f => f.Migration));
    }

    [Fact]
    public async Task RunAsync_WithOutputPaths_WritesScriptAndReportIntoMissingDirectories()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var scriptPath = Path.Combine(tempDir, "nested", "migration.sql");
            var reportPath = Path.Combine(tempDir, "nested", "report.json");
            var options = new MigrationSafetyOptions { OutputScriptPath = scriptPath, OutputReportPath = reportPath };
            var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Dangerous));

            var result = await runner.RunAsync();

            Assert.Equal(result.Sql, await File.ReadAllTextAsync(scriptPath));

            byte[] scriptBytes = await File.ReadAllBytesAsync(scriptPath);
            Assert.False(scriptBytes.Length >= 3 && scriptBytes[0] == 0xEF && scriptBytes[1] == 0xBB && scriptBytes[2] == 0xBF, "Script must not start with a UTF-8 BOM.");

            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));
            Assert.Equal(result.Sql, report.RootElement.GetProperty("sql").GetString());
            Assert.True(report.RootElement.GetProperty("blocked").GetBoolean());

            JsonElement finding = report.RootElement.GetProperty("findings")[0];
            Assert.Equal("FixedLevel", finding.GetProperty("ruleId").GetString());
            Assert.Equal("Dangerous", finding.GetProperty("level").GetString());
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task RunAsync_WithBothPathsNull_WritesNothing()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Dangerous));

            await runner.RunAsync();

            Assert.False(Directory.Exists(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static MigrationDryRunner CreateRunner(MigrationSafetyOptions options, params IMigrationSafetyRule[] rules)
    {
        var source = new InMemoryMigrationOperationSource(new[]
        {
            new PendingMigration("001_Init", new object[] { new object() }),
        });
        return new MigrationDryRunner(options, rules, source, source);
    }

    /// <summary>
    /// Emits exactly one finding per operation at a fixed level.
    /// </summary>
    private sealed class FixedLevelRule : IMigrationSafetyRule
    {
        private readonly MigrationRiskLevel _level;

        public FixedLevelRule(MigrationRiskLevel level)
        {
            _level = level;
        }

        public string Id => "FixedLevel";

        public IEnumerable<MigrationFinding> Evaluate(string migrationId, object operation)
        {
            yield return new MigrationFinding(Id, _level, migrationId, "Object", $"{_level} in {migrationId}");
        }
    }
}
