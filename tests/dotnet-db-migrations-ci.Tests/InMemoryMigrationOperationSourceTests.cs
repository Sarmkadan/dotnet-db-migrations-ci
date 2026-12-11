using DotnetDbMigrationsCi;

namespace DotnetDbMigrationsCi.Tests;

public class InMemoryMigrationOperationSourceTests
{
    private static readonly string[] Ids = { "001_Init", "002_Users", "003_Orders", "004_Indexes" };

    private static InMemoryMigrationOperationSource CreateSource(Func<PendingMigration, string>? renderer = null)
    {
        var migrations = Ids.Select(id => new PendingMigration(id, new object[] { new DropColumnOperationStub() }));
        return new InMemoryMigrationOperationSource(migrations, renderer);
    }

    private static async Task<IReadOnlyList<string>> PendingIdsAsync(InMemoryMigrationOperationSource source, string? from, string? to)
    {
        var pending = await source.GetPendingAsync(from, to);
        return pending.Select(m => m.Id).ToList();
    }

    [Fact]
    public async Task GetPending_NullNull_ReturnsAllInOrder()
    {
        Assert.Equal(Ids, await PendingIdsAsync(CreateSource(), null, null));
    }

    [Fact]
    public async Task GetPending_FromIsExclusive()
    {
        Assert.Equal(new[] { "003_Orders", "004_Indexes" }, await PendingIdsAsync(CreateSource(), "002_Users", null));
    }

    [Fact]
    public async Task GetPending_ToIsInclusive()
    {
        Assert.Equal(new[] { "001_Init", "002_Users" }, await PendingIdsAsync(CreateSource(), null, "002_Users"));
    }

    [Fact]
    public async Task GetPending_FromAndTo_ReturnsOpenLowerClosedUpperRange()
    {
        Assert.Equal(new[] { "002_Users", "003_Orders" }, await PendingIdsAsync(CreateSource(), "001_Init", "003_Orders"));
    }

    [Fact]
    public async Task GetPending_FromEqualsTo_ReturnsEmpty()
    {
        Assert.Empty(await PendingIdsAsync(CreateSource(), "002_Users", "002_Users"));
    }

    [Fact]
    public async Task GetPending_ToBeforeFrom_Throws()
    {
        var source = CreateSource();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => source.GetPendingAsync("003_Orders", "001_Init"));
        Assert.Equal("toMigration", ex.ParamName);
        Assert.Contains("'001_Init' precedes FromMigration '003_Orders'", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetPending_UnknownFrom_Throws()
    {
        var source = CreateSource();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => source.GetPendingAsync("999_Missing", null));
        Assert.Equal("fromMigration", ex.ParamName);
    }

    [Fact]
    public async Task GetPending_UnknownTo_Throws()
    {
        var source = CreateSource();
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => source.GetPendingAsync(null, "999_Missing"));
        Assert.Equal("toMigration", ex.ParamName);
    }

    [Fact]
    public void Constructor_DuplicateIds_Throws()
    {
        var migrations = new[]
        {
            new PendingMigration("001_Init", Array.Empty<object>()),
            new PendingMigration("001_Init", Array.Empty<object>()),
        };

        Assert.Throws<ArgumentException>(() => new InMemoryMigrationOperationSource(migrations));
    }

    [Fact]
    public void Constructor_NullElement_Throws()
    {
        var migrations = new[]
        {
            new PendingMigration("001_Init", Array.Empty<object>()),
            null!,
        };

        var ex = Assert.Throws<ArgumentException>(() => new InMemoryMigrationOperationSource(migrations));
        Assert.Equal("migrations", ex.ParamName);
        Assert.Contains("index 1", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_BlankId_Throws(string? id)
    {
        var migrations = new[] { new PendingMigration(id!, Array.Empty<object>()) };

        var ex = Assert.Throws<ArgumentException>(() => new InMemoryMigrationOperationSource(migrations));
        Assert.Equal("migrations", ex.ParamName);
        Assert.Contains("index 0", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_NullOperations_Throws()
    {
        var migrations = new[] { new PendingMigration("001_Init", null!) };

        var ex = Assert.Throws<ArgumentException>(() => new InMemoryMigrationOperationSource(migrations));
        Assert.Equal("migrations", ex.ParamName);
        Assert.Contains("'001_Init' at index 0", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Constructor_SourceListMutatedAfterwards_DoesNotAffectSource()
    {
        var migrations = new List<PendingMigration> { new("001_Init", Array.Empty<object>()) };
        var source = new InMemoryMigrationOperationSource(migrations);

        migrations.Add(new PendingMigration("002_Users", Array.Empty<object>()));
        migrations.Clear();

        Assert.Equal(new[] { "001_Init" }, await PendingIdsAsync(source, null, null));
    }

    [Fact]
    public async Task GenerateAsync_DefaultRenderer_WritesMigrationAndOperationLines()
    {
        var source = new InMemoryMigrationOperationSource(new[]
        {
            new PendingMigration("001_Init", new object[] { new DropColumnOperationStub(), new DropColumnOperationStub() }),
        });

        var script = await source.GenerateAsync(null, null, idempotent: false);

        Assert.Equal("-- Migration: 001_Init\n-- DropColumnOperationStub\n-- DropColumnOperationStub", script);
    }

    [Fact]
    public async Task GenerateAsync_Idempotent_PrependsMarker()
    {
        var script = await CreateSource().GenerateAsync("001_Init", "002_Users", idempotent: true);

        Assert.StartsWith("-- idempotent\n-- Migration: 002_Users", script, StringComparison.Ordinal);
        Assert.DoesNotContain("001_Init", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerateAsync_CustomRenderer_IsUsedPerMigration()
    {
        var source = CreateSource(m => $"-- custom {m.Id}");

        var script = await source.GenerateAsync(null, "002_Users", idempotent: false);

        Assert.Equal("-- custom 001_Init\n-- custom 002_Users", script);
    }

    private sealed class DropColumnOperationStub
    {
    }
}
