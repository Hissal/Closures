# AsAction and AsFunc become obsolete, replaced by uncached ToAction and ToFunc

**Date:** 2026-12-15 · **Tree:** f49234f plus this change, uncommitted

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| `AsAction`/`AsFunc` behave as before | verified | Only the attribute was added; their existing tests pass unchanged on the net10.0, netstandard2.1 and netstandard2.0 builds |
| Callers see a warning, not an error | verified | A test project calling `AsAction` compiles with warning CS0618 |
| `ToAction`/`ToFunc` do not keep the context alive | verified | `ToDelegateTest.DroppedDelegate_DoesNotKeepContextAlive`; it fails when they use the old cache |
| Callers do not replace `-= closure.AsAction()` with `-= closure.ToAction()` | unvalidated | That compiles and removes nothing. The obsolete message and the README point to the slot types |

## Cases
Data source: the library's own tests. Enough because: no runtime behaviour of existing methods changes.

| Case | Before | After | Note |
|---|---|---|---|
| Code that calls `AsAction`/`AsFunc` | Compiles | Compiles with CS0618 | Fails to compile where warnings are errors, until suppressed or replaced |

## Reports
None.

## Verdict
Safe at run time. Projects that treat warnings as errors must act when they upgrade.

## Approval
Owner (@Hissal): approved on 2026-12-15 for marking both obsolete as a warning, stating the removal in 2.0, and adding `ToAction`/`ToFunc`.

## Post-ship check
There is no telemetry. Watch the repository's issues for handlers that are no longer removed after a move to `ToAction`.
