using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
/// <summary>
/// LoaderTask的Awaiter
/// </summary>
public class LoaderAwaiter : INotifyCompletion, ICriticalNotifyCompletion
{
    private readonly struct OnCompleteEvent(Action action, SynchronizationContext? syncContext, ExecutionContext? execContext)
    {
        public Action Action { get; } = action;
        public SynchronizationContext? SyncContext { get; } = syncContext;
        public ExecutionContext? ExecContext { get; } = execContext;
        public readonly void ExecuteContinuation()
        {
            static void InvokeWithSyncContext(OnCompleteEvent completeEvent)
            {
                if (completeEvent.SyncContext is not null)
                    completeEvent.SyncContext.Post(static (state) => ((OnCompleteEvent)state!).Action.Invoke(), completeEvent);
                else
                {
                    try
                    {
                        RuntimeHelpers.EnsureSufficientExecutionStack();
                    }
                    catch (InsufficientExecutionStackException)
                    {
                        ThreadPool.UnsafeQueueUserWorkItem(static (state) =>
                        {
                            ((OnCompleteEvent)state!).Action.Invoke();
                        }, completeEvent);
                        return;
                    }
                    completeEvent.Action.Invoke();
                }
            }
            if (ExecContext is not null)
                ExecutionContext.Run(ExecContext, static (state) => InvokeWithSyncContext((OnCompleteEvent)state), this);
            else
                InvokeWithSyncContext(this);
        }
    }
    /// <summary>
    /// 等待器信息
    /// </summary>
    public class LoaderAwaiterInfomation
    {
        /// <summary>
        /// 当前是否需要等待
        /// </summary>
        public bool NeedAwait
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                if (!value)
                    OnCompleted?.Invoke();
            }
        } = false;
        /// <summary>
        /// 当 <see cref="LoaderAwaiter.LoaderAwaiterInfomation.NeedAwait"/> 由 <see langword="true"/> 切换为 <see langword="false"/> 时触发
        /// </summary>
        public event Action? OnCompleted;
    }
    private readonly LoaderAwaiterInfomation Infomation;
    /// <summary>
    /// LoaderTask的Awaiter
    /// </summary>
    public LoaderAwaiter(out LoaderAwaiterInfomation infomation)
    {
        Infomation = infomation = new LoaderAwaiterInfomation();
        Infomation.OnCompleted += () =>
        {
            OnCompleteEvent[] action;
            lock (locker)
            {
                action = [.. _continuation];
                _continuation.Clear();
            }
            foreach (var item in action)
                item.ExecuteContinuation();
        };
    }
    private readonly object locker = new object();
    private readonly List<OnCompleteEvent> _continuation = [];
    /// <summary>
    /// Awaiter是否完成。
    /// </summary>
    public bool IsCompleted => !Infomation.NeedAwait;

    /// <summary>
    /// 设定里是不会抛异常的......
    /// </summary>
    public void GetResult()
    {
    }

    /// <summary>
    /// <strong>这是状态机方法！你是SB吗！</strong>
    /// </summary>
    public void UnsafeOnCompleted(Action continuation)
    {
        Register(GetCurrent(continuation, null));
    }

    /// <summary>
    /// <strong>这是状态机方法！你是SB吗！</strong>
    /// </summary>
    public void OnCompleted(Action continuation)
    {
        Register(GetCurrent(continuation, ExecutionContext.Capture()));
    }
    private void Register(OnCompleteEvent ev)
    {
        lock (locker)
            if (!IsCompleted)
            {
                _continuation.Add(ev);
                return;
            }
        ev.ExecuteContinuation();
    }
    private OnCompleteEvent GetCurrent(Action action, ExecutionContext? context)
    {
        var syncContext = SynchronizationContext.Current;
        return new OnCompleteEvent(action, syncContext, context);
    }

}