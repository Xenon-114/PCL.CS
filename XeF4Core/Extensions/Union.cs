using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace XeF4Core;
/// <summary>
/// 联合
/// </summary>
[Union]
public readonly struct Union<TFirst, TSecond> : IUnion
    where TFirst : notnull
    where TSecond : notnull
{
    private enum Element : byte
    {
        None = default,
        First = 1,
        Second = 2
    }
    private readonly Element element;
    private readonly TFirst? first;
    private readonly TSecond? second;

    /// <summary>
    /// 其值。使用该属性访问会触发装箱
    /// </summary>
    [Obsolete("使用该属性会触发装箱")]
    public object? Value => element switch
    {
        Element.None => null,
        Element.First => first,
        Element.Second => second,
        _ => throw new Exception("???")
    };

    /// <summary>
    /// 是否有值
    /// </summary>
    public bool HasValue => element is not Element.None;

    /// <summary>
    /// 尝试获取值
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out TFirst? value)
    {
        if (element is Element.First)
            return (value = first) is not null;
        value = default;
        return false;
    }

    /// <summary>
    /// 尝试获取值
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out TSecond? value)
    {
        if (element is Element.Second)
            return (value = second) is not null;
        value = default;
        return false;
    }

    /// <summary>
    /// 第一个值
    /// </summary>
    public Union(TFirst value) : this()
    {
        element = Element.First;
        first = value;
    }
    /// <summary>
    /// 第二个值
    /// </summary>
    public Union(TSecond value) : this()
    {
        element = Element.Second;
        second = value;
    }
    ///
    public static implicit operator Union<TFirst, TSecond>(TFirst value) => new(value);
    ///
    public static implicit operator Union<TFirst, TSecond>(TSecond value) => new(value);
    ///
    public static explicit operator TFirst?(Union<TFirst, TSecond> union)
    {
        if (union.element is Element.None) return default;
        if (union.element is not Element.First)
            throw new InvalidCastException($"无法从 {typeof(TSecond).FullName} 转换为 {typeof(TFirst).FullName}");
        return union.first;
    }
    ///
    public static explicit operator TSecond?(Union<TFirst, TSecond> union)
    {
        if (union.element is Element.None) return default;
        if (union.element is not Element.Second)
            throw new InvalidCastException($"无法从 {typeof(TFirst).FullName} 转换为 {typeof(TSecond).FullName}");
        return union.second;
    }
    /// <summary>
    /// 将其以某种类型读取
    /// </summary>
    public TResult? As<TResult>() where TResult : class
    {
        return element switch
        {
            Element.None => null,
            Element.First => first as TResult,
            Element.Second => second as TResult,
            _ => throw new Exception("???")
        };
    }
    /// <summary>
    /// 确认联合的值是否为T类型
    /// </summary>
    public bool Is<T>([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out T? value)
    {
        value = default;
        if (element is Element.None) return false;
        if (element is Element.First)
        {
            if (first is T val)
                value = val;
            else return false;
            return true;
        }
        if (element is Element.Second)
        {
            if (second is T val)
                value = val;
            else return false;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 确认联合的值是否为T类型
    /// </summary>
    public bool Is<T>() => Is<T>(out _);
}
/// <summary>
/// 联合
/// </summary>
[Union]
public readonly struct Union<TFirst, TSecond, TThird> : IUnion
    where TFirst : notnull
    where TSecond : notnull
    where TThird : notnull
{
    private enum Element : byte
    {
        None = default,
        First = 1,
        Second = 2,
        Third = 3
    }
    private readonly Element element;
    private readonly TFirst? first;
    private readonly TSecond? second;
    private readonly TThird? third;
    /// <summary>
    /// 第一个值
    /// </summary>
    /// <param name="value"></param>
    public Union(TFirst value) : this()
    {
        element = Element.First;
        first = value;
    }
    /// <summary>
    /// 第二个值
    /// </summary>
    /// <param name="value"></param>
    public Union(TSecond value) : this()
    {
        element = Element.Second;
        second = value;
    }
    /// <summary>
    /// 第三个值
    /// </summary>
    /// <param name="value"></param>
    public Union(TThird value) : this()
    {
        element = Element.Third;
        third = value;
    }
    /// <summary>
    /// 其值。使用该属性访问会触发装箱
    /// </summary>
    [Obsolete("使用该属性会触发装箱！")]
    public object? Value =>
        element switch
        {
            Element.None => null,
            Element.First => first,
            Element.Second => second,
            Element.Third => third,
            _ => throw new Exception("???")
        };

    /// <summary>
    /// 是否有值
    /// </summary>
    public bool HasValue => element is not Element.None;

    /// <summary>
    /// 尝试获取值
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out TFirst? value)
    {
        if (element is Element.First)
            return (value = first) is not null;
        value = default;
        return false;
    }

    /// <summary>
    /// 尝试获取值
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out TSecond? value)
    {
        if (element is Element.Second)
            return (value = second) is not null;
        value = default;
        return false;
    }

    /// <summary>
    /// 尝试获取值
    /// </summary>
    public bool TryGetValue([NotNullWhen(true)] out TThird? value)
    {
        if (element is Element.Third)
            return (value = third) is not null;
        value = default;
        return false;
    }
    ///
    public static implicit operator Union<TFirst, TSecond, TThird>(TFirst value) => new(value);
    ///
    public static implicit operator Union<TFirst, TSecond, TThird>(TSecond value) => new(value);
    ///
    public static implicit operator Union<TFirst, TSecond, TThird>(TThird value) => new(value);
    ///
    public static explicit operator TFirst?(Union<TFirst, TSecond, TThird> union)
    {
        if (union.element is Element.None) return default;
        if (union.element is not Element.First)
            throw new InvalidCastException($"无法从 {union.element switch { Element.Second => typeof(TSecond).FullName, Element.Third => typeof(TThird).FullName, _ => null }} 转换为 {typeof(TFirst).FullName}");
        return union.first;
    }
    ///
    public static explicit operator TSecond?(Union<TFirst, TSecond, TThird> union)
    {
        if (union.element is Element.None) return default;
        if (union.element is not Element.Second)
            throw new InvalidCastException($"无法从 {union.element switch { Element.First => typeof(TFirst).FullName, Element.Third => typeof(TThird).FullName, _ => null }} 转换为 {typeof(TSecond).FullName}");
        return union.second;
    }

    ///
    public static explicit operator TThird?(Union<TFirst, TSecond, TThird> union)
    {
        if (union.element is Element.None) return default;
        if (union.element is not Element.Third)
            throw new InvalidCastException($"无法从 {union.element switch { Element.First => typeof(TFirst).FullName, Element.Second => typeof(TSecond).FullName, _ => null }} 转换为 {typeof(TThird).FullName}");
        return union.third;
    }

    /// <summary>
    /// 将其以某种类型读取
    /// </summary>
    public TResult? As<TResult>() where TResult : class
    {
        return element switch
        {
            Element.None => null,
            Element.First => first as TResult,
            Element.Second => second as TResult,
            Element.Third => third as TResult,
            _ => throw new Exception("???")
        };
    }
    /// <summary>
    /// 确认联合的值是否为T类型
    /// </summary>
    public bool Is<T>([NotNullWhen(true)] out T? value)
    {
        value = default;
        if (element is Element.None) return false;
        if (element is Element.First)
        {
            if (first is T val)
                value = val;
            else return false;
            return true;
        }
        if (element is Element.Second)
        {
            if (second is T val)
                value = val;
            else return false;
            return true;
        }
        if (element is Element.Third)
        {
            if (third is T val)
                value = val;
            else return false;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 确认联合的值是否为T类型
    /// </summary>
    public bool Is<T>() => Is<T>(out _);
}