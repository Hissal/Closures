# The package warns about late calls, and generated overloads keep caller info

**Date:** 2026-12-23 · **Tree:** 4161f70 (branch `feat/late-call-analyzer-caller-info`)

A new warning, `CLOSURES002`, breaks the build of consumers that treat warnings as errors and have a call it reports. The same change alters some generated overloads and reports `CLOSURES001` for more calls that did not compile before.

`CLOSURES001` now has two sources. The generator reports direct arguments, `closure.Scoped()` itself. `IndirectScopedAnalyzer` reports a `Scoped` value that reaches the call through a variable or a conditional. The first version did both in the generator, which judges a call before its own overloads exist: `var s = c.Scoped(); list.ForEach(s); list.ForEach(c.Scoped());` compiled in 1.2.1 and got an error. A review found this before release. The analyzer sees the final compilation and looks only at calls that do not bind.

## Assumptions
| Assumption | Status | Evidence |
|---|---|---|
| A method or callback that returns a task or a lazy sequence usually calls the delegate later | unvalidated | True for LINQ and for methods that await first. How often real APIs call it before returning was not measured |
| Types that implement such an interface but are complete, such as `List<T>`, arrays and `string`, do not warn | verified | `LateCallAnalyzerTest.FinishedResult_DoesNotWarn`, 8 types, each through `Scoped` and `UseScoped` |
| Existing correct code gets no warning | verified for this repository only | The tests and benchmarks load the analyzer with warnings as errors; the solution builds with 0 warnings and needed no pragma |
| A pragma suppresses the warning | verified | `LateCallAnalyzerTest.Pragma_SuppressesWarning`, and the packed library below |
| Methods of other libraries named `Scoped` or `UseScoped` are ignored | verified | `OtherCalls_DoNotWarn`, `ScopedFromAnotherLibrary_IsIgnored` |
| Methods without caller info get the same overload as before | verified by reading | `CallerInfo.AddTo` returns its input for them |
| Calls to a method with caller info that lend closures to the same parameters give the same overload, whichever optional arguments they pass | verified | `CallerInfo_IsForwarded`: calls that pass the argument and calls that do not, in one program. With a `params` parameter there are two overloads, one for calls that pass it and one for calls that do not; the same test covers both |
| The compiler runs analyzers although the compilation has CS1503 | verified | `dotnet build` of a project that uses the packed library, with the SDK's compiler and with Roslyn 4.3.1: each of 4 indirect calls printed CS1503 and one `CLOSURES001` |
| No call gets `CLOSURES001` twice | verified | `IndirectScopedAnalyzerTest`, including calls that mix a direct and an indirect argument |
| Generated code compiles as C# 9 where a caller info attribute is missing | verified | `AttributeInternalToAnotherLibrary_GivesTheDefault_NotTheGeneratedCode` against the netstandard2.0 reference assembly; it fails when the check is removed |
| The analyzer loads in the compiler Unity 6000.3 uses | verified for the compiler, not for Unity | Packed library, Roslyn 4.3.1, C# 9, netstandard2.0 |
| It works in Unity | unvalidated | Not tried: no Unity Editor or Player was run |

## Cases
Data source: small programs, one per behaviour, compiled with the generator and the analyzer; the ones about caller info are also run. There is no telemetry and no collection of consumer code to sample. Enough because: every listed return type, every kind of callback and every kind of default value has a case; it says nothing about how often consumers will see the warning.

| Case | Before | After | Note |
|---|---|---|---|
| `api.RunAsync(closure.Scoped())` returning a listed type | compiles silently | `CLOSURES002` | 14 types |
| `UseScoped` callback returning a listed type | compiles silently | `CLOSURES002` | same 14 types |
| `UseScoped` with an `async void` lambda or method | compiles silently | `CLOSURES002` | |
| Result of type `void`, `int`, `string`, `List<T>`, `T[]` | no warning | no warning | |
| `[CallerMemberName]` through `Scoped` | name of the called method | name of the user's method | also file, line and argument expression |
| `a.M((closure.Scoped()))` | CS1503 | works | |
| Variable or conditional as the argument | CS1503 | CS1503 and `CLOSURES001` with a reason | also an alias, a variable assigned later, and branches with different context types |
| The same, where a direct call elsewhere adds the overload | compiles | compiles | |
| `file` type in the signature | error inside the generated file | `CLOSURES001` with a reason | |
| Constructor written by hand that takes `Scoped<T>` | `CLOSURES001`, wrongly | compiles | |
| Extension method in a `file` class | error inside the generated file | `CLOSURES001` with a reason | |
| Parameters named like generated ones, such as `__self` | error inside the generated file | works | |
| Packed library, Roslyn 4.3.1, C# 9, netstandard2.0: late calls | not run | 2 expected warnings, 1 suppressed by pragma, no others | Run at 4bce667 |
| Packed library, SDK compiler and Roslyn 4.3.1: indirect arguments | not run | 4 of 4 reported once, the call that binds compiles without warnings | |
| Full suite, net10.0 | not run | 836 passed | |
| Full suite, netstandard2.0 and netstandard2.1 | not run | 750 passed each | |

## Reports
None.

## Verdict
The warning appears for every shape it is meant for and for none of the complete results tried. It is a guess from the return type: a method that calls the delegate before it returns a task gets a false warning, and needs a pragma. A method that stores the delegate and returns `void` gets none. A call that discards a task inside a `UseScoped` callback with a block body gets none either.

A method with caller info keeps today's behaviour, and so sees the generated code, when its signature cannot be repeated in C#: an optional `object` without a value or with one other than null, an optional `dynamic`, a `DateTime` default, or a required parameter after an optional one. The same goes for two overloads that differ only in delegate types the closure fits as well, because with all their optional parameters they would get equal signatures. When the project cannot name the attribute, the method gets the parameter's default value instead.

Known limit: two overloads of different length can still get equal signatures. Given `M(Action<int> a, int x = 1, [CallerMemberName] string c = "")` and `M(D a, int y = 2, string z = "", int w = 0)`, the calls `M(s, x: 3)` and `M(s, y: 1, z: "b")` in one namespace both need an overload that takes an `int` and a `string`. Only one is generated, and the other call fails with CS1503. Both compiled in 1.2.1.

## Approval
Owner (@Hissal): asked for this change on 2026-12-23; approval of the warning's default severity and scope pending

## Post-ship check
There is no telemetry. Before release, compile one call that warns and one that does not in the Unity 6000.3 Editor. After release, watch the repository's issues for `CLOSURES002` on methods that call the delegate before returning; more than a few would mean the severity or the list of types is wrong.
