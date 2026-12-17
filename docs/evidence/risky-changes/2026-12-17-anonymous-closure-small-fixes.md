# Anonymous closures: TryInvoke, Is and InvokableAs give right answers

**Date:** 2026-12-17 · **Tree:** `84272e2` + uncommitted changes (branch `fix/anonymous-closure-bugs`)

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| `TryInvoke(ref arg, out result)` on `AnonymousClosureFunc<TArg, TReturn>` should write the delegate's change back to `arg`, as `Invoke(ref arg)` and the `Result` overload do | verified | New test `AnonymousClosureFuncWithArg_TryInvokeBool_RefArg_ModifiesRefArgValue` failed before (`arg` stayed 3, expected 8) and passes after |
| `InvokableAs<TDelegate>` should require the same return type, because `Invoke<TReturn>` rejects any other return type when the invoker cache is cold | verified | `CreateFuncInvoker` throws `InvalidCastException` when `returnType != typeof(TReturn)` (`src/Closures/Anonymous/AnonymousInvokers.cs`); the added `InvokableAs<Func<string>>` assertion on a `Func<int, int>` failed before and passes after |
| `Is<TClosureType>` should agree with whether the conversion succeeds: a derived reference context counts, a primitive read as `object` does not | verified | Derived-context test failed before and passes after; primitive-as-`object` test passes before and after, and `AnonymousValue.As<object>()` throws for a primitive |
| `Is` should accept a delegate the conversion accepts through variance, since every conversion uses `closure.Delegate as TDelegate` | verified | Test with an `Action<object>` and `Is<ClosureAction<string>>()` failed before and passes after; the same test checks `AsClosureAction<string>()` succeeds |
| A wrong delegate shape (missing argument, non-generic delegate type) should give a failed result under `HandleExpected`, through the `InvalidOperationException` the invoker builders already meant to throw | verified | Three new tests got `IndexOutOfRangeException` from `TryInvoke` before and get a failed result holding `InvalidOperationException` after; removing the length check makes all three red again |
| Behaviour for a null context is unchanged, except when the target closure's context type is `AnonymousValue` | verified by reading | `IsReadableAs` throws `NullReferenceException` for a null reference unless the type is `AnonymousValue`; before, `GetUnderlyingType()` threw for a null context in every case. The owner chose to leave the null case as it is; this one corner now returns an answer instead of throwing |
| No public code relies on the old answers | verified | Same evidence as the 2026-12-15 record: no public repository outside this one uses `Closures.Anonymous` |

## Cases
Data source: the library's public API, exercised by the test suite on net10.0, netstandard2.1 and netstandard2.0 builds. There is no production traffic to sample. Enough because: each fixed behaviour has a test that fails without its fix, and the full existing suite covers the unchanged paths of the same methods.

| Case | Before | After | Note |
|---|---|---|---|
| `TryInvoke(ref arg, out result)`, delegate changes `arg` | change lost | change kept | bug 1 |
| `InvokableAs<Func<string>>()` on a `Func<int, int>` closure | true | false | bug 2 |
| `Is<ClosureAction<Base>>()`, context of a derived type | false | true | bug 3 |
| `Is<ClosureAction<object>>()`-style check, primitive context | false | false | guards bug 3 |
| `Is<ClosureAction<string>>()`, `Action<object>` delegate | false | true | nearby bug, variance |
| `TryInvoke(arg)` on an action or func without an argument | throws `IndexOutOfRangeException` | failed result | bug 4 |
| `TryInvoke()` on a non-generic custom delegate type | throws `IndexOutOfRangeException` | failed result | nearby bug |
| Full suite, net10.0 | 591 passed | 598 passed | |
| Full suite, netstandard2.0 and netstandard2.1 | | 512 passed each | |

## Reports
None.

## Verdict
Each fixed method now returns what a call or conversion would actually do. Callers that relied on `InvokableAs` ignoring the return type, on `Is` rejecting derived contexts or variant delegates, or on `TryInvoke` throwing `IndexOutOfRangeException`, see different answers. No public caller does this.

Left unfixed: `Invoke<object>()` on a `string` func fails until `Invoke<string>()` has filled the invoker cache. A fix would have to change how the cache is keyed, which is more than this code, due for removal in 2.0, is worth.

## Approval
Owner: approved on 2026-12-17 for the fixes as proposed (exact return type for `InvokableAs`, `Is` agreeing with conversion, `InvalidOperationException` turned into a failed result), the null case left as it is, and the quick nearby fixes, released as a patch fix.

## Post-ship check
There is no telemetry. After release, watch the repository's issues for `Is`, `InvokableAs` or `TryInvoke` answers that changed.
