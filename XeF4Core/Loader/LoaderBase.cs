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
public abstract class LoaderBase : IAsyncDisposable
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
    private readonly LoaderAwaiter.LoaderAwaiterInformation awaiterInfomation;
    /// <summary>
    /// 任务中出现的异常
    /// </summary>
    public Exception? Exception { get; private set; }
    /// <summary>
    /// 开始该异步任务
    /// </summary>
    public void Start(CancellationToken token)
    {
        ThrowIfDisposed();
        lock (locker)
        {
            ThrowIfDisposed();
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
        CancellationTokenSource cts;
        cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        token = cts.Token;
        Action cel = () =>
        {
            if (!cts.IsCancellationRequested)
                cts.Cancel();
        };
        try
        {
            OnCancel += cel;
            State = LoaderState.Running;
            await Task.Yield();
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
            OnCancel -= cel;
            cts.Dispose();
            canRestart = true;
            Thread.MemoryBarrier();
            awaiterInfomation.NeedAwait = false;
        }
    }
    private event Action? OnCancel;
    /// <summary>
    /// 取消任务
    /// </summary>
    public void Cancel() => OnCancel?.Invoke();

    /// <summary>
    /// 开始该异步任务
    /// </summary>
    public void Start() => Start(default);

    private volatile bool _disposed = false;
    ///
    protected void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(this.Name);
    }
    /// <summary>
    /// 放弃并释放一个任务
    /// </summary>
    public async ValueTask DisposeAsync(bool UseWhenComplete)
    {
        if (_disposed) return;
        if (State is LoaderState.Waiting || State is LoaderState.Running) throw new InvalidOperationException("请先取消任务");
        _disposed = true;
        if (State is not LoaderState.Completed)
            await OnAbandon();
        else if (UseWhenComplete)
            await OnAbandon();
        await OnDispose();
    }
    /// <summary>
    /// 当释放时执行
    /// </summary>
    protected virtual async ValueTask OnDispose() { }
    /// <summary>
    /// 释放一个任务
    /// </summary>
    public ValueTask DisposeAsync() => DisposeAsync(false);
    /// <summary>
    /// 放弃时
    /// </summary>
    protected virtual async ValueTask OnAbandon() { }
}