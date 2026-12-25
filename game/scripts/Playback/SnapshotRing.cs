using System;

namespace IGL.Game.Playback;

/// <summary>Fixed-size, time-ordered ring in RAM: the newest entry replaces the oldest.</summary>
public sealed class SnapshotRing<T>
{
    private readonly (double At, T Item)[] _slots;
    private int _start;

    public SnapshotRing(int capacity) => _slots = new (double, T)[capacity];

    public int Count { get; private set; }

    public int Capacity => _slots.Length;

    /// <summary>Oldest first.</summary>
    public (double At, T Item) this[int index] => _slots[(_start + index) % _slots.Length];

    public void Add(double at, T item)
    {
        _slots[(_start + Count) % _slots.Length] = (at, item);
        if (Count < _slots.Length)
        {
            Count++;
        }
        else
        {
            _start = (_start + 1) % _slots.Length;
        }
    }

    /// <summary>Index of the newest entry at or before a time; -1 when all are later.</summary>
    public int LastAt(double at)
    {
        int low = 0;
        int high = Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (this[middle].At <= at)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low - 1;
    }

    public void Clear()
    {
        Array.Clear(_slots);
        _start = 0;
        Count = 0;
    }
}
