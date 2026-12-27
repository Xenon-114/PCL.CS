using System;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.HttpService;
/// <summary>
/// 表示一个下载任务
/// </summary>
public class DownloadTask
{
    /// <summary>
    /// 下载任务目标
    /// </summary>
    public DownloadTarget Target { get; }
    internal DownloadTaskSettings Settings { get; }
    internal readonly TaskCompletionSource completionSource = new();
    internal Func<double>? GetProcess;
    internal double? process;
    /// <summary>
    /// 获取进度
    /// </summary>
    public double Process
    {
        get
        {
            // Console.WriteLine($"计算进度，{process is not null}|{GetProcess is not null}");
            return process ?? GetProcess?.Invoke() ?? 0;
        }
    }
    /// <summary>
    /// 取消令牌
    /// </summary>
    public CancellationTokenSource CancellationTokenSource { get; } = new();
    /// <summary>
    /// 任务
    /// </summary>
    public Task Task => completionSource.Task;

    /// <summary>
    /// 表示一个下载任务
    /// </summary>
    public DownloadTask(DownloadTarget target)
    {
        Target = target;
        Settings = new();
    }
    /// <summary>
    /// 请求头。不包含默认头的内容。
    /// </summary>
    public HttpRequestHeaders Headers => Settings.Headers ??= TemplateHttpHeaders.NewRequestHeaders();
    /// <summary>
    /// 默认请求头
    /// </summary>
    public static HttpRequestHeaders DefaultHeaders => DownloadTaskSettings.DefaultHeaders;
    /// <summary>
    /// 初始分块数
    /// </summary>
    public int DefaultChunks { get => Settings.DefaultChunks; set => Settings.DefaultChunks = value; }
}