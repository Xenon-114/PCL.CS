using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core.Loader;

/// <summary>
/// 代表一个Loader任务
/// </summary>
public abstract class LoaderBase
{
    private readonly object locker = new object();
    /// <summary>
    /// 任务名
    /// </summary>
    public virtual string Name { get => string.Empty; }
    /// <summary>
    /// 任务状态
    /// </summary>
    public LoaderState State { get; private set; } = LoaderState.Waiting;
    /// <summary>
    /// 任务进度
    /// </summary>
    public abstract double Process { get; }
    /// <summary>
    /// 实际任务
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    protected abstract Task ExecuteAsync(CancellationToken token);
    ///
    protected LoaderBase()
    {
        awaiter = new LoaderAwaiter(out awaiterInfomation);
    }
    ///
    [EditorBrowsable(EditorBrowsableState.Never)]
    public LoaderAwaiter GetAwaiter() => awaiter;
    private readonly LoaderAwaiter awaiter;
    private readonly LoaderAwaiter.LoaderAwaiterInfomation awaiterInfomation;
    /// <summary>
    /// 任务中出现的异常
    /// </summary>
    public Exception? Exception { get; private set; }
    /// <summary>
    /// 开始该异步任务
    /// </summary>
    public void Start(CancellationToken token)
    {
        lock (locker)
        {
            if (!canRestart) return;
            canRestart = false;
            awaiterInfomation.NeedAwait = true;
            Exception = null;
            State = LoaderState.Running;
            _ = Run(token);
            return;
        }
    }
    private bool canRestart = true;
    private async Task Run(CancellationToken token)
    {
        try
        {
            await Task.Yield();
            State = LoaderState.Running;
            await ExecuteAsync(token);
            State = LoaderState.Completed;
        }
        catch (OperationCanceledException ex)
        {
            State = LoaderState.Canceled;
            Exception = ex;
        }
        catch (Exception ex)
        {
            State = LoaderState.Failed;
            Exception = ex;
        }
        finally
        {
            canRestart = true;
            Thread.MemoryBarrier();
            awaiterInfomation.NeedAwait = false;
        }
    }
    /// <summary>
    /// 开始该异步任务
    /// </summary>
    public void Start() => Start(default);
}