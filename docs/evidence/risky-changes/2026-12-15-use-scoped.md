# UseScoped lends a pooled delegate that must not be called late

**Date:** 2026-12-15 · **Tree:** 6833b27 plus this change, uncommitted

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| A scope allocates nothing after warm-up, with a new context on every call | verified | `UseScopedTest.*_DoesNotAllocate`: 0 B over 1,000 calls for each of the four closure types, on the net10.0, netstandard2.1 and netstandard2.0 builds |
| Nested, concurrent and throwing scopes each run their own closure | verified | `UseScopedTest`; the tests fail when the pool or the `finally` is broken on purpose |
| A late call cannot be made to always throw without allocating | verified | Prototypes: once the delegate object is reused, the late call runs the new closure in every run |
| Callers notice that a method keeps the delegate | unvalidated | Depends on the docs and on `DetectLateCalls`; the compiler cannot check it |
| The pool works under Unity Mono and IL2CPP | unvalidated | A prototype with the same design ran correctly at 0 B in Unity 6000.3 (Mono, IL2CPP) and 6000.7 (Mono). This code has not run there |

## Cases
Data source: `CallbackBenchmarks`, a callback handed to a method the JIT may not inline. .NET 10.0.16, Linux x64 VM. Enough because: the API is new, so no existing caller changes behaviour.

| Case | Capturing lambda | UseScoped | Note |
|---|---|---|---|
| Time per call | 40.6 ns | 27.1 ns | Noisy VM; compare the ratio |
| Allocated per call | 88 B | 0 B | |

## Reports
None.

## Verdict
Faster than a capturing lambda in this benchmark and free of allocations. The cost is a rule callers must follow: the delegate must not outlive the scope. `DetectLateCalls` makes every violation throw during development.

## Approval
Owner (@Hissal): approved on 2026-12-15 for `UseScoped` and the opt-in `DetectLateCalls`, with the late-call limit documented.

## Post-ship check
There is no telemetry. Run the packed library in the Unity 6000.3 and 6000.7 Editors and a 6000.3 IL2CPP Player before #24 closes. Wrong results or more than 0 B per call would mean trouble.
