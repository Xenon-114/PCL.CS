using System;

namespace XeF4Core.HttpService;

/// <summary>
/// 下载任务出现的异常
/// </summary>
public class DownloadTaskException : Exception
{
    /// <summary>
    /// 出现异常的下载任务
    /// </summary>
    public DownloadTask? Task { get; }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException() : base() { }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException(string message) : base(message) { }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException(DownloadTask task) : base()
    {
        Task = task;
    }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException(string message, DownloadTask task) : base(message)
    {
        Task = task;
    }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException(string message, Exception innerEx) : base(message, innerEx) { }
    /// <summary>
    /// 下载任务出现的异常
    /// </summary>
    public DownloadTaskException(string message, DownloadTask task, Exception innerEx) : base(message, innerEx)
    {
        Task = task;
    }

}