using Closures;
using ClosureSandbox;

// Scratch space for trying out the library. Replace freely.

var greet = Closure.Action("sandbox", (string context) =>
    Console.WriteLine($"Hello from the {context}!"));

greet.Invoke();

// Callbacks with different context types in one timer.
var timer = new ClosureTimer();
timer.Schedule(2f, "text", static (string s) => Console.WriteLine($"After 2: {s}"));
timer.Schedule(1f, 42, static (int i) => Console.WriteLine($"After 1: {i}"));
timer.Schedule(3f, (name: "tuple", count: 3), static ((string name, int count) t) => Console.WriteLine($"After 3: {t.name} x{t.count}"));

for (int second = 1; timer.Pending > 0; second++)
    timer.Advance(1f);
