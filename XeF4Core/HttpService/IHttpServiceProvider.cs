using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.HttpService;

/// <summary>
/// 请求提供者
/// </summary>
public interface IHttpServiceProvider
{
    /// <summary>
    /// 发送请求
    /// </summary>
    public Task<HttpResponseMessage> SendRequestAsync(HttpRequestMessage message,HttpCompletionOption option,CancellationToken token);
}
