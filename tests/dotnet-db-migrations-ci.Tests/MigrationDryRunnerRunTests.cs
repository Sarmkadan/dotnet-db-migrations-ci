using System.Text.Json;
using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class MigrationDryRunnerRunTests
{
    private const string Marker = "-- RENDERED";

    [Fact]
    public async Task GenerateScriptAsync_WithoutScriptGenerator_Throws()
    {
        var runner = new MigrationDryRunner(new MigrationSafetyOptions(), Array.Empty<IMigrationSafetyRule>());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.GenerateScriptAsync());
        Assert.Contains("4-argument constructor", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WithoutScriptGenerator_Throws()
    {
        var runner = new MigrationDryRunner(new MigrationSafetyOptions(), new[] { new FixedLevelRule(MigrationRiskLevel.Dangerous) });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => runner.RunAsync());
        Assert.Contains("4-argument constructor", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MigrationRiskLevel.Dangerous, MigrationRiskLevel.Dangerous, true)]
    [InlineData(MigrationRiskLevel.Dangerous, MigrationRiskLevel.Warning, false)]
    [InlineData(MigrationRiskLevel.Dangerous, MigrationRiskLevel.Safe, false)]
    [InlineData(MigrationRiskLevel.Warning, MigrationRiskLevel.Dangerous, true)]
    [InlineData(MigrationRiskLevel.Warning, MigrationRiskLevel.Warning, true)]
    [InlineData(MigrationRiskLevel.Warning, MigrationRiskLevel.Safe, false)]
    [InlineData(MigrationRiskLevel.Safe, MigrationRiskLevel.Dangerous, true)]
    [InlineData(MigrationRiskLevel.Safe, MigrationRiskLevel.Warning, true)]
    [InlineData(MigrationRiskLevel.Safe, MigrationRiskLevel.Safe, true)]
    public async Task RunAsync_FindingAgainstFailOn_BlockedMatrix(MigrationRiskLevel failOn, MigrationRiskLevel findingLevel, bool expectedBlocked)
    {
        var options = new MigrationSafetyOptions { FailOn = failOn };
        var runner = CreateRunner(options, new FixedLevelRule(findingLevel));

        var result = await runner.RunAsync();

        Assert.Single(result.Findings);
        Assert.Equal(expectedBlocked, result.Blocked);
    }

    [Theory]
    [InlineData(MigrationRiskLevel.Safe)]
    [InlineData(MigrationRiskLevel.Warning)]
    [InlineData(MigrationRiskLevel.Dangerous)]
    public async Task RunAsync_NoFindings_IsNeverBlocked(MigrationRiskLevel failOn)
    {
        var options = new MigrationSafetyOptions { FailOn = failOn };
        var runner = CreateRunner(options);

        var result = await runner.RunAsync();

        Assert.Empty(result.Findings);
        Assert.False(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_ReturnsGeneratedSqlAndFindings()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Warning));

        var result = await runner.RunAsync();

        Assert.Equal($"{Marker} 001_Init", result.Sql);
        Assert.Equal(new[] { "001_Init" }, result.Findings.Select(f => f.Migration));
    }

    [Fact]
    public async Task RunAsync_Sql_EqualsGenerateScriptAsync_AndContainsRendererMarker()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Safe));

        string generated = await runner.GenerateScriptAsync();
        var result = await runner.RunAsync();

        Assert.Equal(generated, result.Sql);
        Assert.Contains(Marker, result.Sql, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RunAsync_PassesIdempotentFlagToScriptGenerator(bool idempotent)
    {
        var generator = new RecordingScriptGenerator();
        var options = new MigrationSafetyOptions { Idempotent = idempotent };
        var runner = CreateRunnerWithGenerator(options, generator, new FixedLevelRule(MigrationRiskLevel.Safe));

        var result = await runner.RunAsync();

        Assert.Equal(new[] { idempotent }, generator.IdempotentFlags);
        Assert.Equal(RecordingScriptGenerator.Sql, result.Sql);
    }

    [Fact]
    public async Task RunAsync_Findings_MatchAnalyzeAsync()
    {
        var runner = CreateRunner(new MigrationSafetyOptions(), new FixedLevelRule(MigrationRiskLevel.Warning));

        var analyzed = await runner.AnalyzeAsync();
        var result = await runner.RunAsync();

        Assert.NotEmpty(result.Findings);
        Assert.Equal(analyzed, result.Findings);
    }

    [Fact]
    public async Task RunAsync_WithOutputScriptPath_CreatesMissingDirectoryAndWritesSql()
    {
        string tempRoot = CreateTempRoot();
        try
        {
            string scriptPath = Path.Combine(tempRoot, "out", "migration.sql");
            var options = new MigrationSafetyOptions { OutputScriptPath = scriptPath };
            var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Safe));

            var result = await runner.RunAsync();

            Assert.True(File.Exists(scriptPath));
            Assert.Equal(result.Sql, await File.ReadAllTextAsync(scriptPath));
        }
        finally
        {
            DeleteTempRoot(tempRoot);
        }
    }

    [Theory]
    [InlineData(MigrationRiskLevel.Dangerous, true)]
    [InlineData(MigrationRiskLevel.Warning, false)]
    public async Task RunAsync_WithOutputReportPath_WritesBlockedFlagMatchingResult(MigrationRiskLevel findingLevel, bool expectedBlocked)
    {
        string tempRoot = CreateTempRoot();
        try
        {
            string reportPath = Path.Combine(tempRoot, "out", "report.json");
            var options = new MigrationSafetyOptions { OutputReportPath = reportPath };
            var runner = CreateRunner(options, new FixedLevelRule(findingLevel));

            var result = await runner.RunAsync();

            Assert.True(File.Exists(reportPath));
            using var report = JsonDocument.Parse(await File.ReadAllTextAsync(reportPath));
            Assert.Equal(result.Blocked, report.RootElement.GetProperty("blocked").GetBoolean());
            Assert.Equal(expectedBlocked, report.RootElement.GetProperty("blocked").GetBoolean());
        }
        finally
        {
            DeleteTempRoot(tempRoot);
        }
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

    [Fact]
    public async Task RunAsync_OptionsMutatedAfterConstruction_UsesSnapshot()
    {
        var options = new MigrationSafetyOptions { FailOn = MigrationRiskLevel.Dangerous };
        var runner = CreateRunner(options, new FixedLevelRule(MigrationRiskLevel.Warning));

        options.FailOn = MigrationRiskLevel.Safe;
        var result = await runner.RunAsync();

        Assert.Single(result.Findings);
        Assert.False(result.Blocked);
    }

    [Fact]
    public async Task RunAsync_TokenIsForwardedToSourceAndGenerator()
    {
        var collaborator = new TokenRecordingCollaborator();
        var runner = new MigrationDryRunner(
            new MigrationSafetyOptions(),
            new[] { new FixedLevelRule(MigrationRiskLevel.Safe) },
            collaborator,
            collaborator);
        using var cts = new CancellationTokenSource();

        await runner.RunAsync(cts.Token);

        Assert.Equal(cts.Token, collaborator.SourceToken);
        Assert.Equal(cts.Token, collaborator.GeneratorToken);
    }

    [Fact]
    public async Task RunAsync_CancelledAfterScriptGeneration_ThrowsAndWritesNoFiles()
    {
        string tempRoot = CreateTempRoot();
        try
        {
            string outDir = Path.Combine(tempRoot, "out");
            var options = new MigrationSafetyOptions
            {
                OutputScriptPath = Path.Combine(outDir, "migration.sql"),
                OutputReportPath = Path.Combine(outDir, "report.json"),
            };
            using var cts = new CancellationTokenSource();
            var runner = CreateRunnerWithGenerator(options, new CancelingScriptGenerator(cts), new FixedLevelRule(MigrationRiskLevel.Safe));

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(cts.Token));

            Assert.False(File.Exists(options.OutputScriptPath));
            Assert.False(File.Exists(options.OutputReportPath));
            Assert.False(Directory.Exists(outDir));
        }
        finally
        {
            DeleteTempRoot(tempRoot);
        }
    }

    private static MigrationDryRunner CreateRunner(MigrationSafetyOptions options, params IMigrationSafetyRule[] rules)
    {
        var source = CreateSource();
        return new MigrationDryRunner(options, rules, source, source);
    }

    private static MigrationDryRunner CreateRunnerWithGenerator(
        MigrationSafetyOptions options,
        IMigrationScriptGenerator generator,
        params IMigrationSafetyRule[] rules)
    {
        return new MigrationDryRunner(options, rules, CreateSource(), generator);
    }

    private static InMemoryMigrationOperationSource CreateSource()
    {
        return new InMemoryMigrationOperationSource(
            new[] { new PendingMigration("001_Init", new object[] { new object() }) },
            migration => $"{Marker} {migration.Id}");
    }

    private static string CreateTempRoot()
    {
        return Path.Combine(Path.GetTempPath(), "ddmci-" + Guid.NewGuid());
    }

    private static void DeleteTempRoot(string tempRoot)
    {
        if (Directory.Exists(tempRoot))
        {
            Directory.Delete(tempRoot, recursive: true);
        }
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

    /// <summary>
    /// Records the <c>idempotent</c> flag of every <see cref="GenerateAsync"/> call and returns a fixed script.
    /// </summary>
    private sealed class RecordingScriptGenerator : IMigrationScriptGenerator
    {
        public const string Sql = "-- from generator";

        public List<bool> IdempotentFlags { get; } = new();

        public Task<string> GenerateAsync(string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default)
        {
            IdempotentFlags.Add(idempotent);
            return Task.FromResult(Sql);
        }
    }

    /// <summary>
    /// Serves one migration and records the cancellation token each collaborator method received.
    /// </summary>
    private sealed class TokenRecordingCollaborator : IMigrationOperationSource, IMigrationScriptGenerator
    {
        public CancellationToken SourceToken { get; private set; }

        public CancellationToken GeneratorToken { get; private set; }

        public Task<IReadOnlyList<PendingMigration>> GetPendingAsync(string? fromMigration, string? toMigration, CancellationToken cancellationToken = default)
        {
            SourceToken = cancellationToken;
            IReadOnlyList<PendingMigration> migrations = new[] { new PendingMigration("001_Init", new object[] { new object() }) };
            return Task.FromResult(migrations);
        }

        public Task<string> GenerateAsync(string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default)
        {
            GeneratorToken = cancellationToken;
            return Task.FromResult(RecordingScriptGenerator.Sql);
        }
    }

    /// <summary>
    /// Cancels the given source after producing its script, so cancellation lands between generation and analysis.
    /// </summary>
    private sealed class CancelingScriptGenerator : IMigrationScriptGenerator
    {
        private readonly CancellationTokenSource _cts;

        public CancelingScriptGenerator(CancellationTokenSource cts)
        {
            _cts = cts;
        }

        public Task<string> GenerateAsync(string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default)
        {
            _cts.Cancel();
            return Task.FromResult(RecordingScriptGenerator.Sql);
        }
    }
}
