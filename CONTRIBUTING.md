# Contributing

## Build and test

```bash
dotnet build
dotnet test
```

The build treats warnings as errors and enforces `.editorconfig` rules. Fix them, do not suppress them.

## Adding a rule

1. Implement `IMigrationSafetyRule` in `src/dotnet-db-migrations-ci/Rules/`.
2. Pick a stable, descriptive `Id` (e.g. `DropColumn`). It is public contract.
3. Add tests covering: triggers on the target operation, stays silent on everything else.
4. Document the rule in README.

## Pull requests

- One logical change per PR, small diffs preferred
- Commit messages: Conventional Commits (`feat:`, `fix:`, `test:`, `docs:`, `chore:`)
- Public API changes require XML docs and a README update
- CI must be green (`dotnet build` + `dotnet test`)
