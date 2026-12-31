using System;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.Loader;
/// <summary>
/// 加载任务
/// </summary>
public class LoaderTask : LoaderBase
{
    private Func<CancellationToken, LoaderTaskInfo, Task> Action { get; }
    /// <inheritdoc/>
    public override string Name { get; }
    /// <summary>
    /// 加载任务
    /// </summary>
    public LoaderTask(Action<CancellationToken, LoaderTaskInfo> act, string name)
    {
        Action = async (token, info) => act.Invoke(token, info);
        Name = name;
    }
    /// <summary>
    /// 加载任务
    /// </summary>
    public LoaderTask(Func<CancellationToken, LoaderTaskInfo, Task> act, string name)
    {
        Action = act;
        Name = name;
    }
    /// <inheritdoc/>
    protected override Task ExecuteAsync(CancellationToken token)
    {
        return Action.Invoke(token, Info);
    }
    /// <inheritdoc/>
    public override double Process
    {
        get => Info.Process switch
        {
            double value => value,
            Func<double> func => func.Invoke()
        };
    }

    /// <summary>
    /// 任务信息
    /// </summary>
    public class LoaderTaskInfo
    {
        internal LoaderTaskInfo()
        { }
        ///
        public Union<double, Func<double>> Process { get; set; }
    }
    private LoaderTaskInfo Info = new();
}