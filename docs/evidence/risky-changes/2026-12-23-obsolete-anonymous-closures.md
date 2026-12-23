# Everything in Closures.Anonymous becomes obsolete, replaced by AnyClosure and typed closures

**Date:** 2026-12-23 · **Tree:** d3f06a2 plus this change, uncommitted

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| The anonymous closures behave as before | verified | Only attributes, message constants and XML docs changed in `src`; the existing tests pass with their code unchanged on the net10.0, netstandard2.1 and netstandard2.0 builds |
| Every public type is marked, as a warning and not an error | verified | `AnonymousObsoleteTest.PublicType_IsObsoleteAsWarning`, which finds the types by reflection |
| Every conversion call warns | verified | `AnonymousObsoleteTest.ConversionCall_GivesObsoleteWarning` compiles a call to each of the 56 conversions and gets CS0618 on it. With only the static class marked, all 56 gave no warning, so each method is marked too |
| Every use gives its own warning | failed | A call on a value whose type is not named, such as `closure.Invoke()` on a field, gives none. The code that declares or creates the value does |
| The replacements cover what callers do with these types | unvalidated | They follow the table in #39. There is no data on how callers use the namespace |

## Cases
Data source: the library's own tests and benchmarks. Enough because: no runtime behaviour changes.

| Case | Before | After | Note |
|---|---|---|---|
| Code that names a type in `Closures.Anonymous` | Compiles | Compiles with CS0618 | Fails to compile where warnings are errors, until suppressed or replaced |
| Code that calls `AsAnonymous` or another conversion | Compiles | Compiles with CS0618 | As above. The message depends on the overload: `AnyClosure` takes no delegate with a `ref` argument |

## Reports
None.

## Verdict
Safe at run time. Projects that treat warnings as errors must act when they upgrade.

## Approval
Owner (@Hissal): asked for this change on 2026-12-23; approval of the final wording pending

## Post-ship check
There is no telemetry. Watch the repository's issues for uses of the namespace that neither `AnyClosure` nor a typed closure can replace.
