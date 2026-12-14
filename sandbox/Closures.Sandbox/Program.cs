using Closures;

// Scratch space for trying out the library. Replace freely.

var greet = Closure.Action("sandbox", (string context) =>
    Console.WriteLine($"Hello from the {context}!"));

greet.Invoke();
