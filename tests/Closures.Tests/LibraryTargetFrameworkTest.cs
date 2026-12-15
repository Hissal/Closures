using System.Reflection;
using System.Runtime.Versioning;
using Closures;

namespace ClosureTests;

/// <summary>
/// The tests build against one library target, chosen by the
/// ClosuresTargetFramework MSBuild property, which also writes the
/// expected framework name into this assembly's metadata. This guards
/// against a run silently testing a different build of the library.
/// </summary>
[TestFixture]
public class LibraryTargetFrameworkTest {
    [Test]
    public void LoadedLibrary_IsTheSelectedTargetFramework() {
        string? expected = typeof(LibraryTargetFrameworkTest).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(attribute => attribute.Key == "ClosuresFrameworkName")?.Value;
        string? actual = typeof(Closure).Assembly
            .GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;

        Assert.Multiple(() => {
            Assert.That(expected, Is.Not.Null.And.Not.Empty, "The test project did not record the selected library build.");
            Assert.That(actual, Is.EqualTo(expected), "The loaded Closures.dll is not the selected library build.");
        });
    }
}