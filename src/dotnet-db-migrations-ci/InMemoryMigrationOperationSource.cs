namespace DotnetDbMigrationsCi;

/// <summary>
/// <see cref="IMigrationOperationSource"/> and <see cref="IMigrationScriptGenerator"/> over a fixed, in-memory list of migrations.
/// Useful for tests and for callers that already hold the operations.
/// </summary>
public sealed class InMemoryMigrationOperationSource : IMigrationOperationSource, IMigrationScriptGenerator
{
    private readonly List<PendingMigration> _migrations;
    private readonly Func<PendingMigration, string> _sqlRenderer;

    /// <summary>
    /// Creates a source.
    /// </summary>
    /// <param name="migrations">Migrations in application order. Ids must be unique.</param>
    /// <param name="sqlRenderer">
    /// Renders one migration to SQL for <see cref="GenerateAsync"/>. Defaults to a comment-only rendering
    /// with one line per operation type name.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="migrations"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Two migrations share the same <see cref="PendingMigration.Id"/>.</exception>
    public InMemoryMigrationOperationSource(IEnumerable<PendingMigration> migrations, Func<PendingMigration, string>? sqlRenderer = null)
    {
        _migrations = (migrations ?? throw new ArgumentNullException(nameof(migrations))).ToList();

        if (_migrations.Select(m => m.Id).Distinct(StringComparer.Ordinal).Count() != _migrations.Count)
        {
            throw new ArgumentException("Migration ids must be unique.", nameof(migrations));
        }

        _sqlRenderer = sqlRenderer ?? RenderDefault;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PendingMigration>> GetPendingAsync(string? fromMigration, string? toMigration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var start = fromMigration is null ? 0 : IndexOf(fromMigration, nameof(fromMigration)) + 1;
        var end = toMigration is null ? _migrations.Count : IndexOf(toMigration, nameof(toMigration)) + 1;

        IReadOnlyList<PendingMigration> result = end > start
            ? _migrations.GetRange(start, end - start)
            : Array.Empty<PendingMigration>();

        return Task.FromResult(result);
    }

    /// <inheritdoc />
    public async Task<string> GenerateAsync(string? fromMigration, string? toMigration, bool idempotent, CancellationToken cancellationToken = default)
    {
        var migrations = await GetPendingAsync(fromMigration, toMigration, cancellationToken).ConfigureAwait(false);

        var lines = new List<string>();
        if (idempotent)
        {
            lines.Add("-- idempotent");
        }

        lines.AddRange(migrations.Select(_sqlRenderer));

        return string.Join("\n", lines);
    }

    private int IndexOf(string id, string paramName)
    {
        var index = _migrations.FindIndex(m => string.Equals(m.Id, id, StringComparison.Ordinal));
        if (index < 0)
        {
            throw new ArgumentException($"Migration '{id}' was not found.", paramName);
        }

        return index;
    }

    private static string RenderDefault(PendingMigration migration)
    {
        var lines = new List<string> { $"-- Migration: {migration.Id}" };
        lines.AddRange(migration.Operations.Select(operation => $"-- {operation.GetType().Name}"));

        return string.Join("\n", lines);
    }
}
