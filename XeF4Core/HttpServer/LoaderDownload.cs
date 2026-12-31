using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using XeF4Core.Loader;

namespace XeF4Core;

[Obsolete("等待迁移")]
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
public class LoaderDownload : LoaderBase
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
{
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public Downloader Downloader { get; }
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public override string Name { get; }
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public Union<(string Url, string Paths)[], Func<ValueTask<(string Url, string Paths)[]>>> Targets { get; private set; }
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public LoaderDownload(Downloader downloader, string name, IEnumerable<(string Url, string Paths)> targets)
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
    {
        Downloader = downloader;
        Targets = ((string Url, string Paths)[])[.. targets];
        Name = name;
    }
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public LoaderDownload(Downloader downloader, string name, Func<ValueTask<(string Url, string Paths)[]>> func)
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
    {
        Downloader = downloader;
        Targets = func;
        Name = name;
    }
    private readonly HashSet<DownloadTask> tasks = [];
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    public override double Process
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
    {
        get
        {
            double p = 0;
            lock (tasks)
                foreach (var task in tasks)
                    p += task.Progress;
            return p / tasks.Count;
        }
    }

#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    protected override async Task ExecuteAsync(CancellationToken token)
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
    {
        (string Url, string Paths)[] targets;
        switch (Targets)
        {
            case null:
                throw new NullReferenceException();
            case Func<ValueTask<(string Url, string Paths)[]>> func:
                Targets = targets = await func.Invoke();
                break;
            case (string Url, string Paths)[] tar:
                targets = tar;
                break;
        }
        lock (tasks)
            foreach (var (Url, Paths) in targets)
                tasks.Add(Downloader.Download(Url, Paths));
        await Task.WhenAll(tasks.Select(static t => t.WaitAsync()));
    }
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
    protected override ValueTask OnAbandon()
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
    {
        lock (tasks)
            foreach (var i in tasks)
                try { i.Cancel(); } catch { }
        return default;//Completed
    }

}
