namespace System.Runtime.CompilerServices;

/// <summary>
/// 表示一个类型是union Type
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class UnionAttribute : Attribute
{
    /// <summary>
    /// 表示一个类型是union Type
    /// </summary>
    public UnionAttribute()
    {
    }
}