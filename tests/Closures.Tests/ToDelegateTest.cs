using System.Reflection;
using System.Runtime.CompilerServices;
using Closures;

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(ClosureExtensions))]
public class ToDelegateTest {
    sealed class Counter {
        public int Value;
    }

    [Test]
    public void ClosureAction_ToAction_InvokesClosureEveryTime() {
        var counter = new Counter();
        Action action = Closure.Action(counter, static (Counter c) => { c.Value++; }).ToAction();

        action();
        action();

        Assert.That(counter.Value, Is.EqualTo(2));
    }

    [Test]
    public void ClosureActionWithArg_ToAction_InvokesClosureEveryTime() {
        var counter = new Counter();
        Action<int> action = Closure.Action(counter, static (Counter c, int arg) => { c.Value += arg; }).ToAction();

        action(3);
        action(4);

        Assert.That(counter.Value, Is.EqualTo(7));
    }

    [Test]
    public void ClosureFunc_ToFunc_InvokesClosureEveryTime() {
        Func<int> func = Closure.Func(21, static (int c) => c * 2).ToFunc();

        Assert.That((func(), func()), Is.EqualTo((42, 42)));
    }

    [Test]
    public void ClosureFuncWithArg_ToFunc_InvokesClosureEveryTime() {
        Func<int, int> func = Closure.Func(10, static (int c, int arg) => c + arg).ToFunc();

        Assert.That((func(1), func(2)), Is.EqualTo((11, 12)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static WeakReference ConvertWithNewContext() {
        var context = new Counter();
        Closure.Action(context, static (Counter c) => { c.Value++; }).ToAction()();
        return new WeakReference(context);
    }

    [Test]
    public void DroppedDelegate_DoesNotKeepContextAlive() {
        var context = ConvertWithNewContext();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

        Assert.That(context.IsAlive, Is.False, "The conversion should not be cached.");
    }

    [Test]
    public void ClosureWithoutDelegate_Throws() {
        Assert.That(() => default(ClosureAction<int>).ToAction(), Throws.ArgumentException.With.Property("ParamName").EqualTo("closure"));
        Assert.That(() => default(ClosureFunc<int, int, int>).ToFunc(), Throws.ArgumentException.With.Property("ParamName").EqualTo("closure"));
    }

    [Test]
    public void CachedConversions_AreObsolete_AsWarning() {
        var cached = typeof(ClosureExtensions).GetMethods().Where(method => method.Name is "AsAction" or "AsFunc").ToArray();

        Assert.That(cached, Has.Length.EqualTo(4));
        Assert.Multiple(() => {
            foreach (var method in cached) {
                var obsolete = method.GetCustomAttribute<ObsoleteAttribute>();
                Assert.That(obsolete?.Message, Does.Contain("removed in 2.0"), method.ToString());
                Assert.That(obsolete?.IsError, Is.False, method.ToString());
            }
        });
    }
}