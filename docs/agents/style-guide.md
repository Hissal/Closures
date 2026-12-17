# C# style guide

The coding guidance for this project's C#. Where `.editorconfig` and this guide disagree, `.editorconfig` wins.

- **Match what is here.** Follow the existing code and `.editorconfig`.
- **The language version is the limit.** Use language features up to the project's language version, counting the polyfills the project ships. A `netstandard2.0` target alone does not rule out records or `init` when the project ships their polyfills.
- **Microsoft's guidelines** set names and API shape: the .NET naming guidelines and the Framework Design Guidelines.
- **Honest nullable annotations.** A type is nullable exactly when the value can be null.
- **Await asynchronous work.** Leave `.Result` and `.Wait()` out.
- **`async void` only for event handlers.**
- **`ConfigureAwait(false)`** in library code.
- **Enumerate a sequence once.** When it is read more than once, materialise it (`ToList()`, `ToArray()`) before the first read.
- **Mutable state lives in instances.** Static fields hold only values that never change.
- **Fix a real nullable warning** at its cause, rather than silencing it with `!`.
- **Seal** every type that is not designed for inheritance.
