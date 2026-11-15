namespace XeF4Core.Loader;
/// <summary>
/// 代表Loader的状态
/// </summary>
public enum LoaderState : byte
{
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    Waiting = default,
    Running,
    Completed,
    Failed,
    Canceled
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
}