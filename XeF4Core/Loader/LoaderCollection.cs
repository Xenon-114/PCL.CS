using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.Loader;
/// <summary>
/// 一个Loader任务组合
/// </summary>
public class LoaderCollection : LoaderBase
{
    /// <inheritdoc/>
    public override string Name { get; }
    /// <summary>
    /// 一个Loader任务组合
    /// </summary>
    public LoaderCollection(string name)
    {
        Name = name;
    }
    private async Task<LoaderBase> RunTaskAsync(LoaderBase loader, CancellationToken token)
    {
        loader.Start(token);
        await loader;
        return loader;
    }
    /// <summary>
    /// 子加载器列表
    /// </summary>
    public IReadOnlyList<LoaderBase> Loaders => loaders;
    private readonly List<LoaderBase> loaders = [];
    private Dictionary<LoaderBase, List<LoaderBase>> ByDeps { get; } = [];
    private Dictionary<LoaderBase, LoaderBase[]> Deps { get; } = [];
    private readonly Dictionary<LoaderBase, double> weights = [];
    private readonly HashSet<LoaderBase> succeedTasks = [];
    /// <summary>
    /// 设置一个任务在任务组进度中的权重
    /// </summary>
    public void SetProcessWeight(LoaderBase task, double w) => weights[task] = w;
    /// <summary>
    /// 获取一个任务在任务组进度中的权重
    /// </summary>
    public double GetProcessWeight(LoaderBase task)
    {
        if (weights.TryGetValue(task, out var w))
            return w;
        else
            return 1;
    }
    /// <summary>
    /// 往集合里添加一个任务
    /// </summary>
    /// <param name="task">任务</param>
    /// <param name="dependencies">依赖项</param>
    public void AddTask(LoaderBase task, params LoaderBase[]? dependencies)
    {
        lock (loaders)
        {
            if (loaders.Contains(task)) throw new InvalidOperationException("无法重复添加任务");
            List<LoaderBase> deps = new();
            if (!dependencies.IsNullOrEmpty())
                foreach (var dp in dependencies)
                {
                    if (deps.Contains(dp)) continue;
                    if (!loaders.Contains(dp)) throw new InvalidOperationException("未找到依赖项");
                    deps.Add(dp);
                }
            foreach (var dp in deps)
            {
                if (!ByDeps.TryGetValue(dp, out var list))
                    ByDeps[dp] = list = [];
                list.Add(task);
            }
            LoaderBase[] depsArr = [.. deps];
            loaders.Add(task);
            Deps.Add(task, depsArr);
            UpdateTask(task);
        }
    }
    private HashSet<LoaderBase> ImportantLoaders { get; } = [];
    private Dictionary<LoaderBase, int> LoaderImportance { get; } = [];
    private void __AddLoaderImp(LoaderBase loader, int value)
    {
        if (LoaderImportance.TryGetValue(loader, out var v))
            LoaderImportance[loader] = v + value;
        else
            LoaderImportance[loader] = value;
        if (LoaderImportance[loader] == 0) LoaderImportance.Remove(loader);
    }
    private int GetLoaderImp(LoaderBase loader)
    {
        if (LoaderImportance.TryGetValue(loader, out var v))
            return v;
        else
            return 0;
    }
    private void AddImp(LoaderBase loader)
    {
        __AddLoaderImp(loader, 1);
        if (Deps.TryGetValue(loader, out var dps))
            foreach (var l in dps)
            {
                AddImp(l);
            }
    }
    private void RemoveImp(LoaderBase loader)
    {
        __AddLoaderImp(loader, -1);
        if (Deps.TryGetValue(loader, out var dps))
            foreach (var l in dps)
            {
                RemoveImp(l);
            }
    }
    /// <summary>
    /// 设置某一个任务是重要任务
    /// </summary>
    /// <param name="loader"></param>
    /// <exception cref="ArgumentException"></exception>
    public void SetImportantTask(LoaderBase loader)
    {
        if (!loaders.Contains(loader)) throw new ArgumentException("目标任务必须存在于任务列表里");
        if (ImportantLoaders.Contains(loader)) return;
        ImportantLoaders.Add(loader);
        AddImp(loader);
    }
    /// <summary>
    /// 设置某一个任务不是重要任务
    /// </summary>
    /// <param name="loader"></param>
    /// <exception cref="ArgumentException"></exception>
    public void RemoveImportantTask(LoaderBase loader)
    {
        if (!loaders.Contains(loader)) throw new ArgumentException("目标任务必须存在于任务列表里");
        if (!ImportantLoaders.Contains(loader)) return;
        ImportantLoaders.Remove(loader);
        RemoveImp(loader);
    }
    private List<Task<LoaderBase>> RunningTasks { get; } = [];
    private HashSet<LoaderBase> UseableLoader { get; } = [];

    private void UpdateTask(LoaderBase loader)
    {
        if (Deps.TryGetValue(loader, out var dps))
            foreach (var i in dps)
            {
                if (!succeedTasks.Contains(i)) return;
            }
        lock (UseableLoader)
            UseableLoader.Add(loader);
    }
    private readonly Queue<LoaderBase> failureOfUnimpLoaders = [];
    /// <inheritdoc/>
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while (failureOfUnimpLoaders.Count > 0) UseableLoader.Add(failureOfUnimpLoaders.Dequeue());
        while (true)
        {
            if (RunningTasks.Count == 0 && UseableLoader.Count == 0)
            {
                foreach (var i in ImportantLoaders)
                {
                    if (!succeedTasks.Contains(i)) throw new Exception("任务未能完成");
                }
                return;
            }
            lock (UseableLoader)
            {
                foreach (var i in UseableLoader)
                    RunningTasks.Add(RunTaskAsync(i, token));
                UseableLoader.Clear();
            }
            var task = await Task.WhenAny(RunningTasks);
            RunningTasks.Remove(task);
            var loader = await task;
            if (token.IsCancellationRequested)
            {
                void FinishTask(LoaderBase loader)
                {
                    if (loader.State is LoaderState.Completed)
                    {
                        succeedTasks.Add(loader);
                        if (ByDeps.TryGetValue(loader, out var bdps))
                            foreach (var i in bdps)
                            {
                                UpdateTask(i);
                            }
                    }
                    else
                    {
                        lock (UseableLoader)
                            UseableLoader.Add(loader);
                    }
                }
                FinishTask(loader);
                while (RunningTasks.Count > 0)
                {
                    task = await Task.WhenAny(RunningTasks);
                    RunningTasks.Remove(task);
                    loader = await task;
                    FinishTask(loader);
                }
                token.ThrowIfCancellationRequested();
                return;
            }
            if (loader.State != LoaderState.Completed)
            {
                if (GetLoaderImp(loader) != 0)
                {
                    lock (UseableLoader)
                        UseableLoader.Add(loader);
                    throw loader.Exception ?? new Exception($"重要任务 [{loader.Name}] 未能完成"); ;
                }
                else
                {
                    failureOfUnimpLoaders.Enqueue(loader);
                    continue;
                }
            }
            succeedTasks.Add(loader);
            if (ByDeps.TryGetValue(loader, out var bdps))
                foreach (var i in bdps)
                {
                    UpdateTask(i);
                }
        }
    }
    /// <inheritdoc/>
    public override double Process
    {
        get
        {
            double val = 0;
            double w = 0;
            if (loaders.Count == 0) return 1;
            lock (loaders)
                foreach (var i in loaders)
                {
                    double weight = GetProcessWeight(i);
                    w += weight;
                    if (i.State == LoaderState.Failed || i.State == LoaderState.Canceled || i.State == LoaderState.Completed)
                        val += 1.0 * weight;
                    else
                        val += i.Process * weight;
                }
            if (w == 0) return 1;
            return val / w;
        }
    }
    /// <inheritdoc/>
    protected override async ValueTask OnAbandon()
    {
        await base.OnAbandon();
        foreach (var i in loaders)
            if (i.State is not LoaderState.Waiting)
            {
                if (i.State is LoaderState.Running)
                {
                    i.Cancel();
                    await i;
                }
                await i.DisposeAsync();
            }
    }
}