using System;
using System.IO;
using XeF4Core.HttpService.DownloadSource;

namespace XeF4Core.HttpService;
/// <summary>
/// 下载任务的目标
/// </summary>
public abstract class DownloadTarget
{
    /// 
    protected DownloadTarget(Source[] urls)
    {
        Urls=urls;
    }
    /// <summary>
    /// 所有可用下载源
    /// </summary>
    public Source[] Urls { get; }
    /// <summary>
    /// 获取目标流
    /// </summary>
    /// <returns></returns>
    public abstract Stream GetStream();
    /// <summary>
    /// 完成下载回调
    /// </summary>
    public abstract void Finish();
}