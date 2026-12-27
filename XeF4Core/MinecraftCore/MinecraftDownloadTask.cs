using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System;
using XeF4Core.Loader;
using System.Threading;

namespace XeF4Core.MinecraftCore;
#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
public class MinecraftDownloadTask : LoaderCollection
{
    public MinecraftDownloadTask(string name) : base(name)
    {
    }
    internal TaskCompletionSource<Minecraft> source = new ();
    public Task<Minecraft> Result => source.Task;
}
#region 下载任务
public class FileCheckTask : IMyTask
{
    public double Progress
    {
        get
        {
            double progress = 0;
            lock (downloads)
            {
                if (downloads.Count == 0) return 1;
                foreach (var download in downloads)
                {
                    if (download.Progress is not double.NaN)
                        progress += download.Progress;
                }
                progress /= downloads.Count;
            }
            return progress;
        }
    }
    public List<DownloadTask> downloads { get; } = new();
    public string Name { get; } = "文件校验";
    public Task Task
    {
        get
        {
            lock (downloads)
                if (_Task is null)
                {
                    List<Task> tasks = new();
                    foreach (var download in downloads)
                    {
                        tasks.Add(download.WaitAsync());
                    }
                    _Task = Task.WhenAll(tasks);
                }
            return _Task;
        }
    }
    private Task? _Task = null;
    public TaskAwaiter GetAwaiter()
    {
        if (Task is null) throw new NullReferenceException();
        return Task.GetAwaiter();
    }
    public void Wait()
    {
        if (Task is null) throw new NullReferenceException();
        Task.Wait();
    }
    public Task WaitAsync()
    {
        if (Task is null) throw new NullReferenceException();
        return Task;
    }
}
public class AssetsCheckTask : IMyTask
{
    public double Progress
    {
        get
        {
            double progress = 0;
            lock (downloads)
            {
                if (downloads.Count == 0) return 1;
                foreach (var download in downloads)
                {
                    if (download.Progress is not double.NaN)
                        progress += download.Progress;
                }
                progress /= downloads.Count;
            }
            return progress;
        }
    }
    public List<DownloadTask> downloads { get; } = new();
    public string Name { get; } = "文件校验";
    public Task Task
    {
        get
        {
            lock (downloads)
                if (_Task is null)
                {
                    List<Task> tasks = new();
                    foreach (var download in downloads)
                    {
                        tasks.Add(download.WaitAsync());
                    }
                    _Task = Task.WhenAll(tasks);
                }
            return _Task;
        }
    }
    private Task? _Task = null;
    public TaskAwaiter GetAwaiter()
    {
        if (Task is null) throw new NullReferenceException();
        return Task.GetAwaiter();
    }
    public void Wait()
    {
        if (Task is null) throw new NullReferenceException();
        Task.Wait();
    }
    public Task WaitAsync()
    {
        if (Task is null) throw new NullReferenceException();
        return Task;
    }
}
#endregion
#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释