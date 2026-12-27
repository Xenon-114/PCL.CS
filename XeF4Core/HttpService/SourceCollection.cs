using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using XeF4Core.HttpService.DownloadSource;

namespace XeF4Core.HttpService;

internal sealed class SourceCollection
{
    private IHttpServiceProvider Provider { get; }
    private Source[] Sources { get; }
    public SourceCollection(IHttpServiceProvider provider, Source[] sources)
    {
        Sources = sources;
        Provider = provider;
    }
    private readonly List<(Source, SourceInfo)> SingleSourcesC = [];
    private readonly List<(Source, SourceInfo)> SingleSourcesN = [];
    private int Index = 0;
    public async Task<(Source, SourceInfo)?> NextNetSource(CancellationToken token = default)
    {
        while (true)
        {
            if (Index >= Sources.Length) break;
            try
            {
                var sor = Sources[Index];
                var info = await sor.GetSourceInfoAsync(false, Provider, token);
                if (info.IsRangeSupported && info.Length is not null)
                {
                    sor.IsRangeSupported = true;
                    return (sor, info);
                }
                else
                {
                    sor.IsRangeSupported = false;
                    if (info.Length is not null)
                        SingleSourcesC.Add((sor, info));
                    else
                        SingleSourcesN.Add((sor, info));
                }

            }
            catch (MyHttpRequestException)
            {
            }
            finally
            {
                Index++;
            }
        }
        var index = Index - Sources.Length;
        if (index < SingleSourcesC.Count)
        {
            Index++;
            return SingleSourcesC[index];
        }
        else index -= SingleSourcesC.Count;
        if (index >= SingleSourcesN.Count) return null;
        Index++;
        return SingleSourcesN[index];
    }
}