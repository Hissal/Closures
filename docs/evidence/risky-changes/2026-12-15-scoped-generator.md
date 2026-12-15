# Scoped adds generated overloads, and the package ships a source generator

**Date:** 2026-12-15 · **Tree:** this change on 38d693a; the IL2CPP numbers are from that merged with master (1302759)

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| The generator runs in the compilers Unity 6000.3, 6000.6 and 6000.7 use | verified | The packed library, compiled as C# 9 with Roslyn 4.3.1, 4.10.0 and 5.6.0: no warnings, correct results, 0 B per call |
| NuGetForUnity sets the generator up without manual steps | verified | Version 4.5.0 added the `RoslynAnalyzer` label and disabled the DLL on every platform |
| The packed library works in Unity | verified | Table below |
| Calls that cannot be supported give a clear error instead of broken code | verified | 12 cases in `ScopedOverloadGeneratorTest`, each reported as CLOSURES001 |
| Two projects that see each other's internals do not clash | verified | `ProjectsThatSeeEachOthersInternals_DoNotClash`. Overloads go into the namespace of the call; two projects that use the same namespace were not tested |
| An unrelated edit does not regenerate the output | verified | `Edit_RegeneratesOutput_OnlyWhenOverloadsChange` |
| Callers do not pass closures to methods that keep the delegate | unvalidated | The generator cannot see this; the docs and `DetectLateCalls` cover it |
| Compilers older than Roslyn 4.3 only lose `Scoped` | unvalidated | They cannot load the generator and may warn about it. Not tried |

## Cases
Data source: a test program that covers every conversion with value, reference and mixed contexts, nesting, exceptions, garbage collections inside callbacks, threads and late calls. Package installed through NuGetForUnity. Linux x64. Enough because: it covers all four closure types in every API, on both Unity back ends.

| Case | Capturing lambda | Scoped | Note |
|---|---|---|---|
| .NET 10, per call | 39.2 ns, 88 B | 25.9 ns, 0 B | `CallbackBenchmarks` |
| Unity 6000.3 Editor, Mono | 284 ns, 148 B | 85 to 125 ns, 0 B | |
| Unity 6000.7 Editor, Mono | 350 ns, 148 B | 84 to 93 ns, 0 B | Built before merging master; the merge only changes how closures are created |
| Unity 6000.3 Player, IL2CPP | 422 to 449 ns, 178 B | 108 to 123 ns, 0 B | Same results with High stripping |

`UseScoped`, `Once` and the slots were correct and at 0 B in the same runs.

## Reports
None.

## Verdict
It works in every environment tested. `DelegateBox` becomes public because generated code derives from it. Compiled user assemblies depend on its members, so they cannot change within a major version.

One earlier IL2CPP Player, with a build that lacked the closure creation fix, died while quitting after its checks had passed. Its last log lines came from Unity's audio system. Five timing runs of the merged build quit normally; the cause is unknown.

## Approval
Owner (@Hissal): approved on 2026-12-15 for `Scoped` with a source generator inside the package. Approval pending for the public `DelegateBox` class.

## Post-ship check
There is no telemetry. After release, install the published package in a Unity 6000.3 project and compile one `Scoped` call. A CS1503 error without CLOSURES001 would mean the generator does not run. Watch the repository's issues for CS8032 or CS9057 warnings from older compilers.
