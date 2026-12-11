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
    /// <exception cref="ArgumentException">
    /// A migration is <c>null</c>, has a null or blank <see cref="PendingMigration.Id"/> or null <see cref="PendingMigration.Operations"/>,
    /// or two migrations share the same <see cref="PendingMigration.Id"/>.
    /// </exception>
    public InMemoryMigrationOperationSource(IEnumerable<PendingMigration> migrations, Func<PendingMigration, string>? sqlRenderer = null)
    {
        _migrations = (migrations ?? throw new ArgumentNullException(nameof(migrations))).ToList();

        for (var i = 0; i < _migrations.Count; i++)
        {
            var migration = _migrations[i];
            if (migration is null)
            {
                throw new ArgumentException($"Migration at index {i} is null.", nameof(migrations));
            }

            if (string.IsNullOrWhiteSpace(migration.Id))
            {
                throw new ArgumentException($"Migration at index {i} has a null or blank id.", nameof(migrations));
            }

            if (migration.Operations is null)
            {
                throw new ArgumentException($"Migration '{migration.Id}' at index {i} has null operations.", nameof(migrations));
            }
        }

        if (_migrations.Select(m => m.Id).Distinct(StringComparer.Ordinal).Count() != _migrations.Count)
        {
            throw new ArgumentException("Migration ids must be unique.", nameof(migrations));
        }

        _sqlRenderer = sqlRenderer ?? RenderDefault;
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">
    /// <paramref name="toMigration"/> precedes <paramref name="fromMigration"/>, or an id is not found.
    /// Down migrations are not analysed, so a reversed range is rejected rather than returned empty.
    /// </exception>
    public Task<IReadOnlyList<PendingMigration>> GetPendingAsync(string? fromMigration, string? toMigration, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fromIndex = fromMigration is null ? -1 : IndexOf(fromMigration, nameof(fromMigration));
        var toIndex = toMigration is null ? _migrations.Count - 1 : IndexOf(toMigration, nameof(toMigration));

        if (fromMigration is not null && toMigration is not null && toIndex < fromIndex)
        {
            throw new ArgumentException(
                $"ToMigration '{toMigration}' precedes FromMigration '{fromMigration}'; down migrations are not analysed.",
                nameof(toMigration));
        }

        var start = fromIndex + 1;
        var end = toIndex + 1;

        IReadOnlyList<PendingMigration> result = _migrations.GetRange(start, end - start);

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
