using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(AnyClosure))]
public sealed class AnyClosureEdgeCases {
    [Test]
    public void DefaultValue_Invoke_Throws() {
        Assert.Multiple(() => {
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureAction).Invoke());
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureAction<int>).Invoke(1));
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureFunc<int>).Invoke());
            Assert.Throws<InvalidOperationException>(() => default(AnyClosureFunc<int, int>).Invoke(1));
        });
    }

    [Test]
    public void NullDelegate_Invoke_Throws() {
        Assert.Multiple(() => {
            Assert.Throws<InvalidOperationException>(() => AnyClosure.Action(1, (Action<int>)null!).Invoke());
            Assert.Throws<InvalidOperationException>(() => AnyClosure.Action(1, (Action<int, int>)null!).Invoke(1));
            Assert.Throws<InvalidOperationException>(() => AnyClosure.Func(1, (Func<int, int>)null!).Invoke());
            Assert.Throws<InvalidOperationException>(() => AnyClosure.Func(1, (Func<int, int, int>)null!).Invoke(1));
        });
    }

    [Test]
    public void NullContext_Invoke_DoesNotThrow() {
        Assert.Multiple(() => {
            Assert.DoesNotThrow(() => AnyClosure.Action<string?>(null, static _ => { }).Invoke());
            Assert.DoesNotThrow(() => AnyClosure.Action<string?, int>(null, static (_, _) => { }).Invoke(1));
            Assert.DoesNotThrow(() => AnyClosure.Func<string?, int>(null, static _ => 0).Invoke());
            Assert.DoesNotThrow(() => AnyClosure.Func<string?, int, int>(null, static (_, _) => 0).Invoke(1));
        });
    }

    [Test]
    public void NullArgument_Invoke_PassesNull() {
        string? received = "not called";
        AnyClosure.Action(1, (int _, string? arg) => received = arg).Invoke(null);

        Assert.Multiple(() => {
            Assert.That(received, Is.Null, "Action with arg");
            Assert.That(AnyClosure.Func(1, static (int _, string? arg) => arg is null).Invoke(null), Is.True, "Func with arg");
        });
    }

    [Test]
    public void ExceptionDuringInvocation_Throws() {
        Assert.Multiple(() => {
            Assert.Throws<InvalidTimeZoneException>(() => AnyClosure.Action(1, static (int _) => throw new InvalidTimeZoneException()).Invoke());
            Assert.Throws<InvalidTimeZoneException>(() => AnyClosure.Action(1, static (int _, int _) => throw new InvalidTimeZoneException()).Invoke(1));
            Assert.Throws<InvalidTimeZoneException>(() => AnyClosure.Func<int, int>(1, static _ => throw new InvalidTimeZoneException()).Invoke());
            Assert.Throws<InvalidTimeZoneException>(() => AnyClosure.Func<int, int, int>(1, static (_, _) => throw new InvalidTimeZoneException()).Invoke(1));
        });
    }

    // Mixed-up parts, as a read torn by another thread's write can produce.

    [Test]
    public void DelegateOfAnotherContextType_Invoke_Throws() {
        var context = AnyContext.From("text");

        Assert.Multiple(() => {
            Assert.Throws<InvalidCastException>(() => new AnyClosureAction(
                AnyClosureAction.Invoker<string>.Instance, static (Version _) => { }, context).Invoke(), "Action");
            Assert.Throws<InvalidCastException>(() => new AnyClosureAction<int>(
                AnyClosureAction<int>.Invoker<string>.Instance, static (Version _, int _) => { }, context).Invoke(1), "Action with arg");
            Assert.Throws<InvalidCastException>(() => new AnyClosureFunc<int>(
                AnyClosureFunc<int>.Invoker<string>.Instance, static (Version _) => 0, context).Invoke(), "Func");
            Assert.Throws<InvalidCastException>(() => new AnyClosureFunc<int, int>(
                AnyClosureFunc<int, int>.Invoker<string>.Instance, static (Version _, int _) => 0, context).Invoke(1), "Func with arg");
        });
    }

    [Test]
    public void ReferenceContextOfAnotherType_Invoke_Throws() {
        var context = AnyContext.From("text");

        Assert.Multiple(() => {
            Assert.Throws<InvalidCastException>(() => new AnyClosureAction(
                AnyClosureAction.Invoker<Version>.Instance, static (Version _) => { }, context).Invoke(), "Action");
            Assert.Throws<InvalidCastException>(() => new AnyClosureAction<int>(
                AnyClosureAction<int>.Invoker<Version>.Instance, static (Version _, int _) => { }, context).Invoke(1), "Action with arg");
            Assert.Throws<InvalidCastException>(() => new AnyClosureFunc<int>(
                AnyClosureFunc<int>.Invoker<Version>.Instance, static (Version _) => 0, context).Invoke(), "Func");
            Assert.Throws<InvalidCastException>(() => new AnyClosureFunc<int, int>(
                AnyClosureFunc<int, int>.Invoker<Version>.Instance, static (Version _, int _) => 0, context).Invoke(1), "Func with arg");
        });
    }
}