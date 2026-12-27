using System;

namespace XeF4Core;
/// <summary>
/// 什么都没有
/// </summary>
public readonly struct Nothing : IEquatable<Nothing>
{
    ///
    public bool Equals(Nothing _) => true;
    ///
    public override bool Equals(object? obj) => obj is Nothing;
    ///
    public override int GetHashCode() => 0;
    ///
    public override string ToString() => string.Empty;

    ///
    public static bool operator ==(Nothing left, Nothing right) => true;
    ///
    public static bool operator !=(Nothing left, Nothing right) => false;
}