using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace apiTest.Arena;

/** Менеджер памяти Арена */
public partial class ArenaAllocator<T>() : IDisposable
{
    private static readonly ConcurrentBag<ArenaAllocator<T>> pools = [];

    /** Текущий буфер из которого выделяется память */
    private T[] _buffer = GC.AllocateUninitializedArray<T>(256);

    /** Счётчик */
    private int _count = 0;

    /** Получение Аллокатора с предполагаемой размерностью */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ArenaAllocator<T> Get()
    {
        if (!pools.TryTake(out var result)) result = new ArenaAllocator<T>();
        return result;
    }

    /** Выделение памяти из буфера */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Memory<T> Alloc(int length)
    {
        var newCount = _count + length;
        if (newCount > _buffer.Length)
            _buffer = GC.AllocateUninitializedArray<T>(GrowCap(_buffer.Length, newCount));

        var start = _count;
        _count = newCount;

        return new Memory<T>(_buffer, start, length);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Alloc(int length, out T[] array, out int start)
    {
        var newCount = _count + length;
        if (newCount > _buffer.Length)
            _buffer = GC.AllocateUninitializedArray<T>(GrowCap(_buffer.Length, newCount));

        start = _count;
        array = _buffer;
        _count = newCount;
    }

    /** Размерность буфера */
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GrowCap(int oldCap, int need)
    {
        const int minGrow = 256;

        var newCap = Math.Max(oldCap, minGrow);

        while (newCap < need) newCap *= 2;
        return newCap;
    }

    /** Возвращаем Арену в пул */
    public void Dispose()
    {
        _count = 0;

        pools.Add(this);
    }



    /** Инфомрация */
    public static int[] Info()
    {
        return new[] { pools.Count, pools.Max(p => p._buffer.Length) };
    }
}
