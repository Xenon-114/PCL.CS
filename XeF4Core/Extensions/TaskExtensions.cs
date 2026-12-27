using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core;
/// <summary>
/// 对于Task的扩展
/// </summary>
public static class TaskExtensions
{
    extension(Task task)
    {
        /// <summary>
        /// 注册一个异步回调
        /// </summary>
        /// <param name="awaitable"></param>
        /// <returns></returns>
        public static Action OnAction(out NotifyAwaitable awaitable)
        {
            awaitable = new NotifyAwaitable(out var action);
            return action;
        }
        /// <summary>
        /// 注册一个异步回调
        /// </summary>
        /// <param name="awaitable"></param>
        /// <returns></returns>
        public static EventHandler OnEvent(out NotifyAwaitable awaitable)
        {
            awaitable = new NotifyAwaitable<EventArgs>(out var action);
            return (s, e) => action.Invoke(e);
        }
        ///
        public async Task<Exception?> Try()
        {
            try { await task; }
            catch (Exception ex)
            {
                return ex;
            }
            return null;
        }
    }
    extension<T>(Task<T> task)
    {
        /// <summary>
        /// 注册一个异步回调
        /// </summary>
        /// <param name="awaitable"></param>
        /// <returns></returns>
        public static Action<T> OnAction(out NotifyAwaitable<T> awaitable)
        {
            awaitable = new NotifyAwaitable<T>(out var action);
            return action;
        }
        /// <summary>
        /// 注册一个异步回调
        /// </summary>
        /// <param name="awaitable"></param>
        /// <returns></returns>
        public static EventHandler<T> OnEvent(out NotifyAwaitable<T> awaitable)
        {
            awaitable = new NotifyAwaitable<T>(out var action);
            return (s, e) => action.Invoke(e);
        }
        ///
        public async Task<TaskResult<T>> Try()
        {
            try { return await task; }
            catch (Exception ex)
            {
                return ex;
            }
        }
    }
    ///
    public readonly union TaskResult<T>(T,Exception);
    extension<T>(TaskCompletionSource<T> task)
    {
        ///
        public System.Runtime.CompilerServices.TaskAwaiter<T> GetAwaiter() => task.Task.GetAwaiter();
    }
}
/// <summary>
/// 表示一个显式回调
/// </summary>
public class NotifyAwaitable
{
    private protected readonly struct OnCompleteEvent(Action action, SynchronizationContext? syncContext, ExecutionContext? execContext)
    {
        public Action Action { get; } = action;
        public SynchronizationContext? SyncContext { get; } = syncContext;
        public ExecutionContext? ExecContext { get; } = execContext;
        public readonly void ExecuteContinuation()
        {
            InvokeWithSyncContext(this);
            static void InvokeWithSyncContext(OnCompleteEvent completeEvent)
            {
                if (completeEvent.SyncContext is not null)
                    completeEvent.SyncContext.Post(static (state) => InvokeAction((OnCompleteEvent)state), completeEvent);
                else
                {
                    // try
                    // {
                    //     RuntimeHelpers.EnsureSufficientExecutionStack();
                    // }
                    // catch
                    // {
                    ThreadPool.UnsafeQueueUserWorkItem(static (state) =>
                    {
                        InvokeAction((OnCompleteEvent)state);
                    }, completeEvent);
                    return;
                    // }
#pragma warning disable CS0162 // 检测到无法访问的代码
                    InvokeAction(completeEvent);
#pragma warning restore CS0162 // 检测到无法访问的代码
                }
            }
            static void InvokeAction(OnCompleteEvent completeEvent)
            {
                try
                {
                    if (completeEvent.ExecContext is not null)
                        ExecutionContext.Run(completeEvent.ExecContext, static (state) => ((OnCompleteEvent)state).Action.Invoke(), completeEvent);
                    else
                        completeEvent.Action.Invoke();
                }
                catch (Exception ex)//哪个SB抛了个异常出来
                {
                    Debug.WriteLine(ex);
                }
            }
        }
    }
    ///
    protected NotifyAwaitable() { }
    ///
    public NotifyAwaitable(out Action notice)
    {
        notice = NoticeComplete;
    }
    ///
    public NotifyAwaitable(CancellationToken token, out Action notice) : this(out notice)
    {
        TrySetCancel(token);
    }
    /// <summary>
    /// 设置取消
    /// </summary>
    /// <param name="token"></param>
    public bool TrySetCancel(CancellationToken token)
    {
        lock (_continuation)
        {
            if (IsCompleted) return false;
            if (token.IsCancellationRequested)
            {
                Complete();
                return false;
            }
            if (token.CanBeCanceled)
            {
                var reg = token.Register(static state => ((NotifyAwaitable)state).SetException(new TaskCanceledException()), this);
                OnCompleted(new OnCompleteEvent(reg.Dispose, null, null));
            }
            return true;
        }
    }
    /// <summary>
    /// 取消任务
    /// </summary>
    public void Cancel() => SetException(new TaskCanceledException());
    /// <summary>
    /// 设置出现的异常
    /// </summary>
    public void SetException(Exception ex) => TrySetException(ex);

    /// <summary>
    /// 设置出现的异常
    /// </summary>
    public bool TrySetException(Exception ex)
    {
        lock (_continuation)
        {
            if (IsCompleted) return false;
            exception = ex;
            Complete();
        }
        return true;
    }
    private void NoticeComplete() => Complete();
    private protected bool Complete()
    {
        if (IsCompleted) return false;
        lock (_continuation)
        {
            if (IsCompleted) return false;
            _isCompleted = true;
        }
        foreach (var item in _continuation)
            item.ExecuteContinuation();
        return true;
    }

    /// <summary>
    /// 任务是否完成
    /// </summary>
    public bool IsCompleted { get => _isCompleted; }
    private volatile bool _isCompleted;
    private readonly List<OnCompleteEvent> _continuation = [];
    private protected object Locker => _continuation;
    private protected void OnCompleted(OnCompleteEvent completeEvent)
    {
        lock (_continuation)
            if (!IsCompleted)
            {
                _continuation.Add(completeEvent);
                return;
            }
        completeEvent.ExecuteContinuation();
    }
    private protected Exception? exception;
    ///
    public NotifyAwaiter GetAwaiter() => new(this);
    ///
    public readonly struct NotifyAwaiter(NotifyAwaitable awaitable) : INotifyCompletion, ICriticalNotifyCompletion
    {
        private readonly NotifyAwaitable parent = awaitable;
        ///
        public bool IsCompleted => parent.IsCompleted;
        ///
        public void OnCompleted(Action continuation) => parent.OnCompleted(GetCurrent(continuation, ExecutionContext.Capture()));
        ///
        public void UnsafeOnCompleted(Action continuation) => parent.OnCompleted(GetCurrent(continuation, null));
        ///
        public void GetResult()
        {
            if (parent.IsCompleted && parent.exception is not null) throw parent.exception;
            if (!parent.IsCompleted)
                throw new InvalidOperationException();
        }
    }
    private protected static OnCompleteEvent GetCurrent(Action action, ExecutionContext? context)
    {
        var syncContext = SynchronizationContext.Current;
        return new OnCompleteEvent(action, syncContext, context);
    }
}

/// <summary>
/// 表示一个显式回调
/// </summary>
public class NotifyAwaitable<T> : NotifyAwaitable
{
    private T? result;
    ///
    public new readonly struct NotifyAwaiter(NotifyAwaitable<T> awaitable) : INotifyCompletion, ICriticalNotifyCompletion
    {
        private readonly NotifyAwaitable<T> parent = awaitable;
        ///
        public bool IsCompleted => parent.IsCompleted;
        ///
        public void OnCompleted(Action continuation) => parent.OnCompleted(GetCurrent(continuation, ExecutionContext.Capture()));
        ///
        public void UnsafeOnCompleted(Action continuation) => parent.OnCompleted(GetCurrent(continuation, null));
        ///
        public T GetResult()
        {
            if (parent.IsCompleted)
            {
                if (parent.exception is not null) throw parent.exception;
                return parent.result!;
            }
            throw new InvalidOperationException();
        }
    }
    ///
    public new NotifyAwaiter GetAwaiter() => new(this);
    private void NoticeComplete(T result)
    {
        lock (Locker)
        {
            if (IsCompleted) return;
            this.result = result;
            Complete();
        }
    }
    ///
    public NotifyAwaitable(out Action<T> action)
    {
        action = NoticeComplete;
    }

    ///
    public NotifyAwaitable(CancellationToken token, out Action<T> notice) : this(out notice)
    {
        if (token.CanBeCanceled)
        {
            var reg = token.Register(static state => ((NotifyAwaitable<T>)state).SetException(new TaskCanceledException()), this);
            OnCompleted(new OnCompleteEvent(reg.Dispose, null, null));
        }
    }
}