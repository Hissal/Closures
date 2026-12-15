# TryInvoke rethrows exceptions thrown by the closure's own delegate

**Date:** 2026-12-15 · **Tree:** branch `fix/tryinvoke-user-exceptions` (stacked on `fix/exception-policy-names`), uncommitted when measured

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| `HandleExpected` is meant to handle wrong calls (delegate signature or context type), not the delegate's own errors | verified | Every `TryInvoke` doc comment: "Exceptions thrown within the delegate invocation should be handled during invocation, the exception handling here is for incorrect delegate types" |
| Today it also swallows the delegate's own `ArgumentException`, `InvalidCastException` and `InvalidOperationException` | verified | 15 new tests (one per overload) failed before the change; a probe program on 1.1.0 got `IsSuccess = false` for a delegate throwing `ArgumentException` |
| Checking the context type before the delegate runs gives the same exception `AnonymousValue.As<T>` gives | verified | The 13 rewritten `*_OnContextTypeMismatch` tests still expect `InvalidCastException` and pass; removing the check fails 14 tests |
| No public code relies on `TryInvoke` swallowing a delegate's own exception | verified | GitHub code search: no public repository outside this one uses `Closures.Anonymous`; the one other user, a private project of the owner, vendors a copy of the source |
| The extra checks cost little per `TryInvoke` | unvalidated | Not benchmarked. Each call now does one more cached invoker lookup and one context type check |

## Cases
Data source: the library's public API, exercised by the test suite on net10.0, netstandard2.1 and netstandard2.0 builds. There is no production traffic to sample. Enough because: all 15 `TryInvoke` overloads are run under all three policies with a throwing delegate, and every overload's wrong-context path keeps its test.

| Case | Before | After | Note |
|---|---|---|---|
| `HandleExpected`, delegate throws `ArgumentException` (15 overloads) | failed result | rethrows | the fix |
| `HandleAll`, delegate throws (15 overloads) | failed result | failed result | |
| `HandleNone`, delegate throws (15 overloads) | rethrows | rethrows | |
| `HandleExpected`, context of the wrong type | failed result | failed result, delegate never runs | |
| Mutating closure whose delegate sets a reference context to null | failed result (`ArgumentNullException` from storing it) | rethrows | storing happens after the delegate ran |
| Full suite | 434 passed | 480 passed (394 on netstandard builds) | |

## Reports
None.

## Verdict
`HandleExpected` now handles only wrong calls. Code that used `TryInvoke` to swallow its own delegate's argument, cast or operation errors now sees them thrown, and needs `HandleAll` for the old effect. No public caller does this.

## Approval
Owner (@Hissal): approved on 2026-12-15 for TryInvoke rethrowing exceptions thrown by the delegate under HandleExpected, released as a non-breaking fix.

## Post-ship check
There is no telemetry. After release, watch the repository's issues for `TryInvoke` throwing where it used to return a failed result.
