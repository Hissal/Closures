# Closures are created from `default` instead of `new TClosure()`

**Date:** 2026-12-15 · **Tree:** the one-line `ClosureFactory.Create` change on top of `6833b27`, with prototype conversion APIs beside it, when measured in Unity

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| `new TClosure()` on a type parameter allocates under IL2CPP | verified | The compiled method calls `Activator.CreateInstance`; IL2CPP's generated C++ calls `RuntimeType.CreateInstanceDefaultCtor` and unboxes the result; 96 B per call measured |
| Starting from `default(TClosure)` removes the cost | verified | Same Player setup, only the library DLL swapped: 0 B per call |
| `AnonymousClosure.Create` gains the same way | unvalidated | It compiled to the same call and gets the same change, but was not measured under IL2CPP |
| No closure type in the library declares a parameterless constructor or field initializer | verified | No parameterless constructor found in `src`; C# requires a constructor on a struct with field initializers |
| No public code passes a closure type with a constructor to these methods | verified | GitHub code search: no repository of another owner calls `ClosureFactory.Create` or uses `IAnonymousClosure` |

## Cases
Data source: a Linux64 IL2CPP Player, Unity 6000.3.27f1, optimised for speed, non-development, with a new `int` context on every call. Times are the median of 7 rounds of 1,000,000 calls. Bytes come from a separate run of 50,000-call rounds with the collector off. Enough because: every typed factory method goes through `ClosureFactory.Create`.

| Case | Before | After | Note |
|---|---|---|---|
| `Closure.Action(i, f).Invoke(1)` | 1394 ns, 96 B | 11 ns, 0 B | the fix |
| Capturing lambda, for comparison | 432 ns, 178 B | 473 ns, 178 B | unchanged code; the difference is noise |
| Managed stripping level High | not run | correct | |
| Closure type with a parameterless constructor | constructor runs | constructor does not run | behaviour change |

## Reports
None.

## Verdict
Creating a typed closure no longer allocates under IL2CPP. The one behaviour change reaches only callers who pass their own closure struct with a parameterless constructor or field initializers to `ClosureFactory.Create` or `AnonymousClosure.Create<TClosure>`.

## Approval
Owner (@Hissal): approval pending for constructors no longer running.

## Post-ship check
There is no telemetry. After release, watch the repository's issues for custom closure types created with missing initial values.
