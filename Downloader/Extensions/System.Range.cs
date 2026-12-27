using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace System;

/// <summary>表示一个具有起始索引和结束索引的范围。</summary>
internal readonly struct Range : IEquatable<Range>, IValueEnumerable<Range.RangeEnumerator>
{
    /// <summary>获取范围的包含起始索引。</summary>
    /// <returns>范围的起始索引。</returns>
    public Index Start { get; }

    /// <summary>获取范围的独占结束索引。</summary>
    /// <returns>范围的结束索引。</returns>
    public Index End { get; }

    /// <summary>使用指定的起始和结束索引实例化一个新的<see cref="Range" />。</summary>
    /// <param name="start">范围的包含起始索引。</param>
    /// <param name="end">范围的独占结束索引。</param>
    public Range(Index start, Index end)
    {
        this.Start = start;
        this.End = end;
    }

    /// <inheritdoc/>
    public override bool Equals(object value)
    {
        if (value is Range range)
            if (range.Start.Equals(this.Start))
                return range.End.Equals(this.End);
        return false;
    }

    /// <summary>指示当前实例是否等于另一个<see cref="Range" />对象。</summary>
    /// <param name="other">要比较的<see cref="Range" />对象。</param>
    /// <returns>如果当前实例等于<paramref name="other" />，则为<see langword="true" />；否则为<see langword="false" />。</returns>
    public bool Equals(Range other)
    {
        return other.Start.Equals(this.Start) && other.End.Equals(this.End);
    }


    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.Start.GetHashCode(), this.End.GetHashCode());


    /// <inheritdoc/>
    public unsafe override string ToString()
    {
        const int BufferLenth = 25;
        char* buffer = stackalloc char[BufferLenth];
        char* ptr = buffer + BufferLenth - 1;
        *ptr = '\0';
        uint value = (uint)this.End.Value;
        do
        {
            ptr--;
            *ptr = (char)('0' + value % 10);
            value /= 10;
        } while (value > 0);
        if (this.End.IsFromEnd)
        {
            ptr--;
            *ptr = '^';
        }
        ptr -= 2;
        ptr[0] = ptr[1] = '.';
        value = (uint)this.Start.Value;
        do
        {
            ptr--;
            *ptr = (char)('0' + value % 10);
            value /= 10;
        } while (value > 0);
        if (this.Start.IsFromEnd)
        {
            ptr--;
            *ptr = '^';
        }
        return new string(ptr);
    }

    /// <summary>创建一个从指定起始索引到集合末尾的<see cref="Range" />实例。</summary>
    /// <param name="start">范围的起始索引。</param>
    /// <returns>从<paramref name="start" />到集合末尾的范围。</returns>
    public static Range StartAt(Index start)
    {
        return new Range(start, Index.End);
    }

    /// <summary>创建一个从集合开头到指定结束索引的<see cref="Range" />实例。</summary>
    /// <param name="end">范围的结束索引。</param>
    /// <returns>从集合开头到<paramref name="end" />的范围。</returns>
    public static Range EndAt(Index end)
    {
        return new Range(Index.Start, end);
    }

    /// <summary>获取一个从集合开头到集合末尾的<see cref="Range" />实例。</summary>
    /// <returns>代表整个集合的范围。</returns>
    public static Range All => new(Index.Start, Index.End);

    /// <summary>使用集合长度计算范围的实际起始偏移量和元素个数。</summary>
    /// <param name="length">集合的长度（必须为正整数）。</param>
    /// <returns>包含起始偏移量和长度的元组。</returns>
    /// <exception cref="ArgumentOutOfRangeException">当<paramref name="length" />超出当前范围边界时抛出。</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public (int, int) GetOffsetAndLength(int length)
    {
        int offset = this.Start.GetOffset(length);
        int offset2 = this.End.GetOffset(length);
        if (offset2 > length || offset > offset2)
        {
            Range.ThrowArgumentOutOfRangeException();
        }
        return (offset, offset2 - offset);
    }

    private static void ThrowArgumentOutOfRangeException()
    {
        throw new ArgumentOutOfRangeException("length");
    }
    RangeEnumerator IValueEnumerable<RangeEnumerator>.GetEnumerator() => new(this);

    IEnumerator IEnumerable.GetEnumerator() => new RangeEnumerator(this);

    /// <summary>
    /// 迭代器
    /// </summary>
    public struct RangeEnumerator : IEnumerator<int>
    {
        internal RangeEnumerator(Range range)
        {
            Start = range.Start.GetOffset(int.MaxValue);
            End = range.End.GetOffset(int.MaxValue);
            _from_end = Start > End;
        }
        private readonly bool _from_end;
        private readonly int Start;
        private readonly int End;
        /// <inheritdoc/>
        public readonly int Current => c ?? Start;
        private int? c;

        readonly object IEnumerator.Current => Current;
        /// <inheritdoc/>
        public readonly void Dispose()
        {
        }
        /// <inheritdoc/>
        public bool MoveNext()
        {
            int next;
            if (c is null)
                next = Start;
            else
                next = (int)c + (_from_end ? -1 : 1);
            if (!_from_end && next >= End) return false;
            if (_from_end && next <= End) return false;
            c = next;
            return true;
        }
        /// <inheritdoc/>
        public void Reset() => c = null;
    }
}
