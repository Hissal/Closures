# Releasing

Releases are cut by [release-please](https://github.com/googleapis/release-please)
from the Conventional Commit titles on `master` (see
[CONTRIBUTING.md](CONTRIBUTING.md)). Nobody edits the version by hand.

[`.github/workflows/release.yml`](.github/workflows/release.yml) runs on every
push to `master`:

1. release-please opens or updates a release PR titled like
   `chore: release 1.1.0`. The PR bumps `<Version>` in
   [`src/Closures/Closures.csproj`](src/Closures/Closures.csproj) and
   [`.release-please-manifest.json`](.release-please-manifest.json), and adds
   the release notes to `CHANGELOG.md`. Its body previews those notes.
2. When the release PR is merged, release-please tags the merge commit (for
   example `1.1.0`, no `v` prefix) and creates the GitHub release with the
   notes.
3. The same run then builds, tests and packs the package exactly as CI does.
   It checks that the package version matches the release, pushes the
   `.nupkg` and `.snupkg` to nuget.org and attaches both to the GitHub
   release.

A release PR appears only once `master` has a `feat`, `fix` or `deps` commit
since the last release; commits of other types join the next one. `feat`
bumps the minor version and `fix` bumps the patch version. A `!` or a
`BREAKING CHANGE:` footer bumps the major version. `test`, `ci`, `chore` and
`style` commits are left out of the notes. The settings live in
[`release-please-config.json`](release-please-config.json).

Publishing uses NuGet trusted publishing: the workflow trades a GitHub OIDC
token for an API key that lives one hour, so no API key is stored in the repo.

## One-time setup

1. On nuget.org, open your profile menu > **Trusted Publishing** and add a
   policy:
   - Repository owner: `Hissal`
   - Repository: `Closures`
   - Workflow file: `release.yml`
   - Environment: `nuget`
2. On GitHub, under **Settings > Secrets and variables > Actions >
   Variables**, add the repository variable `NUGET_USER` set to your nuget.org
   profile name (not your email address).
3. On GitHub, under **Settings > Actions > General**, enable **Allow GitHub
   Actions to create and approve pull requests**. Without it, release-please
   cannot open its release PR.
4. Optional: under **Settings > Environments > nuget**, add protection rules,
   such as a required reviewer before anything is published. The environment
   is created the first time the publish job runs, or you can create it
   beforehand.

## Each release

1. Merge PRs with Conventional Commit titles as usual.
2. release-please keeps the release PR up to date with the next version and
   its notes. Review the PR body.
3. Merge the release PR. In the Actions tab, watch the **Release** run tag
   the release, create the GitHub release and publish to nuget.org.

A failed publish can be rerun from the Actions tab: the push uses
`--skip-duplicate`, so packages already on nuget.org are skipped.

### Changing a merged commit's notes

To change how an already-merged PR appears in the next release notes, add an
override block to that PR's description. Its contents replace the squash
commit's message for release-please, and it can hold several Conventional
Commit messages:

```text
BEGIN_COMMIT_OVERRIDE
feat: add the thing this PR added
fix: describe the bug this PR fixed
END_COMMIT_OVERRIDE
```

The next release-please run picks it up.

### Known limitation

release-please opens the release PR with `GITHUB_TOKEN`, and GitHub starts
no workflows for events caused by that token. As a result, CI and the
**PR title** check don't run on the release PR. The PR only changes the
version and the changelog, and the release run builds and tests before it
publishes. To run the checks anyway, pass a GitHub App token or a personal
access token to release-please through its `token` input.

## References

- [release-please](https://github.com/googleapis/release-please) and its
  [manifest configuration](https://github.com/googleapis/release-please/blob/main/docs/manifest-releaser.md)
- [release-please-action](https://github.com/googleapis/release-please-action)
- [Trusted Publishing on nuget.org](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [NuGet/login action](https://github.com/NuGet/login)
- [Symbol packages (.snupkg)](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg)
