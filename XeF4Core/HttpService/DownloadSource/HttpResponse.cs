using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.HttpService.DownloadSource;

/// <summary>
/// 表示一个来自Http请求的响应
/// </summary>
public class HttpResponse : Response
{
    /// <summary>
    /// 表示一个来自Http请求的响应
    /// </summary>
    public HttpResponse(HttpRequestMessage requestMessage, HttpResponseMessage responseMessage)
    {
        request = requestMessage;
        message = responseMessage;
        if (message.Content.Headers.ContentRange is not null)
            length = message.Content.Headers.ContentRange.Length;
        else
            length = message.Content.Headers.ContentLength;
    }
    ///
    public HttpRequestMessage request;
    ///
    public HttpResponseMessage message;
    /// <inheritdoc/>
    public override string? ETag => message.Headers.ETag?.Tag;
    private readonly long? length;
    /// <inheritdoc/>
    public override long? Length => length;

    /// <inheritdoc/>
    public override DateTimeOffset? LastModified => message.Content.Headers.LastModified;
    private Stream? stream;

    /// <inheritdoc/>
    public override async ValueTask DisposeAsync()
    {
        request.Dispose();
        message.Dispose();
        stream?.Dispose();
    }

    /// <inheritdoc/>
    public override async ValueTask<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        stream ??= await message.Content.ReadAsStreamAsync();
        return await stream.ReadAsync(buffer, offset, count, cancellationToken);
    }
}