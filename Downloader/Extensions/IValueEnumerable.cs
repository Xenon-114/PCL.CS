namespace System.Collections.Generic;

/// <summary>
/// 值迭代器
/// </summary>
internal interface IValueEnumerable<TEnumerator> : IEnumerable
    where TEnumerator : struct, IEnumerator
{
    /// <inheritdoc/>
    public new TEnumerator GetEnumerator();
}