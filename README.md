[![CI](https://github.com/Hissal/Closures/actions/workflows/ci.yml/badge.svg)](https://github.com/Hissal/Closures/actions/workflows/ci.yml)

# Closures
Closure structs that capture a context and a delegate that is invoked with the given context.

```csharp
using Closures;

// Captures 100 as context and prints it when invoked
var closure = Closure.Action(100, 
    (context) => Console.WriteLine($"Captured context {context})");
    
closure.Invoke(); // Output: Captured context 100
```
## Installation
You can install the Closures library via NuGet Package Manager:

```bash
Install-Package Closures
```
Or by using the .NET CLI:

```bash
dotnet add package Closures
```

Supported target frameworks: .NET 10 (`net10.0`), .NET 9 (`net9.0`), .NET Standard 2.1 and .NET Standard 2.0.

For Unity refer to the [Unity](#unity) section.

## Benchmark Results

Building a callback and handing it to a method, as you would with any API
that calls you back (`CallbackBenchmarks`):

| Method                | Mean     | Allocated |
|-----------------------|---------:|----------:|
| CapturingLambda       | 39.2 ns  |      88 B |
| StaticLambdaWithState |  1.8 ns  |         - |
| ClosureFunc           |  2.0 ns  |         - |
| ClosureFuncScoped     | 25.9 ns  |         - |
| ClosureFuncUseScoped  | 26.1 ns  |         - |
| ClosureFuncOnce       | 35.6 ns  |         - |
| AnonymousClosureFunc  | 54.6 ns  |         - |

A lambda that captures a local allocates a closure object and a delegate
every time it is created. A closure struct pairs the context with a static
delegate, so building one allocates nothing. It costs the same as the plain
.NET pattern of a static lambda plus a state argument
(`StaticLambdaWithState`); what the closure adds is carrying both as one value.
`ClosureFuncScoped`, `ClosureFuncUseScoped` and `ClosureFuncOnce` pass the closure to a
method that only takes a plain delegate; see [Converting to Delegates](#converting-to-delegates).
`ClosureFuncOnce` takes about as long as the lambda; what it saves is the allocation.

Calling a closure that already exists costs about as much as calling a
delegate. The saving is in creating it. Anonymous closures (obsolete) avoid the
allocation for primitive and reference contexts, but they look up their
invoker at run time and are slower than the lambda they replace.

Measured with BenchmarkDotNet 0.15.8 on .NET 10.0.16, Linux x64, 4 vCPU
virtual machine. Timings on a VM are noisy; compare ratios, not absolute
numbers. To run the benchmarks yourself:

```bash
dotnet run -c Release --project sandbox/Closures.Benchmarks -- --filter '*'
```

`--filter '*Callback*'` runs one class; `--job short` gives a faster, rougher run.

## Table of Contents
- [Basic Closures](#basic-closures)
- [Mutating Closures](#mutating-closures)
- [Ref Closures](#ref-closures)
- [AnyClosure](#anyclosure)
- [Anonymous Closures](#anonymous-closures)
- [Custom Closure](#custom-closure)
- [Converting to Delegates](#converting-to-delegates)
- [Cache Management](#cache-management)
- [Closure Types](#closure-types)
- [Example Scenarios](#example-scenarios)
- [Unity](#unity)

Closures Explained: [Closures | In 210 Seconds](https://youtu.be/jHd0FczIjAE?si=5slaULcQxYZN3EES)
<br>
Video demonstration of a similar concept: [Fix Closure Issues in 10 Minutes and Boost Performance](https://youtu.be/xiz24OqwEVI?si=gUapklV8JF0FaLTm)

## Usage
To use the closures, simply create an instance of the desired closure type using the `Closure.Action` or `Closure.Func` methods, 
passing in the context and the delegate to be invoked. The closures can then be invoked like a delegate.

### Basic closures
- `ClosureAction<TContext>` that captures a string context.
- `ClosureFunc<TContext, TReturn>` that captures an int context and returns a doubled value.

```csharp
// Example of ClosureAction
var closureAction = Closure.Action("captured context", 
    (string context) => Console.WriteLine($"Action with context - {context}"));

closureAction.Invoke(); // Output: Action with context - captured context

// Example of ClosureFunc
var closureFunc = Closure.Func(10, (int context) => context * 2);
Console.WriteLine(closureFunc.Invoke()); // Output: 20
```

### Passing an argument
Closures can also take in an argument when invoking them.
The context is always passed as the first parameter, followed by the argument.
- `ClosureAction<TContext, TArg>` that captures an int context and is called with an int argument.
- `ClosureFunc<TContext, TArg, TResult>` that captures an int context, is called with an int argument and returns the sum of the context and argument.

```csharp 
// Example of ClosureAction with an argument
var closureActionWithArg = Closure.Action(10, (int context, int arg) => 
    Console.WriteLine($"Context: {context}, Arg: {arg}"));

closureActionWithArg.Invoke(5); // Output: Context: 10, Arg: 5
    
// Example of ClosureFunc with an argument
var closureFuncWithArg = Closure.Func(10, (int context, int arg) => context + arg);
Console.WriteLine(closureFuncWithArg.Invoke(5)); // Output: 15
```

Arguments can also be passed as `ref`, allowing the closure to modify the argument value.
- `ClosureRefAction<TContext, TArg>` that captures an int context and is called with a ref int argument which is set to the value of context.
- `ClosureRefFunc<TContext, TArg, TResult>` that captures an int context, is called with a ref int argument which is set to the value of context and returns the sum of the context and argument.

```csharp
// Example of ClosureAction with a ref argument
int arg = 5;
var closureActionWithRefArg = Closure.RefAction(10, (int context, ref int arg) => arg = context);
closureActionWithRefArg.Invoke(ref arg);
Console.WriteLine(arg); // Output: 10
    
// Example of ClosureFunc with a ref argument
var funcArg = 5;
var closureFuncWithRefArg = Closure.RefFunc(10, (int context, ref int arg) => {
    var sum = context + arg;
    arg = context;
    return sum;
});
var returnValue = closureFuncWithRefArg.Invoke(ref funcArg);
Console.WriteLine(returnValue); // Output: 15
Console.WriteLine(funcArg); // Output: 10
```

### Mutating closures
Mutating closures allow you to modify the captured context within the delegate. 
They are useful when you want to invoke the closure multiple times with the context being modified each time.

- `MutatingClosureAction<TContext>` that captures a mutable context.
- `MutatingClosureFunc<TContext, TReturn>` that captures a mutable context and returns the sum of modifications.

```csharp
// Example of MutatingClosureAction
var mutatingClosureAction = MutatingClosure.Action(10, (ref int context) => {
    Console.WriteLine(context);
    context += 5;
});
mutatingClosureAction.Invoke(); // Output: 10
mutatingClosureAction.Invoke(); // Output: 15

// Example of MutatingClosureFunc
var mutatingClosureFunc = MutatingClosure.Func(20, (ref int context) => context *= 2);
Console.WriteLine(mutatingClosureFunc.Invoke()); // Output: 40
Console.WriteLine(mutatingClosureFunc.Invoke()); // Output: 80
```

### Ref closures
Ref closures work similarly to mutating closures with the difference being that 
they are ref structs that capture a reference to a context variable, allowing it to modify the original variable.

- `RefClosureAction<TContext>` that captures a reference to a mutable context.
- `RefClosureFunc<TContext, TReturn>` that captures a reference to a mutable context and returns a modified value.

```csharp
// Example of RefActionClosure
var refContext = 10;
var refClosureAction = RefClosure.Action(ref refContext, (ref int context) => {
    Console.WriteLine(context);
    context += 10;
});

refClosureAction.Invoke(); // Output: 10
Console.WriteLine(refContext); // Output: 20

refClosureAction.Invoke(); // Output: 20
Console.WriteLine(refContext); // Output: 30

// Example of RefFuncClosure
var refFuncContext = 10;
var refClosureFunc = RefClosure.Func(ref refFuncContext, (ref int context) => {
    context *= 2;
    return context * 2;
});

Console.WriteLine(refClosureFunc.Invoke()); // Output: 40
Console.WriteLine(refFuncContext); // Output: 20

Console.WriteLine(refClosureFunc.Invoke()); // Output: 80
Console.WriteLine(refFuncContext); // Output: 40
```

### AnyClosure

`AnyClosure` stores closures whose context types differ in one list, with
the signature still typed. Use it inside an API that keeps callbacks for
later, such as a timer, a tween runner or an event queue. Callers still see an
ordinary stateful overload:

```csharp
readonly List<(float due, AnyClosureAction callback)> entries = new();

public void Schedule<TState>(float due, TState state, Action<TState> callback) =>
    entries.Add((due, AnyClosure.Action(state, callback)));
```

| Factory | Returns |
|---|---|
| `AnyClosure.Action(context, action)` | `AnyClosureAction`, `AnyClosureAction<TArg>` |
| `AnyClosure.Func(context, func)` | `AnyClosureFunc<TResult>`, `AnyClosureFunc<TArg, TResult>` |

The delegate takes the context as its first parameter. Calls use no
reflection or generated code, so they work under NativeAOT and Unity's IL2CPP.
(The .NET Standard 2.0 build reads a context type's fields once, the first time
it is used, to decide how to store it.)

Whether creating one allocates depends on the context:

| Context | Allocates |
|---|---|
| An object, such as `this`, or null | Nothing |
| A primitive, enum or struct of up to 16 bytes without references | Nothing |
| A larger struct, or one containing references, such as `(this, item)` | One box when created |

Invoking never allocates. Apart from the table, the first closure for each
context type creates that type's invoker, once. The box in the last row cannot
be avoided: the closure has room for one reference and 16 bytes, and the GC
must see every reference, so a struct holding one cannot go in the bytes.

**A stored closure keeps its context alive.** When a queue removes an entry,
it must clear it, for example by removing it from the list or overwriting it
with `default`, or the context stays in memory until the slot is reused.

**A stored closure is not synchronized.** It is several words long, so a field that
one thread writes while another invokes it needs a lock. Without one, the reader can
mix parts of two closures. Such a call never passes an object of the wrong type: it
throws, usually `InvalidCastException`, or runs a callback with a context that is not
its own, which can be null or, for a small struct, a wrong value.

**When something else is better:**

- **A typed closure** (`Closure.Action`, `Closure.Func`) when the code that
  stores it knows the context type: it calls the delegate directly and never boxes.
- **A plain `Action`** when the API you call takes one, or when a callback is
  created once and called many times. Calling a stored `AnyClosure` goes through
  an invoker, so each call is slower than calling a stored delegate; the saving
  is in creating it.

Two closures are equal when their delegates are equal and their contexts have
the same type and are equal by value. A `default` value can be compared and
hashed; invoking it throws `InvalidOperationException`. The context cannot be
changed or read back: for state the callback changes, pass an object.

The sandbox timer (`TimerBenchmarks`), scheduling one callback and firing it:

| Context | Storing a capturing lambda | Storing an `AnyClosureAction` |
|---|---:|---:|
| `this` | 49.4 ns, 64 B | 39.7 ns, 0 B |
| `int` | 65.2 ns, 88 B | 35.0 ns, 0 B |

Building a callback and handing it to a method (`CallbackBenchmarks`), and
calling one that already exists (`InvocationBenchmarks`):

| Method               | Build and pass | Call existing | Allocated |
|----------------------|---------------:|--------------:|----------:|
| CapturingLambda      |        43.8 ns |        0.4 ns |      88 B |
| ClosureFunc          |         1.8 ns |        0.2 ns |         - |
| AnyClosureFunc       |        15.6 ns |        3.6 ns |         - |
| AnonymousClosureFunc |        59.0 ns |       13.8 ns |         - |

Calling a stored `AnyClosureFunc` took 3.6 ns with an `int` context, 4.1 ns
with an 8-byte struct and 3.6 ns with a boxed context. A stored lambda or
typed closure costs almost nothing to call here, because the JIT inlines a
delegate whose target it has seen; `AnyClosure` calls through its invoker
instead, which also checks the types. Measured with BenchmarkDotNet 0.15.8
on .NET 10.0.16, Linux x64, 4 vCPU virtual machine; the timer rows are the mean of five launches.

### Anonymous closures

> [!WARNING]
> Everything in `Closures.Anonymous` is obsolete and will be removed in 2.0.
> Using it gives compiler warning CS0618. Use [`AnyClosure`](#anyclosure) or a
> typed closure instead:

| Obsolete | Replacement |
|---|---|
| `AnonymousClosureAction`, `AnonymousClosureAction<TArg>` | `AnyClosureAction`, `AnyClosureAction<TArg>` |
| `AnonymousClosureFunc<TReturn>`, `AnonymousClosureFunc<TArg, TReturn>` | `AnyClosureFunc<TResult>`, `AnyClosureFunc<TArg, TResult>` |
| `AnonymousClosure`, `IAnonymousClosure` | The `AnyClosure` type with the right signature |
| Delegates that take their argument by `ref` | A typed closure such as `ClosureRefAction<TContext, TArg>`; `AnyClosure` does not take them |
| `MutatingBehaviour`, mutating contexts | A mutating typed closure, or an object as the context |
| `AsAnonymous`, `AsAnonymousAction`, `AsAnonymousFunc` | `AnyClosure.Action` or `AnyClosure.Func` |
| `AsClosureAction` and the other conversions back | None. Keep the typed closure |
| `TryInvoke`, `Result`, `Result<T>`, `ExceptionHandlingPolicy` | None needed. The compiler checks the signature; use `try`/`catch` for the delegate's own exceptions |
| `AnonymousValue`, `AnonymousInvokers`, `AnonymousClosureUtil` | None |

Anonymous closures provide a type-erased, flexible way to store and invoke closures (delegates with captured context) without knowing the exact context or delegate type at compile time. They are useful when you need to work with closures in a generic or dynamic fashion, such as storing heterogeneous closures in collections, passing them through APIs, or bridging between different closure types.

Anonymous closures encapsulate:
- A delegate (action or function, with or without arguments)
- An `AnonymousValue` context (a type-erased container for any value or reference type)
- A `MutatingBehaviour` (controls whether the context is mutated or reset after invocation)

#### Types

- `AnonymousClosure`: The core type-erased closure struct. It can represent any closure (action or function, with or without arguments or return value). It exposes generic `Invoke` and `TryInvoke` methods for all supported delegate signatures.
- `AnonymousClosureAction`: Represents an anonymous closure for a delegate with no arguments and no return value (action).
- `AnonymousClosureAction<TArg>`: Represents an anonymous closure for a delegate with a single argument and no return value.
- `AnonymousClosureFunc<TReturn>`: Represents an anonymous closure for a delegate with no arguments and a return value.
- `AnonymousClosureFunc<TArg, TReturn>`: Represents an anonymous closure for a delegate with a single argument and a return value.

All anonymous closure types implement the `IAnonymousClosure` interface, which provides access to the context, delegate, and mutating behaviour, as well as:
- `Is<TClosureType>()`: Checks if the anonymous closure can be converted to a specific strongly-typed closure type.
- `InvokableAs<TDelegate>()`: Checks if the anonymous closure can be invoked as if it was a delegate of type `TDelegate`.

#### Mutating Behaviour

The `MutatingBehaviour` enum controls whether the context is mutated (`Mutate`) or reset (`Reset`) after invocation. This allows you to choose between closures that modify their captured context (like mutating closures) and those that do not.

#### Usage

You can create anonymous closures using the static factory methods on `AnonymousClosure`, such as:

```csharp
// Create an anonymous action closure
var anonAction = AnonymousClosure.Action(AnonymousValue.From(42), (int ctx) => Console.WriteLine(ctx));

// Create an anonymous function closure with a return value
var anonFunc = AnonymousClosure.Func<int>(AnonymousValue.From("hello"), (string ctx) => ctx.Length);

// Create an anonymous closure from a strongly-typed closure
var closure = Closure.Action(100, (int ctx) => Console.WriteLine(ctx));
AnonymousClosure anon = closure.AsAnonymous();
```

You can invoke anonymous closures using their `Invoke` or `TryInvoke` methods. The `TryInvoke` methods return a `Result` or `Result<T>` indicating success or failure, and allow you to specify an `ExceptionHandlingPolicy` to control how exceptions are handled.

```csharp
var result = anonFunc.TryInvoke(ExceptionHandlingPolicy.HandleExpected); // Returns Result<int>
if (result.IsSuccess) {
    Console.WriteLine(result.Value);
}
else {
    Console.WriteLine($"Exception during: {result.Exception}");
}
```

If invoking an anonymous closure as if it was a delegate type that it isn't, 
it will throw unless you use the TryInvoke methods which will return a `Result` indicating success or failure.
The result will also contain the exception if the invocation fails and return value if invoking a func successfully.
An exception thrown by the delegate itself is your own error, not a wrong call, so `TryInvoke` rethrows it
unless you pass `ExceptionHandlingPolicy.HandleAll`.

#### Type Checking and Invocation

You can use `Is<TClosureType>()` to check if an anonymous closure can be converted to a specific strongly-typed closure type, and then convert it back using the appropriate extension method:

You can use `InvokableAs<TDelegate>()` to check if an anonymous closure can be invoked as if it was a specific delegate type.

Anonymous closures can be converted back to strongly-typed closures (if the types match) using extension methods such as `AsClosureAction<TContext>()` or `AsClosureFunc<TContext, TResult>()`.

Example:

```csharp
// Store different closures in a single list
var list = new List<AnonymousClosure>();
list.Add(Closure.Action(1, (int ctx) => Console.WriteLine(ctx)).AsAnonymous());
list.Add(Closure.Func("abc", (string ctx) => ctx.Length).AsAnonymous());

foreach (var anon in list) {
    if (anon.InvokableAs<Func<int>>())
        Console.WriteLine(anon.Invoke<int>());
    else if (anon.InvokableAs<Action>())
        anon.Invoke();
}

// Example: Checking type and converting back to a strongly-typed closure
var anonClosure = Closure.Func("hello", (string ctx) => ctx.Length).AsAnonymous();
if (anonClosure.Is<ClosureFunc<string, int>>()) {
    var typed = anonClosure.AsClosureFunc<string, int>();
    Console.WriteLine(typed.Invoke()); // Output: 5
}
```

#### Remarks

- Anonymous closures are type-erased and do not enforce type safety at compile time. You must ensure that the delegate and context types are compatible when converting or invoking.
- Useful for storing closures of different types in a single collection, or for APIs that need to accept arbitrary closures.

With the flexibility comes some performance overhead compared to strongly-typed closures, so use them judiciously in performance-critical scenarios.
If possible converting back to strongly-typed closures is recommended.

Building a callback and handing it to a method (`CallbackBenchmarks`), and
calling one that already exists (`InvocationBenchmarks`):

| Method                | Build and pass | Call existing | Allocated |
|-----------------------|---------------:|--------------:|----------:|
| CapturingLambda       |        43.0 ns |        0.3 ns |      88 B |
| ClosureFunc           |         2.3 ns |        0.4 ns |         - |
| AnonymousClosureFunc  |        68.0 ns |       11.7 ns |         - |

An anonymous closure with a context that is not a primitive (an enum or
your own struct) boxes it: 24 B for a two-`int` struct, once when created
and again on every call of a mutating closure.

### Custom Closure
You can use `Closure.Custom<TContext, TDelegate>(TContext, TDelegate)` to create a closure with a custom delegate type.
This allows you to define your own delegate type and use it with the closure.
However, you must call the delegate manually using the `Delegate` property and pass the context and arguments as needed.
Essentially this just wraps the delegate and context in a struct, allowing you to use any delegate type with the closure.
```csharp
var customClosure = Closure.Custom<int, CustomDelegate>(100, 
    (int context, string message, ref int mutatableInt) => {
    Console.WriteLine($"Context: {context}, message: {message}, mutatableInt: {mutatableInt}");
    mutatableInt = context;
});
    
int mutatableInt = 1;
customClosure.Delegate.Invoke(customClosure.Context, "Hello World!", ref mutatableInt); 
    // Output: Context: 100, message: Hello World!, mutatableInt: 1
    
Console.WriteLine(mutatableInt); // Output: 100

delegate void CustomDelegate(int context, string message, ref int mutatableInt);
```

## Converting to delegates

Many methods only take an `Action` or `Func`. Which conversion to use depends on when the
method calls the delegate:

| The method calls the delegate | Use | Allocates per call |
|-------------------------------|-----|--------------------|
| Before it returns | [`Scoped`](#passing-a-closure-without-allocating), or [`UseScoped`](#when-scoped-does-not-work) where `Scoped` gives an error | No |
| Exactly once, later, on any thread | [`Once`](#passing-a-closure-that-is-called-once-later) | No |
| Many times, or you need to unsubscribe | [`ClosureActionSlot`](#reusing-one-delegate-for-many-calls) | No, only the slot itself |
| Many times, with a different context per use | [`ClosureActionMap`](#one-delegate-for-each-key), when the contexts come back | Rarely: the first use of each key, and the next one after a garbage collection if nothing held the delegate |
| You don't know | [`ToAction` / `ToFunc`](#converting-to-a-new-delegate) | Yes, but always safe |

### Converting to a new delegate

`ToAction()` and `ToFunc()` create an ordinary delegate that you can store and call any
number of times. Every call allocates, about as much as a lambda that captures the context:

```csharp
var closure = Closure.Action(42, (int ctx) => Console.WriteLine(ctx));
Action action = closure.ToAction();
action.Invoke(); // Output: 42

var closureFunc = Closure.Func("abc", (string ctx) => ctx.Length);
Func<int> func = closureFunc.ToFunc();
Console.WriteLine(func.Invoke()); // Output: 3

// You can also convert closures with arguments:
var closureWithArg = Closure.Action(10, (int ctx, int arg) => 
    Console.WriteLine($"Context: {ctx}, Arg: {arg}"));

Action<int> actionWithArg = closureWithArg.ToAction();
actionWithArg.Invoke(5); // Output: Context: 10, Arg: 5
```

> **`AsAction()` and `AsFunc()` are obsolete** and will be removed in 2.0. They keep every
> converted closure in memory until `ClosureManager.ClearCache()` is called. Pick a
> replacement from the table above. In particular, `event -= closure.AsAction()` worked only
> because of that cache. `event -= closure.ToAction()` compiles but removes nothing, because
> each call returns a new delegate; use a `ClosureActionSlot` or a `ClosureActionMap` there.

### Passing a closure without allocating

Use `Scoped` when a method takes a plain delegate and calls it before returning, such as
`List<T>.ForEach`. Write it directly as the argument. Nothing is allocated after the first
use, even with a different context on every call:

```csharp
void DamageAll(List<Enemy> enemies, int damage) =>
    enemies.ForEach(Closure.Action(damage, static (int damage, Enemy enemy) => enemy.Health -= damage).Scoped());

int RemoveWeak(List<Enemy> enemies, int threshold) =>
    enemies.RemoveAll(Closure.Func(threshold, static (int threshold, Enemy enemy) => enemy.Health < threshold).Scoped());
```

No method accepts what `Scoped()` returns. A source generator in this package adds the
missing overload to your project: it borrows a delegate from a pool, calls the real method,
and takes the delegate back. It works for any delegate type with at most one argument, such
as the `Predicate<T>` that `RemoveAll` takes.

**Do not use it** when the method keeps the delegate and calls it later: events, timers,
`async` methods, or anything else that stores it. If it is called exactly once, use
[`Once`](#passing-a-closure-that-is-called-once-later) instead. The delegate object is
reused, so a call after the method has returned throws `ObjectDisposedException` at first,
but silently runs a *different* closure once the object has been lent out again.

### When Scoped does not work

Some methods cannot be given an extra overload. You then get error `CLOSURES001` with the
reason. This happens for:

- static methods, such as `Parallel.For`, and constructors
- generic methods, including most of LINQ; read [Lazy LINQ and async methods](#lazy-linq-and-async-methods) first
- calls without a receiver; write `this.Method(...)` instead
- methods or types that are `private` or `protected`
- methods on a struct that is not `readonly`
- types that contain a type parameter of the surrounding class or method
- types declared `file`

You also get it when a variable or a conditional expression is the argument and no overload
for it exists. Write `closure.Scoped()` directly as the argument there.

If a closure's own lambda contains another `.Scoped()` call, the compiler may not be able to
infer the closure's types. Write them out, for example `Closure.Func<int, Enemy, bool>(...)`.

Use `UseScoped` in these cases, if the method calls the delegate before it returns. It lends
the delegate to a callback and takes it back when the callback returns:

```csharp
void ApplyGain(float[] samples, float gain) {
    Closure.Action((samples, gain), static ((float[] samples, float gain) context, int i) => context.samples[i] *= context.gain)
        .UseScoped(samples.Length, static (length, body) => Parallel.For(0, length, body));
}
```

The first argument is passed on to your callback, so the callback can be `static` and
captures nothing. `UseScoped` returns whatever the callback returns:

```csharp
int GetPrice(ConcurrentDictionary<int, int> prices, int itemId, int basePrice) =>
    Closure.Func(basePrice, static (int basePrice, int itemId) => basePrice * itemId)
        .UseScoped((prices, itemId), static (args, calculate) => args.prices.GetOrAdd(args.itemId, calculate));
```

`UseScoped` works with `ClosureAction` and `ClosureFunc`, with or without an argument.
The delegate is always an `Action` or `Func`. Converting it to another delegate type, such
as the `Predicate<T>` that `List<T>.RemoveAll` takes, allocates a new delegate.

The same limit applies as for `Scoped`: the delegate must not be used after the callback returns.
A late call throws `ObjectDisposedException` or silently runs a *different* closure.

#### Lazy LINQ and async methods

**Do not return a lazy LINQ query from `UseScoped`.** `Where`, `Select`, `OrderBy` and
LINQ's other lazy operators do not call the delegate until you read the result, and by then
`UseScoped` has taken it back. Read the result inside the callback, for example with
`ToArray()` or `Count()`:

```csharp
int[] Above(int[] numbers, int limit) =>
    Closure.Func(limit, static (int limit, int number) => number > limit)
        .UseScoped(numbers, static (numbers, isAbove) => numbers.Where(isAbove).ToArray());
```

To return the query itself, use `ToFunc()`, which creates a delegate that stays valid:

```csharp
IEnumerable<int> LazyAbove(int[] numbers, int limit) =>
    numbers.Where(Closure.Func(limit, static (int limit, int number) => number > limit).ToFunc());
```

The same goes for `async` callbacks and for methods that return a `Task`, unless they call the
delegate before they return: an `async` method returns at the first `await` that has to wait,
and may call the delegate after that. Awaiting the task that
`UseScoped` returns does not help. Use `ToAction()` or `ToFunc()` there as well.

### Passing a closure that is called once, later

Use `Once` when a method stores the delegate and calls it **exactly once**, such as a
completion callback. The call may come at any time and on any thread. For example, Unity
raises `AsyncOperation.completed` once per operation:

```csharp
void LoadLevel(AsyncOperation operation, string level) {
    operation.completed += Closure.Action(
        (loader: this, level),
        static ((LevelLoader loader, string level) context, AsyncOperation _) =>
            context.loader.CurrentLevel = context.level
    ).Once();
}
```

The delegate object goes back for reuse at the start of its call, so creating one stops
allocating once earlier ones have been called. A delegate that is never called is garbage
collected as usual.

**Do not use it** when the delegate can be called more than once, such as for a repeating
event; use a [`ClosureActionSlot`](#reusing-one-delegate-for-many-calls) instead. As with `Scoped`,
an extra call throws `ObjectDisposedException` at first, but silently runs a *different*
closure once the delegate object has been reused. For the same reason, do not unsubscribe
with a `Once` delegate after it has been called.

### Reusing one delegate for many calls

Use a `ClosureActionSlot` when the delegate is called many times, or when you need to unsubscribe
it. You create the slot once and keep it, for example in a field. Its delegate is always the
same object, so `-=` removes what `+=` added, and you can change the context without
allocating:

```csharp
class HealthBar {
    readonly ClosureActionSlot<(HealthBar bar, int max), int> onHealthChanged;
    public string Text = "";

    public HealthBar() => onHealthChanged = new(Closure.Action(
        (bar: this, max: 100),
        static ((HealthBar bar, int max) context, int health) =>
            context.bar.Text = $"{health}/{context.max}"));

    public void Show(Player player) => player.HealthChanged += onHealthChanged.Action;
    public void Hide(Player player) => player.HealthChanged -= onHealthChanged.Action;
    public void SetMax(int max) => onHealthChanged.Context = (this, max);
}
```

For closures that return a value, use `ClosureFuncSlot` and its `Func` property.

Each slot has one context, shared by every place its delegate was passed to. Changing it
also affects calls that have not happened yet. **Do not use one slot** for several pending
calls that each need their own context; create a slot for each, use `Once`, or use a
[`ClosureActionMap`](#one-delegate-for-each-key). Access is not synchronized, so do not set the
context while another thread may be calling the delegate.

### One delegate for each key

Use a `ClosureActionMap` when one owner handles events of many objects and the handler needs to
know which object it was. You declare the callback once, and the map gives each object, the
key, its own delegate:

```csharp
class Inventory {
    readonly List<Item> items = new();
    readonly ClosureActionMap<Inventory, Item> onDisposed;

    public Inventory() =>
        onDisposed = new(this, static (inventory, item) => inventory.Remove(item));

    public void Add(Item item) {
        items.Add(item);
        item.Disposed += onDisposed[item];
    }

    public void Remove(Item item) {
        items.Remove(item);
        item.Disposed -= onDisposed[item]; // The same delegate that += added.
    }
}
```

For delegates that take an argument, use `ClosureActionMap<TContext, TKey, TArg>`. For
delegates that return a value, use `ClosureFuncMap`.

- **Keep the map in a field.** A new map gives different delegates, so `-=` with one removes
  nothing.
- **Create it in the constructor**, or in `Awake` for a `MonoBehaviour`: C# does not allow
  `this` in a field initializer.
- **It pays off when keys come back**, such as pooled objects. The first use of a key allocates
  about 200 B on .NET 10, twice as much as a capturing lambda, and later uses normally allocate
  nothing. For keys that never come back, use `ToAction`.
- **A garbage collection drops delegates that nothing holds.** A key that is not subscribed
  during a collection allocates once more at its next use, about 100 B. A subscribed handler
  stays the same delegate, so `-=` always removes it.
- **One map per short-lived object can cost more than it saves.** Creating a map takes about
  370 B and 2 µs on .NET 10, as much as several capturing lambdas.
- **There is nothing to release.** The map does not keep its keys alive, and a key does not keep
  the map or its context alive. Keys must be objects and are compared by reference, even when
  they override `Equals`.
- **The event itself can still allocate.** Adding a handler to an event that already has one
  allocates in C#, whichever delegate you add.

A delegate is never reused for another key, so it is safe to call it at any time, any number of
times and from any thread. A late call can still reach an object that has been recycled in
the meantime: if the same owner uses the object again, a call from its earlier life runs with
the right owner and object, but too late.

`RecurringKeyBenchmarks` subscribes, raises the event and unsubscribes for 1,000 objects that
come back, and gives these times per object:

| Method          | Mean   | Allocated |
|-----------------|-------:|----------:|
| CapturingLambda |  85 ns |      96 B |
| ToAction        |  91 ns |     104 B |
| Map             | 100 ns |         - |
| SlotPerItem     |  51 ns |         - |

These are rough numbers from a short run (.NET 10); the first three are within the noise of
each other. `SlotPerItem` is described [below](#when-a-pooled-object-has-one-owner-at-a-time).

#### When the context is `this`

You need no closure when the handler only needs its own object. Cache the delegate in a field:

```csharp
class Door {
    Action? onOpened;

    public void Watch(Lock l) => l.Opened += onOpened ??= HandleOpened;
    public void Unwatch(Lock l) => l.Opened -= onOpened ??= HandleOpened;

    void HandleOpened() { /* ... */ }
}
```

`MemberwiseClone` copies the field too, and the copied delegate still calls the original
object. If the type can be cloned, check that the delegate belongs to the current object:

```csharp
Action OnOpened => ReferenceEquals(onOpened?.Target, this) ? onOpened! : onOpened = HandleOpened;
```

#### When a pooled object has one owner at a time

If you can add a field to the pooled object, store a `ClosureActionSlot` in it. That is
faster than a map:

```csharp
class Bullet {
    readonly ClosureActionSlot<(Gun? gun, Bullet? bullet)> onHit = new(Closure.Action(
        default((Gun? gun, Bullet? bullet)),
        static ((Gun? gun, Bullet? bullet) context) => context.gun?.Reclaim(context.bullet!)));

    public event Action? Hit;

    public void Fire(Gun gun) {
        onHit.Context = (gun, this);
        Hit += onHit.Action;
    }

    public void Recycle() {
        Hit -= onHit.Action;
        onHit.Context = default; // Do not keep the gun in memory.
    }

    public void RaiseHit() => Hit?.Invoke();
}
```

The slot serves **one owner at a time**, because it has one context. A late call sees the
newest context, so it can reach the next owner. Use a map when several owners need the same
object, or when a late call must keep its own context.

### Warnings about late calls

The package warns with `CLOSURES002` when a delegate from `Scoped` or `UseScoped` will probably
be called too late. It looks at the type the method or the `UseScoped` callback returns. A
`Task`, `ValueTask`, `IEnumerable`, `IEnumerator`, `IQueryable`, `IOrderedEnumerable`,
`IAsyncEnumerable` or `IAsyncEnumerator` usually still needs the delegate afterwards. An
`async void` callback gets the warning too.

```csharp
// CLOSURES002: Where calls the delegate when the result is enumerated, after UseScoped has returned.
var lazy = closure.UseScoped(enemies, static (enemies, isWeak) => enemies.Where(isWeak));

// Fine: ToList calls it inside the callback.
var weak = closure.UseScoped(enemies, static (enemies, isWeak) => enemies.Where(isWeak).ToList());
```

If you cannot finish the work inside the callback, pass `closure.Once()` when the delegate is
called exactly once, or `closure.ToAction()` or `closure.ToFunc()` otherwise.

If you know that the method calls the delegate only before it returns, turn the warning off there:

```csharp
#pragma warning disable CLOSURES002 // Load calls the filter before its first await.
await assets.Load(closure.Scoped());
#pragma warning restore CLOSURES002
```

No warning does not mean the call is safe: a method that stores the delegate and returns
`void` looks like any other. Use `DetectLateCalls` to find those.

### Finding delegates that are called too late

If you are not sure how a method uses a delegate from `Scoped`, `UseScoped` or `Once`, turn on
`DetectLateCalls` at startup in development builds. Delegates are then never reused, so
every late or repeated call throws. Each use allocates while it is on, so leave it off in
release builds:

```csharp
#if DEBUG
ClosureManager.DetectLateCalls = true;
#endif
```

## Cache Management

The `ClosureManager` class provides a static method `ClearCache()` that clears all internal caches used by the Closures system.
This can help reduce memory usage in scenarios where many closures, invokers and delegate conversions have been cached but are no longer relevant.

For example, in a video game, you might want to call `ClosureManager.ClearCache()` during a major loading screen or scene transition, 
when much of the code and its associated closures are about to change.

```csharp
// Clear all closure-related caches to free up memory
ClosureManager.ClearCache();
```

## Closure Types
Closures are categorized into several types based on their functionality and usage patterns. 
Below is a summary of the different closure types:

### Action Closures
- `ClosureAction<TContext>`: Captures a context of type `TContext` and invokes an action with that context.
   <br><br>
- `ClosureAction<TContext, TArg>`: Captures a context of type `TContext` and invokes an action with an argument of type `TArg`.
   <br><br>
- `ClosureRefAction<TContext, TArg>`: Captures a context of type `TContext` and invokes an action with a ref argument of type `TArg`.
   <br><br>
- `MutatingClosureAction<TContext>`: Captures a context of type `TContext` by value and invokes a ref action that can mutate the stored context.
  <br><br>
- `MutatingClosureAction<TContext, TArg>`: Captures a context of type `TContext` by value and invokes an action with an argument, allowing mutation of the stored context.
  <br><br>
- `MutatingClosureRefAction<TContext, TArg>`: Captures a context of type `TContext` by value and invokes a ref action with a ref argument, allowing mutation of both context and argument.
  <br><br>
- `RefClosureAction<TContext>`: Captures a reference to a context variable of type `TContext` and invokes a ref action, mutating the original variable.
  <br><br>
- `RefClosureAction<TContext, TArg>`: Captures a reference to a context variable and invokes an action with an argument, mutating the original variable.
  <br><br>
- `RefClosureRefAction<TContext, TArg>`: Captures a reference to a context variable and invokes a ref action with a ref argument, mutating both.

### Function Closures
- `ClosureFunc<TContext, TResult>`: Captures a context of type `TContext` and invokes a function returning `TResult`.
  <br><br>
- `ClosureFunc<TContext, TArg, TResult>`: Captures a context of type `TContext` and invokes a function with an argument, returning `TResult`.
  <br><br>
- `ClosureRefFunc<TContext, TArg, TResult>`: Captures a context of type `TContext` and invokes a function with a ref argument, returning `TResult`.
  <br><br>
- `MutatingClosureFunc<TContext, TResult>`: Captures a context of type `TContext` by value and invokes a ref function, allowing mutation of the stored context.
  <br><br>
- `MutatingClosureFunc<TContext, TArg, TResult>`: Captures a context of type `TContext` by value and invokes a function with an argument, allowing mutation of the stored context.
  <br><br>
- `MutatingClosureRefFunc<TContext, TArg, TResult>`: Captures a context of type `TContext` by value and invokes a ref function with a ref argument, allowing mutation of both context and argument.
  <br><br>
- `RefClosureFunc<TContext, TResult>`: Captures a reference to a context variable and invokes a ref function, mutating the original variable.
  <br><br>
- `RefClosureFunc<TContext, TArg, TResult>`: Captures a reference to a context variable and invokes a function with an argument, mutating the original variable.
  <br><br>
- `RefClosureRefFunc<TContext, TArg, TResult>`: Captures a reference to a context variable and invokes a ref function with a ref argument, mutating both.

### AnyClosure
- `AnyClosureAction`: Hides the type of its context and invokes an action with it.
  <br><br>
- `AnyClosureAction<TArg>`: Hides the type of its context and invokes an action with it and an argument of type `TArg`.
  <br><br>
- `AnyClosureFunc<TResult>`: Hides the type of its context and invokes a function with it, returning `TResult`.
  <br><br>
- `AnyClosureFunc<TArg, TResult>`: Hides the type of its context and invokes a function with it and an argument, returning `TResult`.

### Anonymous Closures
Obsolete, and removed in 2.0. Use the [AnyClosure](#anyclosure) types or a typed closure
instead; see [Anonymous closures](#anonymous-closures) for what replaces each type.

- `AnonymousClosure`: Represents an anonymous closure that can be used with any delegate type.
<br><br>
- `AnonymousClosureAction`: Represents an anonymous closure that can be used with a delegate without a return type.
<br><br>
- `AnonymousClosureAction<TArg>`: Represents an anonymous closure that can be used with a delegate that has an argument without a return type.
<br><br>
- `AnonymousClosureFunc<TReturn>`: Represents an anonymous closure that can be used with a delegate with a return type.
<br><br>
- `AnonymousClosureFunc<TArg, TReturn>`: Represents an anonymous closure that can be used with a delegate that has an argument with a return type.


### Custom Closure
- `CustomClosure<TContext, TDelegate>`: Represents a custom closure that can be used with any delegate type, allowing you to define your own delegate and use it with the closure.

## Example scenarios

### Unexpected value captured by closure

When creating delegates that capture values, it's important to understand how variable capture works in C#.
When a lambda uses a local variable or parameter from the outside scope, the compiler moves that variable into an object on the heap,
which the lambda and the surrounding code share.
This not only means a heap allocation for the captured variable,
but also that the lambda sees the variable itself, not a copy of the value it had when the lambda was created.
If you create an action inside a loop like below it may lead to unexpected behaviour.

The following code might not work as expected:
```csharp
List<Action> actions = new List<Action>();

for (int i = 0; i < 3; i++) {
    var action = new Action(() => Console.WriteLine($"{i}"));
    actions.Add(action);
}

foreach (var action in actions) {
    action.Invoke(); // Output: 3, 3, 3
}
```
You would see the output as `3, 3, 3`
because the variable `i` is captured by reference,
and by the time the actions are invoked,
`i` has already reached its final value of `3`.

To fix this, you can capture the current value of `i` in a separate variable in each iteration:
```csharp
List<Action> actions = new List<Action>();

for (int i = 0; i < 3; i++) {
    var tempI = i; // Capture the current value of i
    var action = new Action(() => Console.WriteLine($"{tempI}"));
    actions.Add(action);
}

foreach (var action in actions) {
    action.Invoke(); // Output: 0, 1, 2
}
```
You would see the output as `0, 1, 2` Though this works, it still allows `tempI` to be captured by the lambda escaping its scope,
creating a heap allocation.

To avoid this, you can use `Closure` structs:
```csharp
List<ClosureAction<int>> actions = new List<ClosureAction<int>>();

for (int i = 0; i < 3; i++) {
    // Create a closure that captures the current value of i
    var action = Closure.Action(i, (context) => Console.WriteLine($"{context}"));
    actions.Add(action);
}

foreach (var action in actions) {
    action.Invoke(); // Output: 0, 1, 2
}
```
This way, you avoid unnecessary heap allocations when capturing variables,
which in turn reduces garbage collection.

This is especially beneficial in performance-critical scenarios, such as game development,
where minimizing allocations and maximizing efficiency is crucial.

### Callback with context
In scenarios where you need to pass a callback to a method that requires a context, closures can be particularly useful.
You can create a closure that captures the context and lend it to the method as a delegate with `Scoped`.
This allows you to avoid heap allocations and maintain stable performance without gc spikes.

```csharp
public class Bullet {
    public void Fire(Vector3 direction, Action<int> onHit) {
        // Simulate a hit and invoke the callback with the hit damage
        int damage = 10; // Example damage value
        onHit.Invoke(damage);
    }
}

public class Gun {
    int totalDamageDealt;

    public void Fire(Bullet bullet) {
        // Capture this as context and add the damage to the total
        bullet.Fire(
            transform.forward,
            Closure.Action(this, static (Gun gun, int damage) => gun.totalDamageDealt += damage).Scoped()
        );
    }
}
```

`Bullet.Fire` calls the delegate before it returns, so `Scoped` fits. If it kept the delegate and called it
when the bullet hits something later, `Once` would be the right choice.

This way, you can pass the closure as a delegate to the `Fire` method of the `Bullet` class,
capturing the context of the `Gun` instance allowing for modification of its state without unnecessary heap allocations.

## Unity
Install the `Closures` NuGet package with [NuGetForUnity](https://github.com/GlitchEnzo/NuGetForUnity):

1. Install NuGetForUnity by following the instructions in its README.
2. Open **NuGet > Manage NuGet Packages**.
3. Search for "Closures" and click **Install**.

NuGetForUnity picks the .NET Standard 2.1 build on Unity 2021.2 or later, and the .NET Standard 2.0 build on the earlier Unity versions it supports.

`Scoped` uses a source generator, which NuGetForUnity sets up for you. It has been tested in the Unity 6000.3 and
6000.7 Editors. Where the generator does not run, use `UseScoped` instead.

Ref closures are not available in Unity, as they require .NET 9 or later.

> **Note:** The git URL install (`https://github.com/Hissal/Closures.git?path=Closures.Unity/Assets/Closures`) is no longer available.
> If you installed Closures that way, remove that package from the Unity Package Manager and install it with NuGetForUnity instead.

## License
This project is licensed under the MIT License.