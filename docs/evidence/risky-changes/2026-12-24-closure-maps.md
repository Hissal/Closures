# ClosureActionMap and ClosureFuncMap give each key object one permanent delegate

**Date:** 2026-12-24 · **Tree:** e77508f plus this change

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| The same key gives the same delegate, also when four threads ask for a new key at once | verified | `ClosureMapTest.SameKey_*` and `ConcurrentFirstLookups_*` (5,000 keys per type); the second fails when a lookup and its insert are not atomic |
| Looking up a known key allocates nothing | verified | `ClosureMapTest.LookingUpKnownKeys_DoesNotAllocate`, on the net10.0, netstandard2.1 and netstandard2.0 builds, all run on .NET 10 |
| The map does not keep its keys alive, although each delegate references its key | verified | `ClosureMapTest.DroppedKey_IsCollected_WhileMapIsAlive`; it fails with a map that holds its keys strongly |
| A late call reaches its own context and key | verified | By construction: a delegate is never given another key. `HandlerRemovedDuringRaise_StillRuns_WithItsOwnKey` |
| Existing callers are unaffected | verified | Only new types; the pack reports no break against 1.2.1 |
| Callers keep the map in a field and use it for keys that come back | unvalidated | Depends on the docs |
| It works under Unity Mono and IL2CPP | unvalidated | This code has not run there. `ConditionalWeakTable`, which it is built on, released 10,000 of 10,000 keys in a Unity 6000.3 Editor, Mono Player and IL2CPP Player |
| Keys are released on old Unity versions | unvalidated | From reading the source, Mono up to Unity 2020.3 and IL2CPP up to 2021.2.0 should keep keys until the map itself is freed |

## Cases
Data source: `RecurringKeyBenchmarks`, 1,000 items that come back; each use is `+=`, one raise and `-=`. .NET 10.0.16, Linux x64 VM, one short run, so the times are rough. Enough because: the API is new, so no existing caller changes behaviour.

| Case | Capturing lambda | `ToAction` | Map | Slot per item |
|---|---|---|---|---|
| Time per use | 94.3 ns | 94.2 ns | 106.8 ns | 47.4 ns |
| Allocated per use | 96 B | 104 B | 0 B | 0 B |

The first use of a key allocated 162 B on average over 100,000 new keys, the growth of the table included, measured with the packed library.

The errors are as large as the times (125 to 152 ns for the first three), so this run does not rank the lambda, `ToAction` and the map. The allocations are exact.

## Reports
None.

## Verdict
The map removes the allocation for keys that come back, at a time close to a capturing lambda. No use of it can reach another key's context. Keys that never come back allocate more than with `ToAction`.

## Approval
Owner (@Hissal): approved the API on 2026-12-24 during triage of #37.

## Post-ship check
There is no telemetry. Before the release, run the packed library in a Unity 6000.3 release Player on Mono and on IL2CPP: the right callbacks run, lookups of known keys allocate 0 B, and 10,000 dropped keys are collected while the map is alive.
