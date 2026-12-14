# Releasing

Pushing a version tag such as `v1.1.0` runs
[`.github/workflows/release.yml`](.github/workflows/release.yml). It builds,
tests and packs the library exactly as CI does, checks that the tag matches
the package version, pushes the `.nupkg` and `.snupkg` to nuget.org, and
creates a GitHub release with both files and generated notes. A tag with a
suffix, such as `v1.1.0-preview.1`, makes a prerelease.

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
   such as a required reviewer or a rule that only `v*` tags may deploy. The
   environment is created the first time the workflow runs, or you can create
   it beforehand.

## Each release

1. In a PR, bump `<Version>` and update `PackageReleaseNotes` in
   [`src/Closures/Closures.csproj`](src/Closures/Closures.csproj), then merge
   it.
2. Tag the merge commit on `master` and push the tag:

   ```sh
   git switch master && git pull
   git tag v1.1.0
   git push origin v1.1.0
   ```

3. Watch the **Release** run in the Actions tab. If the tag and `<Version>`
   differ, the run fails before anything is published: delete the tag, fix
   whichever is wrong and tag again.

A failed publish can be rerun: the push uses `--skip-duplicate`, so packages
already on nuget.org are skipped.

## References

- [Trusted Publishing on nuget.org](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [NuGet/login action](https://github.com/NuGet/login)
- [Symbol packages (.snupkg)](https://learn.microsoft.com/nuget/create-packages/symbol-packages-snupkg)
