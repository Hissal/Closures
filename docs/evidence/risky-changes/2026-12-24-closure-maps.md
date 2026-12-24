# ClosureActionMap and ClosureFuncMap give each key object its own delegate

**Date:** 2026-12-24 · **Tree:** e77508f plus this change

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| The same key gives the same delegate while something holds it, also when four threads ask for a new key at once | verified | `ClosureMapTest.SameKey_*` and `ConcurrentFirstLookups_*` (5,000 keys per type); the second fails without the second check inside the lock |
| `-=` removes a handler that was added before a garbage collection | verified | `ClosureMapTest.HandlerAddedBeforeCollection_CanBeRemovedAfterIt`; it fails when the map can lose a delegate that is still held |
| Looking up a known key allocates nothing while its delegate is held | verified | `ClosureMapTest.LookingUpKnownKeys_DoesNotAllocate`, on the net10.0, netstandard2.1 and netstandard2.0 builds, all run on .NET 10 |
| The map does not keep its keys alive | verified | `ClosureMapTest.DroppedKey_IsCollected_WhileMapIsAlive`; it fails with a map that holds its keys strongly |
| A key does not keep the map or its context alive | verified | `ClosureMapTest.DroppedOwners_AreCollected_WhileSharedKeyIsAlive`. The first version failed it, see [The leak](#the-leak) |
| A late call reaches its own context and key | verified | By construction: a delegate is never given another key. `HandlerRemovedDuringRaise_StillRuns_WithItsOwnKey` |
| Existing callers are unaffected | verified | Only new types; the pack reports no break against 1.2.1 |
| Callers keep the map in a field and use it for keys that come back | unvalidated | Depends on the docs |
| It works under Unity Mono and IL2CPP | unvalidated | This code has not run there. `ConditionalWeakTable`, which it is built on, released 10,000 of 10,000 keys in a Unity 6000.3 Editor, Mono Player and IL2CPP Player |
| Keys are released on old Unity versions | unvalidated | From reading the source, Mono up to Unity 2020.3 and IL2CPP up to 2021.2.0 should keep keys until the map itself is freed |

## The leak
The first version (32a76d2) stored the delegate itself in the `ConditionalWeakTable`. On .NET 10 the table keeps a value alive for as long as its key lives, also after the table is dropped. The delegate holds the context and the context holds the map, so one long-lived key kept every owner that had ever looked it up, even after `-=`: 100 of 100 owners in the test, for each of the four types.

The table now stores a `WeakDelegate`, which holds only a weak reference to the delegate. The price is that a delegate nobody holds during a garbage collection is created again at the next use.

## Cases
Data source: `RecurringKeyBenchmarks`, 1,000 items that come back; each use is `+=`, one raise and `-=`. .NET 10.0.16, Linux x64 VM, one short run, so the times are rough. Enough because: the API is new, so no existing caller changes behaviour.

| Case | Capturing lambda | `ToAction` | Map | Slot per item |
|---|---|---|---|---|
| Time per use | 85.0 ns | 91.1 ns | 100.5 ns | 51.4 ns |
| Allocated per use | 96 B | 104 B | 0 B | 0 B |

The lambda and the map have errors about as large as their times (80 and 88 ns), so this run does not rank the lambda, `ToAction` and the map. The allocations are exact. No garbage collection happens during a run of the map alone, so its 0 B leaves out delegates created again after one.

Costs outside the recurring use, from a throwaway program against the Release build, the times rough:

| Case | Allocated | Time |
|---|---|---|
| Creating a map | 368 B | about 2.2 µs |
| First use of a key, 100,000 new keys, the growth of the table included | 196 B on average | about 1 µs |
| Next use of a key whose delegate was collected | 96 B | 0.6 to 0.9 µs |

## Reports
None.

## Verdict
The map removes the allocation for keys that come back, at a time close to a capturing lambda. No use of it can reach another key's context. Keys that never come back, and maps that live only for a few uses, allocate more than `ToAction` does.

## Approval
Owner (@Hissal): approved the API on 2026-12-24 during triage of #37, and holding the delegates weakly on the same day after the review of #53.

## Post-ship check
There is no telemetry. Before the release, run the packed library in a Unity 6000.3 release Player on Mono and on IL2CPP: the right callbacks run, lookups of known keys allocate 0 B, 10,000 dropped keys are collected while the map is alive, and 10,000 dropped owners are collected while one shared key is alive.
