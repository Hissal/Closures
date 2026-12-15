# AsAction/AsFunc match reference-type contexts by identity, not equality

**Date:** 2026-12-15 · **Tree:** branch `fix/delegate-cache-context-identity`, uncommitted when measured

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| A converted delegate should act on the context of the closure it came from | verified | XML docs of `AsAction`/`AsFunc`: "invokes the closure with its captured context" |
| Today two equal but distinct reference contexts share one cached delegate | verified | Probe program on .NET 10: second conversion returned the first delegate, which still saw the first object after the second changed; the four new tests failed before the fix |
| No public code depends on equal-but-distinct contexts sharing a delegate | verified | GitHub code search for `using Closures;` and `Closures.Anonymous`: no public repository outside this one calls `AsAction`/`AsFunc`; the one other user, a private project of the owner, vendors a copy of the source and is unaffected by a package change |
| Value-type contexts keep sharing the cached delegate (so `-=` still works for them) | verified | New test `ClosureAction_AsAction_EqualValueContexts_ReturnsSameDelegate` passes |
| The same object converted twice keeps returning the same delegate | verified | New test `ClosureAction_AsAction_SameContextObject_ReturnsSameDelegate` passes |
| Conversion speed does not change noticeably | unvalidated | Not benchmarked; the identity hash replaces a call to the context's own `GetHashCode` |

## Cases
Data source: the library's public API, exercised by the test suite on net10.0, netstandard2.1 and netstandard2.0 builds. There is no production traffic to sample. Enough because: the change only touches the cache key, and the cases cover each of the four caches plus both kinds of context.

| Case | Before | After | Note |
|---|---|---|---|
| Two equal, distinct reference contexts, `AsAction()` each | second delegate sees the first object | each sees its own | one test per overload |
| Same reference context converted twice | same delegate | same delegate | |
| Equal `int` contexts converted twice | same delegate | same delegate | |
| Full suite | 432 passed | 438 passed (352 on netstandard builds) | |

## Reports
None.

## Verdict
The fix removes the wrong-context bug for reference-type contexts and keeps the cache's sharing for value-type contexts and for the same object. Callers who relied on two equal objects sharing one delegate (for example unsubscribing with `-=` through a different but equal object) now get two delegates; no public caller does this.

## Approval
Owner (@Hissal): approved on 2026-12-15 for matching reference-type contexts by identity in the AsAction/AsFunc caches, released as a non-breaking fix.

## Post-ship check
There is no telemetry. After release, watch the repository's issues for reports of `-=` no longer removing a handler converted with `AsAction`.
