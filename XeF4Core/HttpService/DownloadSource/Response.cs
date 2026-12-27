using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.HttpService.DownloadSource;

/// <summary>
/// 表示一个响应流
/// </summary>
public abstract class Response : IAsyncDisposable
{
    /// <summary>
    /// 响应的ETag
    /// </summary>
    public abstract string? ETag { get; }
    /// <summary>
    /// 响应长度
    /// </summary>
    public abstract long? Length { get; }
    /// <summary>
    /// 上次修改时间
    /// </summary>
    public abstract DateTimeOffset? LastModified { get; }
    /// <summary>
    /// 从流中读取一定的数据
    /// </summary>
    public abstract ValueTask<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken);
    /// <summary>
    /// 释放
    /// </summary>
    public abstract ValueTask DisposeAsync();
}