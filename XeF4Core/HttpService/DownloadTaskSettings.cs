using System.Collections.Generic;
using System.Net.Http.Headers;

namespace XeF4Core.HttpService;

internal class DownloadTaskSettings
{
    public HttpRequestHeaders? Headers { get; set; }
    public static HttpRequestHeaders DefaultHeaders => field ??= TemplateHttpHeaders.NewRequestHeaders();
    public int DefaultChunks { get; set; } = 5;
    
}