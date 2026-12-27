using System.Runtime.CompilerServices;

namespace System;

/// <summary>表示一个可以从开头或末尾访问的索引</summary>
internal readonly struct Index : IEquatable<Index>
{
    /// <summary>构造一个<see cref="T:System.Index" />并以标记<paramref name="fromEnd"/>表示其是否为从尾部开始的</summary>
    /// <param name="value">索引。必须大于0。</param>
    /// <param name="fromEnd">
    ///   <see langword="true" />代表索引从尾部开始，<see langword="false" />相反。</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Index(int value, bool fromEnd = false)
    {
        if (value < 0)
        {
            Index.ThrowValueArgumentOutOfRange_NeedNonNegNumException();
        }
        if (fromEnd)
        {
            this._value = ~value;
            return;
        }
        this._value = value;
    }

    private Index(int value)
    {
        this._value = value;
    }

    /// <summary>获取一个指向第一个元素的<see cref="T:System.Index" /></summary>
    /// <returns>一个指向第一个元素的<see cref="T:System.Index" /></returns>
    public static Index Start
    {
        get
        {
            return new Index(0);
        }
    }

    /// <summary>获取一个指向最后一个元素的<see cref="T:System.Index" /></summary>
    /// <returns>一个指向最后一个元素的<see cref="T:System.Index" /></returns>
    public static Index End
    {
        get
        {
            return new Index(-1);
        }
    }

    /// <summary>获取一个指向开头指定索引的<see cref="T:System.Index" /></summary>
    /// <param name="value">从开头开始的索引</param>
    /// <returns>指定的<see cref="T:System.Index"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Index FromStart(int value)
    {
        if (value < 0)
        {
            Index.ThrowValueArgumentOutOfRange_NeedNonNegNumException();
        }
        return new Index(value);
    }

    /// <summary>获取一个指向末尾指定的反向索引的<see cref="T:System.Index" /></summary>
    /// <param name="value">从末尾开始的反向索引</param>
    /// <returns>指定的<see cref="T:System.Index"/></returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Index FromEnd(int value)
    {
        if (value < 0)
        {
            Index.ThrowValueArgumentOutOfRange_NeedNonNegNumException();
        }
        return new Index(~value);
    }

    /// <summary>获取索引值</summary>
    /// <returns>索引值</returns>
    public int Value
    {
        get
        {
            if (this._value < 0)
            {
                return ~this._value;
            }
            return this._value;
        }
    }

    /// <summary>索引是否从末尾开始</summary>
    /// <returns>
    ///   <see langword="true" />表示从末尾开始；<see langword="false" />则相反</returns>
    public bool IsFromEnd
    {
        get
        {
            return this._value < 0;
        }
    }

    /// <summary>获取对于一个长度为<paramref name="length"/>的数组的实际索引</summary>
    /// <param name="length">数组的长度</param>
    /// <returns>实际索引</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetOffset(int length)
    {
        int num = this._value;
        if (this.IsFromEnd)
        {
            num += length + 1;
        }
        return num;
    }

    /// <inheritdoc/>
    public override bool Equals(object value)
    {
        return value is Index && this._value == ((Index)value)._value;
    }

    /// <inheritdoc/>
    public bool Equals(Index other)
    {
        return this._value == other._value;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return this._value;
    }

    /// <summary>将一个整数转换为<see cref="T:System.Index" /></summary>
    /// <param name="value">整数</param>
    /// <returns>对应的索引</returns>
    public static implicit operator Index(int value)
    {
        return Index.FromStart(value);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        if (this.IsFromEnd)
        {
            return this.ToStringFromEnd();
        }
        return ((uint)this.Value).ToString();
    }

    private static void ThrowValueArgumentOutOfRange_NeedNonNegNumException()
    {
        throw new ArgumentOutOfRangeException("value", "ArgumentOutOfRange：需要非负数");
    }

    private unsafe string ToStringFromEnd()
    {
        const int bufferSize = 12;
        char* buffer = stackalloc char[bufferSize];
        char* ptr = buffer + bufferSize - 1;
        var value = (uint)Value;
        *ptr = '\0';
        do
        {
            ptr--;
            *ptr = (char)('0' + value % 10);
            value /= 10;
        } while (value > 0);
        ptr--;
        *ptr = '^';
        return new string(ptr);
    }

    private readonly int _value;
}
