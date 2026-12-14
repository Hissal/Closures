# Releasing

Pushing a version tag such as `1.1.0` (no `v` prefix, like the existing
`1.0.0` tag) runs
[`.github/workflows/release.yml`](.github/workflows/release.yml). It builds,
tests and packs the library exactly as CI does, checks that the tag matches
the package version, pushes the `.nupkg` and `.snupkg` to nuget.org, and
creates a GitHub release with both files attached. A tag with a suffix, such
as `1.1.0-preview.1`, makes a prerelease.

The release notes come from the commit titles on `master`, grouped by type
with [git-cliff](https://git-cliff.org) and [`cliff.toml`](cliff.toml), so
every PR title must follow the convention in
[CONTRIBUTING.md](CONTRIBUTING.md). A stable release lists everything since
the previous stable release; a prerelease lists the changes since the tag
before it. Commits that predate the convention appear under "Other changes".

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
3. Optional: under **Settings > Environments > nuget**, add protection rules,
   such as a required reviewer or a rule that only release tags may deploy. The
   environment is created the first time the workflow runs, or you can create
   it beforehand.

## Each release

1. In a PR titled like `chore: release 1.1.0`, bump `<Version>` and update
   `PackageReleaseNotes` in
   [`src/Closures/Closures.csproj`](src/Closures/Closures.csproj), then merge
   it.
2. Tag the merge commit on `master` and push the tag:

   ```sh
   git switch master && git pull
   git tag 1.1.0
   git push origin 1.1.0
   ```

3. Watch the **Release** run in the Actions tab. If the tag and `<Version>`
   differ, the run fails before anything is published: delete the tag, fix
   whichever is wrong and tag again.

A failed publish can be rerun: the push uses `--skip-duplicate`, so packages
already on nuget.org are skipped.

## References

- [Trusted Publishing on nuget.org](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [NuGet/login action](https://github.com/NuGet/login)
- [git-cliff configuration](https://git-cliff.org/docs/configuration)
- [Symbol packages (.snupkg)](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg)
