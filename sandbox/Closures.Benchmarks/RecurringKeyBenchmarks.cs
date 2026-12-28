using BenchmarkDotNet.Attributes;
using Closures;

namespace ClosureBenchmarks;

/// <summary>
/// Subscribes to an event of an item, raises it and unsubscribes, for items that come back,
/// such as pooled objects. The handler needs its owner and the item, and the event may call
/// it any number of times. One operation is one item.
/// </summary>
[MemoryDiagnoser]
public class RecurringKeyBenchmarks {
    const int ItemCount = 1000;

    readonly Item[] items = new Item[ItemCount];
    readonly ClosureActionMap<RecurringKeyBenchmarks, Item> onDisposed;
    int removed;

    public RecurringKeyBenchmarks() =>
        onDisposed = new(this, static (owner, item) => owner.Remove(item));

    /// <summary>Uses every item once, so that no benchmark measures the first use of an item.</summary>
    [GlobalSetup]
    public void Setup() {
        for (int i = 0; i < items.Length; i++) items[i] = new Item { Id = i };
        Map();
        SlotPerItem();
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = ItemCount)]
    public int CapturingLambda() {
        foreach (var item in items) {
            Action handler = () => Remove(item);
            item.Disposed += handler;
            item.Dispose();
            item.Disposed -= handler;
        }
        return removed;
    }

    [Benchmark(OperationsPerInvoke = ItemCount)]
    public int ToAction() {
        foreach (var item in items) {
            var handler = Closure.Action(
                (owner: this, item),
                static ((RecurringKeyBenchmarks owner, Item item) context) => context.owner.Remove(context.item)).ToAction();
            item.Disposed += handler;
            item.Dispose();
            item.Disposed -= handler;
        }
        return removed;
    }

    [Benchmark(OperationsPerInvoke = ItemCount)]
    public int Map() {
        foreach (var item in items) {
            item.Disposed += onDisposed[item];
            item.Dispose();
            item.Disposed -= onDisposed[item];
        }
        return removed;
    }

    /// <summary>The item stores the slot, so only one owner at a time can use it.</summary>
    [Benchmark(OperationsPerInvoke = ItemCount)]
    public int SlotPerItem() {
        foreach (var item in items) {
            item.OwnerSlot.Context = (this, item);
            item.Disposed += item.OwnerSlot.Action;
            item.Dispose();
            item.Disposed -= item.OwnerSlot.Action;
        }
        return removed;
    }

    void Remove(Item item) => removed += item.Id;

    sealed class Item {
        public readonly ClosureActionSlot<(RecurringKeyBenchmarks? owner, Item? item)> OwnerSlot = new(Closure.Action(
            default((RecurringKeyBenchmarks? owner, Item? item)),
            static ((RecurringKeyBenchmarks? owner, Item? item) context) => context.owner!.Remove(context.item!)));

        public int Id;
        public event Action? Disposed;
        public void Dispose() => Disposed?.Invoke();
    }
}