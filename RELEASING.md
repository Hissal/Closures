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

Any `feat`, `fix`, `perf`, `revert`, `refactor`, `docs` or `build` commit
since the last release opens or updates the release PR. `feat` bumps the
minor version, a `!` or a `BREAKING CHANGE:` footer bumps the major version,
and the rest bump the patch version. `test`, `ci`, `chore` and `style`
commits never cause a release and are left out of the notes. That includes
Dependabot's PRs, titled `chore: Bump ...` for NuGet (every NuGet
dependency here is test, benchmark or build-time only) and
`ci(deps): bump ...` for GitHub Actions. The settings live in
[`release-please-config.json`](release-please-config.json).

Publishing uses NuGet trusted publishing: the workflow trades a GitHub OIDC
token for an API key that lives one hour, so no API key is stored in the repo.

## Each release

1. Merge PRs with Conventional Commit titles as usual.
2. release-please keeps the release PR up to date with the next version and
   its notes. Review the PR body.
3. On the release PR, select **Approve workflows to run** in the merge box
   and wait for the checks to pass (see
   [Checks on the release PR](#checks-on-the-release-pr)).
4. Merge the release PR. In the Actions tab, watch the **Release** run tag
   the release, create the GitHub release and publish to nuget.org.

If the build or publish fails, fix the cause and use **Re-run failed jobs**
on that run, not **Re-run all jobs**. Re-running the release-please job finds
the release PR already labelled `autorelease: tagged`, so it creates no
release. The build and publish jobs are then skipped, and the run turns green
with nothing published. The push uses `--skip-duplicate`, so packages already
on nuget.org are skipped on a rerun.

### Compatibility baseline

`dotnet pack` compares the package with the release named by
`PackageValidationBaselineVersion` in
[`src/Closures/Closures.csproj`](src/Closures/Closures.csproj), and fails with
a `CPxxxx` error on a source or binary break, such as a removed or renamed
public or protected member. CI packs on every run, and so does the release.

After each release is published on nuget.org, raise the baseline to that
version in a `ci:` or `chore:` PR. release-please leaves it alone on purpose:
during the release build, the new version is not on nuget.org yet. If
`src/Closures/CompatibilitySuppressions.xml` exists, delete it in the same PR,
because pack also fails on suppressions that no longer apply.

For a deliberate break in a major version, run this in the PR that makes the
break, and commit the `src/Closures/CompatibilitySuppressions.xml` it writes:

```sh
dotnet pack src/Closures/Closures.csproj -c Release -p:ApiCompatGenerateSuppressionFile=true
```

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

### Checks on the release PR

release-please opens and updates the release PR with `GITHUB_TOKEN`. GitHub
creates the CI and **PR title** runs for it, but holds them with the status
`action_required` until someone with write access selects
**Approve workflows to run**. The `main` ruleset requires both checks, with
no bypass, so the release PR can't merge before then. Each new commit that
release-please pushes to the PR needs approval again.

The ruleset also requires the branch to be up to date with `master`. If the
PR is behind, update it before merging.

To run the checks without approval, pass a GitHub App token or a personal
access token to release-please through its `token` input.

## References

- [release-please](https://github.com/googleapis/release-please) and its
  [manifest configuration](https://github.com/googleapis/release-please/blob/main/docs/manifest-releaser.md)
- [release-please-action](https://github.com/googleapis/release-please-action)
- [Trusted Publishing on nuget.org](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [NuGet/login action](https://github.com/NuGet/login)
- [Symbol packages (.snupkg)](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg)
