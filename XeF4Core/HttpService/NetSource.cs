using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using XeF4Core.HttpService.DownloadSource;

namespace XeF4Core.HttpService;
/// <summary>
/// 下载源
/// </summary>
public sealed class NetSource : Source
{
    ///
    public NetSource(string url)
    {
        Url = new Uri(url);
    }

    ///
    public NetSource(Uri url)
    {
        Url = url;
    }
    ///
    public NetSource(string url, KeyValuePair<string, string>[] headers) : this(url)
    {
        foreach (var i in headers)
            this.Headers.TryAddWithoutValidation(i.Key, i.Value);
    }

    ///
    public NetSource(Uri url, KeyValuePair<string, string>[] headers) : this(url)
    {
        foreach (var i in headers)
            this.Headers.TryAddWithoutValidation(i.Key, i.Value);
    }
    ///
    public NetSource(string url, HttpRequestHeaders headers) : this(url)
    {
        this.headers = headers;
    }
    ///
    public static implicit operator NetSource(string url) => new NetSource(url);
    ///
    public static implicit operator NetSource((string url, KeyValuePair<string, string>[] headers) tuple) => new NetSource(tuple.url, tuple.headers);
    ///
    public static implicit operator NetSource(Uri url) => new NetSource(url);
    ///
    public static implicit operator NetSource((Uri url, KeyValuePair<string, string>[] headers) tuple) => new NetSource(tuple.url, tuple.headers);
    /// <summary>
    /// URL
    /// </summary>
    public Uri Url { get; }
    /// <summary>
    /// 是否使用经过重定向的Url
    /// </summary>
    public bool UseRedictedUrl { get; init; } = true;
    /// <summary>
    /// 源的特殊头
    /// </summary>
    public HttpRequestHeaders Headers => headers ??= TemplateHttpHeaders.NewRequestHeaders();
    private HttpRequestHeaders? headers;
    /// <summary>
    /// 是否支持Range
    /// </summary>
    public bool? IsRangeSupported { get; internal set; }
    private HttpRequestMessage GetMessage()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, redicted ?? Url);
        if (headers is not null) request.Headers.AddHeaders(headers);
        return request;
    }
    private Uri? redicted;
    private async ValueTask<(HttpRequestMessage, HttpResponseMessage)> SendRequest(long? Start, long? End, IHttpServiceProvider provider, CancellationToken token)
    {
        var request = GetMessage();
        if (Start is not null || End is not null)
        {
            request.Headers.Range = new RangeHeaderValue(Start, End);
            //禁止压缩
            request.Headers.Remove("Accept-Encoding");
            request.Headers.TryAddWithoutValidation("Accept-Encoding", "identity");
        }
        var response = await provider.SendRequestAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        if (UseRedictedUrl)
            redicted ??= response.RequestMessage?.RequestUri;
        return (request, response);
    }

    /// <inheritdoc/>
    protected override async ValueTask<SourceInfo> ProbeAsync(IHttpServiceProvider provider, CancellationToken token)
    {
        var s = await SendRequest(0, 0, provider, token);
        using var request = s.Item1;
        using var response = s.Item2;
        response.EnsureSuccess();
        bool RangeSupported;
        if (response.StatusCode is System.Net.HttpStatusCode.PartialContent) RangeSupported = true;
        else RangeSupported = false;
        long? l;
        if (RangeSupported)
            l = response.Content.Headers.ContentRange?.Length;
        else
            l = response.Content.Headers.ContentLength;
        return new SourceInfo
        {
            IsRangeSupported = RangeSupported,
            Length = l,
            ETag = response.Headers.ETag.Tag,
            LastModified = response.Content.Headers.LastModified
        };
    }
    /// <inheritdoc/>
    public override async ValueTask<Response> RequestAsync(long? Start, long? End, IHttpServiceProvider provider, CancellationToken token)
    {
        var (request, response) = await SendRequest(Start, End, provider, token);
        response.EnsureSuccess();
        return new HttpResponse(request, response);
    }
}