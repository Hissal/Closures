using Closures;

// These tests cover AsAction and AsFunc until they are removed in 2.0.
#pragma warning disable CS0618

namespace ClosureTests;

[TestFixture]
[TestOf(typeof(ClosureExtensions))]
public class ClosureToDelegateConversionTest {
    // Action tests
    [Test]
    public void ClosureAction_AsAction() {
        int context = 10;
        int expected = 10;
        int calledWith = 0;
        
        var closure = Closure.Action(context, ctx => calledWith = ctx);
        
        Action action = closure.AsAction();
        action.Invoke();
        
        Assert.That(calledWith, Is.EqualTo(expected));
    }

    [Test]
    public void ClosureActionWithArg_AsAction() {
        int context = 20;
        int arg = 5;
        int expected = context + arg;
        int calledWith = 0;
        
        var closure = Closure.Action(context, (int ctx, int a) => calledWith = ctx + a);
        Action<int> action = closure.AsAction();
        action.Invoke(arg);
        
        Assert.That(calledWith, Is.EqualTo(expected));
    }
    
    // Func tests
    [Test]
    public void ClosureFunc_AsFunc() {
        int context = 15;
        int expected = 25;

        var closure = Closure.Func(context, ctx => ctx + 10);
        Func<int> func = closure.AsFunc();
        int result = func.Invoke();

        Assert.That(result, Is.EqualTo(expected));
    }

    [Test]
    public void ClosureFuncWithArg_AsFunc() {
        int context = 30;
        int arg = 10;
        int expected = context + arg;

        var closure = Closure.Func(context, (int ctx, int a) => ctx + a);
        Func<int, int> func = closure.AsFunc();
        int result = func.Invoke(arg);
        
        Assert.That(result, Is.EqualTo(expected));
    }

    // Cached conversions and context identity.
    // The conversions are cached, so converting an equal closure twice
    // returns the same delegate. A reference-type context must still be
    // matched by identity: two distinct objects that compare equal are
    // different contexts, and each delegate must see its own.

    /// <summary>A reference type with value equality and a mutable field.</summary>
    sealed record Counter {
        public int Value { get; set; }
    }

    [Test]
    public void ClosureAction_AsAction_EqualButDistinctContexts_EachDelegateSeesItsOwnContext() {
        var first = new Counter { Value = 1 };
        var second = new Counter { Value = 1 };
        Counter? seen = null;
        Action<Counter> record = ctx => seen = ctx;

        Closure.Action(first, record).AsAction();
        Action action = Closure.Action(second, record).AsAction();
        action.Invoke();

        Assert.That(seen, Is.SameAs(second));
    }

    [Test]
    public void ClosureActionWithArg_AsAction_EqualButDistinctContexts_EachDelegateSeesItsOwnContext() {
        var first = new Counter { Value = 2 };
        var second = new Counter { Value = 2 };
        Counter? seen = null;
        Action<Counter, int> record = (ctx, _) => seen = ctx;

        Closure.Action(first, record).AsAction();
        Action<int> action = Closure.Action(second, record).AsAction();
        action.Invoke(0);

        Assert.That(seen, Is.SameAs(second));
    }

    [Test]
    public void ClosureFunc_AsFunc_EqualButDistinctContexts_EachDelegateSeesItsOwnContext() {
        var first = new Counter { Value = 3 };
        var second = new Counter { Value = 3 };
        Func<Counter, Counter> identity = ctx => ctx;

        Closure.Func(first, identity).AsFunc();
        Func<Counter> func = Closure.Func(second, identity).AsFunc();

        Assert.That(func.Invoke(), Is.SameAs(second));
    }

    [Test]
    public void ClosureFuncWithArg_AsFunc_EqualButDistinctContexts_EachDelegateSeesItsOwnContext() {
        var first = new Counter { Value = 4 };
        var second = new Counter { Value = 4 };
        Func<Counter, int, Counter> identity = (ctx, _) => ctx;

        Closure.Func(first, identity).AsFunc();
        Func<int, Counter> func = Closure.Func(second, identity).AsFunc();

        Assert.That(func.Invoke(0), Is.SameAs(second));
    }

    [Test]
    public void ClosureAction_AsAction_SameContextObject_ReturnsSameDelegate() {
        var context = new Counter { Value = 5 };
        Action<Counter> action = _ => { };

        Action first = Closure.Action(context, action).AsAction();
        Action second = Closure.Action(context, action).AsAction();

        Assert.That(second, Is.SameAs(first), "Converting the same closure twice should reuse the cached delegate.");
    }

    [Test]
    public void ClosureAction_AsAction_EqualValueContexts_ReturnsSameDelegate() {
        Action<int> action = _ => { };

        Action first = Closure.Action(6, action).AsAction();
        Action second = Closure.Action(6, action).AsAction();

        Assert.That(second, Is.SameAs(first), "Equal value-type contexts are the same context, so the cached delegate is reused.");
    }
}
