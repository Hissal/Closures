# HandleAll and HandleNone do what their names say

**Date:** 2026-12-15 · **Tree:** branch `fix/exception-policy-names`, uncommitted when measured

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| `HandleAll` means "turn every exception into a failed result" and `HandleNone` means "rethrow every exception" | verified | The enum names, and the README's description of `TryInvoke` returning a `Result` instead of throwing |
| Today the two are swapped | verified | `ShouldThrow` returned true for `HandleAll`; a probe program on 1.1.0 saw `TryInvoke(HandleAll)` rethrow a `TimeoutException` and `TryInvoke(HandleNone)` return a failure |
| No public code passes `HandleAll` or `HandleNone` | verified | GitHub code search for `ExceptionHandlingPolicy.HandleAll` and `.HandleNone`: hits only in this repository and in a vendored copy of its source in a private project of the owner, which a package change does not affect |
| The default, `HandleExpected`, is unchanged | verified | Its `ShouldThrow` cases and all existing `TryInvoke` tests pass unchanged |

## Cases
Data source: the library's public API, exercised by the test suite on net10.0, netstandard2.1 and netstandard2.0 builds. There is no production traffic to sample. Enough because: the change is one switch with three arms, and every arm is covered through both `ShouldThrow` and `TryInvoke`.

| Case | Before | After | Note |
|---|---|---|---|
| `TryInvoke(HandleAll)`, delegate throws `TimeoutException` | rethrows | failed result holding the exception | new test |
| `TryInvoke("x", HandleNone)` on an `Action<int, int>` | failed result | throws `InvalidCastException` | new test |
| `ShouldThrow(any, HandleAll)` | true | false | updated test |
| `ShouldThrow(any, HandleNone)` | false | true | updated test |
| Full suite | 432 passed | 434 passed (348 on netstandard builds) | |

## Reports
None.

## Verdict
Both policies now behave as named. Anyone who passed one of them explicitly and relied on the swapped behaviour sees the opposite behaviour; no public caller does.

## Approval
Owner (@Hissal): approved on 2026-12-15 for swapping HandleAll and HandleNone to match their names, released as a non-breaking fix.

## Post-ship check
There is no telemetry. After release, watch the repository's issues for reports of `TryInvoke` throwing, or no longer throwing, under an explicit policy.
