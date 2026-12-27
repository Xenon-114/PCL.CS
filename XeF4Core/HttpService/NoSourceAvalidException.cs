using System;

namespace XeF4Core.HttpService;

/// <summary>
/// 没有源可用
/// </summary>
public sealed class NoSourceAvaliableException : DownloadTaskException
{
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException() : base("没有源可用") { }
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException(string message) : base(message) { }
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException(DownloadTask task) : base("没有源可用", task) { }
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException(string message, DownloadTask task) : base(message, task) { }
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException(string message, Exception innerEx) : base(message, innerEx) { }
    /// <summary>
    /// 没有源可用
    /// </summary>
    public NoSourceAvaliableException(string message, DownloadTask task, Exception innerEx) : base(message, task, innerEx) { }
}