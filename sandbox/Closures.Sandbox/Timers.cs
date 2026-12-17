﻿using Closures;

namespace ClosureSandbox;

/// <summary>
/// A minimal timer, the first real user of <see cref="AnyClosure"/>: callbacks with
/// different context types wait in one list until they are due. The public API is
/// the usual stateful overload; the closure is an inside detail.
/// </summary>
/// <remarks>
/// <see cref="ActionTimer"/> is the same timer storing a plain <see cref="Action"/>.
/// <c>TimerBenchmarks</c> compares the two.
/// </remarks>
public sealed class ClosureTimer {
    readonly List<(float due, AnyClosureAction callback)> entries = new();
    float now;

    public int Pending => entries.Count;

    public void Schedule<TState>(float delay, TState state, Action<TState> callback) =>
        entries.Add((now + delay, AnyClosure.Action(state, callback)));

    /// <summary>Moves the clock on and fires every callback that is due.</summary>
    public void Advance(float time) {
        now += time;
        for (int i = entries.Count - 1; i >= 0; i--) {
            var (due, callback) = entries[i];
            if (due > now) continue;
            // Remove the entry before firing it: a stored closure keeps its context alive.
            if (i < entries.Count - 1) entries[i] = entries[^1];
            entries.RemoveAt(entries.Count - 1);
            callback.Invoke();
        }
    }
}

/// <summary><see cref="ClosureTimer"/>, storing a plain <see cref="Action"/> instead.</summary>
public sealed class ActionTimer {
    readonly List<(float due, Action callback)> entries = new();
    float now;

    public int Pending => entries.Count;

    public void Schedule(float delay, Action callback) =>
        entries.Add((now + delay, callback));

    /// <summary>Moves the clock on and fires every callback that is due.</summary>
    public void Advance(float time) {
        now += time;
        for (int i = entries.Count - 1; i >= 0; i--) {
            var (due, callback) = entries[i];
            if (due > now) continue;
            if (i < entries.Count - 1) entries[i] = entries[^1];
            entries.RemoveAt(entries.Count - 1);
            callback();
        }
    }
}