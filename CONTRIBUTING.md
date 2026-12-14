# Contributing

## Commit messages and PR titles

PRs are squash-merged, and the squash commit takes the PR title with an
empty body. The release notes are generated from those titles (see
[RELEASING.md](RELEASING.md)), so every PR title, and every commit, follows
[Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):

```text
type(scope): description
```

- `type` is one of `feat`, `fix`, `perf`, `refactor`, `docs`, `test`,
  `build`, `ci`, `chore`, `revert` or `style`.
- `(scope)` is optional and names the area, such as `(closures)` or
  `(tests)`.
- The description is lowercase and imperative, with no trailing period.
- The whole title is at most 72 characters.
- A `!` after the type or scope marks a breaking change.
- Wrap commit bodies at 72 characters.

The **PR title** check fails a PR whose title breaks these rules.

Examples:

```text
feat(closures): add ref-returning closure funcs
fix: keep context changes made inside MutatingClosure.Invoke
perf: avoid boxing in ClosureAction.Invoke
docs: document Unity installation
ci: add NuGet release workflow with trusted publishing
feat!: drop the netstandard2.0 target
```

Release notes group the titles by type: breaking changes, features, bug
fixes and performance come first.

## Branch names

Name branches `type/kebab-description` with the same types, such as
`feat/ref-closures` or `ci/nuget-release-workflow`.
