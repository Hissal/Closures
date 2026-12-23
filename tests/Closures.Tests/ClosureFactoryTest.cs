using Closures;
using Closures.Anonymous;

namespace ClosureTests;

/// <summary>
/// Creating a closure must not go through <c>new TClosure()</c>. On a type
/// parameter that is a call to <c>Activator.CreateInstance</c>, which Unity's
/// IL2CPP runs by reflection, boxing the struct on every creation. A closure
/// type with a parameterless constructor makes that call visible here.
/// </summary>
[TestFixture]
[TestOf(typeof(ClosureFactory))]
public class ClosureFactoryTest {
    [Test]
    public void Create_SetsContextAndDelegate_WithoutRunningConstructor() {
        Action<int> action = _ => { };

        var closure = ClosureFactory.Create<int, Action<int>, ConstructedClosure>(42, action);

        Assert.Multiple(() => {
            Assert.That(closure.ConstructorRan, Is.False);
            Assert.That(closure.Context, Is.EqualTo(42));
            Assert.That(closure.Delegate, Is.SameAs(action));
        });
    }

// Closures.Anonymous is obsolete, and covered until it is removed in 2.0.
#pragma warning disable CS0618
    [Test]
    public void AnonymousCreate_SetsProperties_WithoutRunningConstructor() {
        Action<int> action = _ => { };

        var closure = AnonymousClosure.Create<ConstructedAnonymousClosure>(AnonymousValue.From(42), action, MutatingBehaviour.Mutate);

        Assert.Multiple(() => {
            Assert.That(closure.ConstructorRan, Is.False);
            Assert.That(closure.Context.As<int>(), Is.EqualTo(42));
            Assert.That(closure.Delegate, Is.SameAs(action));
            Assert.That(closure.MutatingBehaviour, Is.EqualTo(MutatingBehaviour.Mutate));
        });
    }
#pragma warning restore CS0618

    struct ConstructedClosure : IClosure<int, Action<int>> {
        public readonly bool ConstructorRan;
        public int Context { get; init; }
        public Action<int> Delegate { get; init; }

        public ConstructedClosure() {
            ConstructorRan = true;
            Context = 0;
            Delegate = _ => { };
        }
    }

#pragma warning disable CS0618
    struct ConstructedAnonymousClosure : IAnonymousClosure {
        public readonly bool ConstructorRan;
        public AnonymousValue Context { get; init; }
        public Delegate Delegate { get; init; }
        public MutatingBehaviour MutatingBehaviour { get; init; }

        public ConstructedAnonymousClosure() {
            ConstructorRan = true;
            Context = default;
            Delegate = () => { };
            MutatingBehaviour = MutatingBehaviour.Reset;
        }

        public bool Is<TClosureType>() where TClosureType : IClosure => false;
        public bool InvokableAs<TDelegate>() where TDelegate : Delegate => false;
    }
#pragma warning restore CS0618
}
