using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.HttpService.DownloadSource;

/// <summary>
/// 表示一个下载源
/// </summary>
public abstract class Source
{
    private SourceInfo? info;
    /// <summary>
    /// 是否支持分块
    /// </summary>
    public bool? IsRangeSupported { get; internal set; }
    public async ValueTask<SourceInfo> GetSourceInfoAsync(bool RequireRetry, IHttpServiceProvider provider, CancellationToken token)
    {
        if (info is not null && !RequireRetry) return (SourceInfo)info;
        return await ProbeAsync(provider, token);
    }
    protected abstract ValueTask<SourceInfo> ProbeAsync(IHttpServiceProvider provider, CancellationToken token);
    public abstract ValueTask<Response> RequestAsync(long? Start, long? End, IHttpServiceProvider provider, CancellationToken token);
}