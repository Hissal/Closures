# Check commands

A missing field means the owning skill's default.

The commands that check a change in this project, cheapest tier first. `verifying` chooses from them, `implement` takes its cadence from their tiers, and `constraints` adds and updates rows here.

| Command | What it checks | Cost tier |
| ------- | -------------- | --------- |
| `dotnet build Closures.slnx` | All four library targets, the generator, the tests and the sandbox compile; warnings are errors. About 15 s. | `edit loop` |
| `dotnet test --project tests/Closures.Tests --filter "FullyQualifiedName~<TestClass>"` | One test class passes against the net10.0 library. About 6 s. | `edit loop` |
| `dotnet test --solution Closures.slnx` | The full suite passes against the net10.0 library. | `task end` |
| `dotnet build tests/Closures.Tests -p:ClosuresTargetFramework=<tfm> && dotnet test --solution Closures.slnx --no-build -p:ClosuresTargetFramework=<tfm>`, once each for `netstandard2.0` and `netstandard2.1` | The full suite passes against a netstandard library build (the `Reinterpret` pointer path, PolySharp). | `task end` |
| `dotnet pack src/Closures/Closures.csproj -c Release -o artifacts/packages` | The package has no source or binary break against the baseline release (RELEASING.md, "Compatibility baseline"). About 20 s. | `task end` |
| `.github/workflows/ci.yml` | Release build, the suite against net9.0 (needs the .NET 9 runtime) and the other targets, and the NuGet pack. | `CI` |

## Cost tiers

- **edit loop**: seconds to run, repeated while editing: a typecheck, a lint, one test file.
- **task end**: once before the work is called done: the full suite, a full build.
- **CI**: left to continuous integration, because it is too slow or needs an environment an agent lacks: a device run, a release build.
