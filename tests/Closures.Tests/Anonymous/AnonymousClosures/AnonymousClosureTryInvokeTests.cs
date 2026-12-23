using Closures;
using Closures.Anonymous;

// These tests cover Closures.Anonymous until it is removed in 2.0.
#pragma warning disable CS0618

namespace ClosureTests.Anonymous.AnonymousClosures;

/// <summary>
/// How every TryInvoke overload treats an exception thrown by the
/// closure's own delegate, as opposed to a call with the wrong types.
/// Each case runs one overload with the given policy on a delegate that
/// throws an <see cref="ArgumentException"/>, the type HandleExpected
/// handles when a call has the wrong types, and returns IsSuccess.
/// </summary>
[TestFixture]
public class AnonymousClosureTryInvokeTests {
    delegate void NonGenericAction(int context);

    static ArgumentException UserError() => new("thrown by the delegate");

    static IEnumerable<TestCaseData> ThrowingDelegateCases() {
        var context = AnonymousValue.From(1);
        Action<int> action = _ => throw UserError();
        Action<int, int> actionWithArg = (_, _) => throw UserError();
        Func<int, int> func = _ => throw UserError();
        Func<int, int, int> funcWithArg = (_, _) => throw UserError();

        yield return Case("AnonymousClosure_Action", policy =>
            AnonymousClosure.Create(context, action).TryInvoke(policy).IsSuccess);
        yield return Case("AnonymousClosure_ActionWithArg", policy =>
            AnonymousClosure.Create(context, actionWithArg).TryInvoke(0, policy).IsSuccess);
        yield return Case("AnonymousClosure_ActionWithRefArg", policy => {
            int arg = 0;
            return AnonymousClosure.Create(context, actionWithArg).TryInvoke(ref arg, policy).IsSuccess;
        });
        yield return Case("AnonymousClosure_Func", policy =>
            AnonymousClosure.Create(context, func).TryInvoke<int>(policy).IsSuccess);
        yield return Case("AnonymousClosure_FuncWithArg", policy =>
            AnonymousClosure.Create(context, funcWithArg).TryInvoke<int, int>(0, policy).IsSuccess);
        yield return Case("AnonymousClosure_FuncWithRefArg", policy => {
            int arg = 0;
            return AnonymousClosure.Create(context, funcWithArg).TryInvoke<int, int>(ref arg, policy).IsSuccess;
        });

        yield return Case("AnonymousClosureAction", policy =>
            AnonymousClosure.Action(context, action).TryInvoke(policy).IsSuccess);
        yield return Case("AnonymousClosureActionWithArg", policy =>
            AnonymousClosure.Action<int>(context, actionWithArg).TryInvoke(0, policy).IsSuccess);
        yield return Case("AnonymousClosureActionWithArg_RefArg", policy => {
            int arg = 0;
            return AnonymousClosure.Action<int>(context, actionWithArg).TryInvoke(ref arg, policy).IsSuccess;
        });

        yield return Case("AnonymousClosureFunc_Result", policy =>
            AnonymousClosure.Func<int>(context, func).TryInvoke(policy).IsSuccess);
        yield return Case("AnonymousClosureFunc_Bool", policy =>
            AnonymousClosure.Func<int>(context, func).TryInvoke(out _, policy));
        yield return Case("AnonymousClosureFuncWithArg_Result", policy =>
            AnonymousClosure.Func<int, int>(context, funcWithArg).TryInvoke(0, policy).IsSuccess);
        yield return Case("AnonymousClosureFuncWithArg_Bool", policy =>
            AnonymousClosure.Func<int, int>(context, funcWithArg).TryInvoke(0, out _, policy));
        yield return Case("AnonymousClosureFuncWithArg_RefArg_Result", policy => {
            int arg = 0;
            return AnonymousClosure.Func<int, int>(context, funcWithArg).TryInvoke(ref arg, policy).IsSuccess;
        });
        yield return Case("AnonymousClosureFuncWithArg_RefArg_Bool", policy => {
            int arg = 0;
            return AnonymousClosure.Func<int, int>(context, funcWithArg).TryInvoke(ref arg, out _, policy);
        });

        static TestCaseData Case(string name, Func<ExceptionHandlingPolicy, bool> tryInvoke) =>
            new TestCaseData(tryInvoke).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(ThrowingDelegateCases))]
    public void TryInvoke_HandleExpected_RethrowsExceptionThrownByDelegate(Func<ExceptionHandlingPolicy, bool> tryInvoke) {
        var thrown = Assert.Throws<ArgumentException>(() => tryInvoke(ExceptionHandlingPolicy.HandleExpected));
        Assert.That(thrown!.Message, Does.StartWith("thrown by the delegate"));
    }

    [TestCaseSource(nameof(ThrowingDelegateCases))]
    public void TryInvoke_HandleAll_ReturnsFailure_ForExceptionThrownByDelegate(Func<ExceptionHandlingPolicy, bool> tryInvoke) {
        Assert.That(tryInvoke(ExceptionHandlingPolicy.HandleAll), Is.False);
    }

    [TestCaseSource(nameof(ThrowingDelegateCases))]
    public void TryInvoke_HandleNone_RethrowsExceptionThrownByDelegate(Func<ExceptionHandlingPolicy, bool> tryInvoke) {
        Assert.Throws<ArgumentException>(() => tryInvoke(ExceptionHandlingPolicy.HandleNone));
    }

    [Test]
    public void TryInvoke_HandleExpected_ReturnsFailure_WithoutRunningDelegate_WhenContextHasWrongType() {
        bool ran = false;
        Action<int> action = _ => ran = true;
        var closure = AnonymousClosure.Action(AnonymousValue.From("not an int"), action);

        var result = closure.TryInvoke();

        Assert.Multiple(() => {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Exception, Is.TypeOf<InvalidCastException>());
            Assert.That(ran, Is.False);
        });
    }

    [Test]
    public void TryInvoke_WithArg_ReturnsFailure_WhenActionTakesNoArg() {
        Action<int> action = _ => { };
        var closure = AnonymousClosure.Create(AnonymousValue.From(1), action);

        var result = closure.TryInvoke(5);

        Assert.Multiple(() => {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Exception, Is.TypeOf<InvalidOperationException>());
        });
    }

    [Test]
    public void TryInvoke_WithArg_ReturnsFailure_WhenFuncTakesNoArg() {
        Func<int, int> func = ctx => ctx;
        var closure = AnonymousClosure.Create(AnonymousValue.From(1), func);

        var result = closure.TryInvoke<int, int>(5);

        Assert.Multiple(() => {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Exception, Is.TypeOf<InvalidOperationException>());
        });
    }

    [Test]
    public void TryInvoke_ReturnsFailure_WhenDelegateTypeIsNotGeneric() {
        NonGenericAction action = _ => { };
        var closure = AnonymousClosure.Create(AnonymousValue.From(1), action);

        var result = closure.TryInvoke();

        Assert.Multiple(() => {
            Assert.That(result.IsSuccess, Is.False);
            Assert.That(result.Exception, Is.TypeOf<InvalidOperationException>());
        });
    }
}
