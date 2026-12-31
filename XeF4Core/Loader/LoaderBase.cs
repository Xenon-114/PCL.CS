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
            await RunContinuation(PreActions);
            await ExecuteAsync(token);
            {
                Continuation[] continuations;
                lock (Continuations)
                    continuations = [.. Continuations];
                ValueTask[] tasks = new ValueTask[continuations.Length];
                for (int i = 0; i < continuations.Length; i++)
                    tasks[i] = continuations[i].Invoke();
                foreach (var task in tasks)
                    await task;
            }
            State = LoaderState.Completed;
        }
        catch (OperationCanceledException ex)
        {
            State = LoaderState.Canceled;
            Exception = ex;
        }
        catch (Exception ex)
        {
            try { await RunContinuation(ExceptionContinuations); } catch { }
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
    private static async ValueTask RunContinuation(List<Continuation> Continuations)
    {
        Continuation[] continuations;
        lock (Continuations)
        {
            continuations = [.. Continuations];
            Continuations.RemoveAll(static ctn => ctn.IsOnce);
        }
        ValueTask[] tasks = new ValueTask[continuations.Length];
        List<Exception>? exceptions = null;
        for (int i = 0; i < continuations.Length; i++)
            try { tasks[i] = continuations[i].Invoke(); } catch (Exception ex) { if (!continuations[i].IgnoreException) (exceptions ??= []).Add(ex); }
        for (int i = 0; i < continuations.Length; i++)
            try { await tasks[i]; } catch (Exception ex) { if (!continuations[i].IgnoreException) (exceptions ??= []).Add(ex); }

        if (exceptions is not null) throw new AggregateException("等待并行任务时出现一个或多个异常", exceptions);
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
    private class Continuation
    {
        public bool IsOnce { get; }
        public bool IgnoreException { get; }
        protected Continuation(bool isOnce, bool ignoreException)
        {
            Action = null!;
            IsOnce = isOnce;
            IgnoreException = ignoreException;
        }
        public Continuation(Func<ValueTask> action, bool isOnce, bool ignoreException) : this(isOnce, ignoreException)
        {
            Action = action;
        }
        public Func<ValueTask> Action { get; }
        public virtual ValueTask Invoke() => Action.Invoke();

    }
    private sealed class Continuation<T> : Continuation
    {
        public T AsyncState { get; }
        public new Func<T, ValueTask> Action { get; }
        public Continuation(T asyncState, Func<T, ValueTask> action, bool isOnce, bool ignoreException) : base(isOnce, ignoreException)
        {
            AsyncState = asyncState;
            Action = action;
        }
        public override ValueTask Invoke() => Action.Invoke(AsyncState);
    }
    private List<Continuation> Continuations { get; } = [];
    private List<Continuation> PreActions { get; } = [];
    private List<Continuation> ExceptionContinuations { get; } = [];

    private static void AddContinuation(List<Continuation> list, Continuation continuation)
    {
        lock (list)
            list.Add(continuation);
    }

    #region ContinueWith
    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Action action, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation<Action>(action, static act => { act.Invoke(); return default; }, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Func<ValueTask> action, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation(action, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Func<Task> action, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation<Func<Task>>(action, static async act => { await act.Invoke(); }, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Action<T> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation<(Action<T> act, T state)>((action, asyncState), static state => { state.act.Invoke(state.state); return default; }, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Func<T, ValueTask> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation<T>(asyncState, action, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Func<T, Task> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(Continuations, new Continuation<(Func<T, Task> act, T state)>((action, asyncState), static async state => { await state.act.Invoke(state.state); }, isOnce, ignoreException));

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Action action) => ContinueWith(action, false, false);

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Func<ValueTask> action) => ContinueWith(action, false, false);

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith(Func<Task> action) => ContinueWith(action, false, false);

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Action<T> action, T asyncState) => ContinueWith(action, asyncState, false, false);

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Func<T, ValueTask> action, T asyncState) => ContinueWith(action, asyncState, false, false);

    /// <summary>
    /// 执行延续
    /// </summary>
    /// <remarks>
    /// 将在任务成功时完成
    /// 其抛出的异常也会计入任务异常
    /// </remarks>
    public void ContinueWith<T>(Func<T, Task> action, T asyncState) => ContinueWith(action, asyncState, false, false);

    #endregion

    #region ActionBefore

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Action action, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation<Action>(action, static act => { act.Invoke(); return default; }, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<ValueTask> action, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation(action, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<Task> action, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation<Func<Task>>(action, static async act => { await act.Invoke(); }, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Action<T> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation<(Action<T> act, T state)>((action, asyncState), static state => { state.act.Invoke(state.state); return default; }, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Func<T, ValueTask> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation<T>(asyncState, action, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Func<T, Task> action, T asyncState, bool isOnce, bool ignoreException) =>
        AddContinuation(PreActions, new Continuation<(Func<T, Task> act, T state)>((action, asyncState), static async state => { await state.act.Invoke(state.state); }, isOnce, ignoreException));

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Action action) => ActionBefore(action, false, false);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<ValueTask> action) => ActionBefore(action, false, false);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<Task> action) => ActionBefore(action, false, false);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Action<T> action, T asyncState) => ActionBefore(action, asyncState, false, false);
    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Func<T, ValueTask> action, T asyncState) => ActionBefore(action, asyncState, false, false);
    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore<T>(Func<T, Task> action, T asyncState) => ActionBefore(action, asyncState, false, false);


    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Action<object> action, object asyncState, bool isOnce, bool ignoreException) =>
        ActionBefore<object>(action, asyncState, isOnce, ignoreException);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<object, ValueTask> action, object asyncState, bool isOnce, bool ignoreException) =>
        ActionBefore<object>(action, asyncState, isOnce, ignoreException);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<object, Task> action, object asyncState, bool isOnce, bool ignoreException) =>
        ActionBefore<object>(action, asyncState, isOnce, ignoreException);

    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Action<object> action, object asyncState) => ActionBefore<object>(action, asyncState, false, false);
    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<object, ValueTask> action, object asyncState) => ActionBefore<object>(action, asyncState, false, false);
    /// <summary>
    /// 执行先导
    /// </summary>
    /// <remarks>
    /// 将在任务开始时完成
    /// 其抛出的异常会导致任务无法开始
    /// </remarks>
    public void ActionBefore(Func<object, Task> action, object asyncState) => ActionBefore<object>(action, asyncState, false, false);

    #endregion

    #region ExceptionWith

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Action action, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation<Action>(action, static act => { act.Invoke(); return default; }, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Func<ValueTask> action, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation(action, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Func<Task> action, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation<Func<Task>>(action, static async act => { await act.Invoke(); }, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Action<T> action, T asyncState, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation<(Action<T> act, T state)>((action, asyncState), static state => { state.act.Invoke(state.state); return default; }, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Func<T, ValueTask> action, T asyncState, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation<T>(asyncState, action, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Func<T, Task> action, T asyncState, bool isOnce) =>
        AddContinuation(ExceptionContinuations, new Continuation<(Func<T, Task> act, T state)>((action, asyncState), static async state => { await state.act.Invoke(state.state); }, isOnce, true));

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Action action) => ExceptionWith(action, false);

    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Func<ValueTask> action) => ExceptionWith(action, false);
    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith(Func<Task> action) => ExceptionWith(action, false);
    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Action<T> action, T asyncState) => ExceptionWith(action, asyncState, false);
    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Func<T, ValueTask> action, T asyncState) => ExceptionWith(action, asyncState, false);
    /// <summary>
    /// 执行异常延续
    /// </summary>
    /// <remarks>
    /// 将在任务出现异常时完成
    /// 其抛出的异常会被忽略
    /// </remarks>
    public void ExceptionWith<T>(Func<T, Task> action, T asyncState) => ExceptionWith(action, asyncState, false);

    #endregion
}