using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace XeF4Core;

/// <summary>
/// 异步版本的ManualResetEvent
/// </summary>
public class AsyncManualResetEvent
{
    /// <summary>
    /// 等待器
    /// </summary>
    public abstract class AsyncManualResetEventAwaiter : INotifyCompletion
    {
        /// <summary>
        /// 任务是否完成
        /// </summary>
        public abstract bool IsCompleted { get; }
        /// <summary>
        /// 获得结果
        /// </summary>
        public abstract void GetResult();
        /// <summary>
        /// 注册一个回调。
        /// </summary>
        public abstract void OnCompleted(Action continuation);
        internal abstract bool UnoverridableLock { get; }
    }
    private abstract class ExceptionThrower
    {
        public abstract void Throw();
    }
    private sealed class EventAwaiter : AsyncManualResetEventAwaiter
    {
        public ExceptionThrower? Exception
        {
            get;
            set
            {
                if (field == value) return;
                field = value;
                if (value is not null)
                    Invoke();
            }
        } = null;
        private void Invoke()
        {
            Action? action;
            lock (locker)
            {
                action = _continuation;
                _continuation = null;
            }
            action?.Invoke();
        }
        private readonly object locker = new object();
        private Action? _continuation;
        public override bool IsCompleted => Exception is not null;
        internal override bool UnoverridableLock => throw new NotImplementedException();
        public override void GetResult()
        {
            var Ex = Exception;
            if (Ex is null) return;
            Ex.Throw();
        }
        public override void OnCompleted(Action continuation)
        {
            lock (locker)
            {
                if (!IsCompleted)
                {
                    _continuation += continuation;
                    return;
                }
            }
            continuation.Invoke();
        }
    }
    private sealed class EmptyResult : ExceptionThrower
    {
        public override void Throw() { }
    }
    private sealed class ExceptionResult : ExceptionThrower
    {
        private readonly Exception _exception;
        public ExceptionResult(Exception exception)
        {
            _exception = exception;
        }
        public override void Throw()
        {
            throw _exception;
        }
    }
    private readonly EventAwaiter awaiter = new();
    /// <summary>
    /// GetAwaiter
    /// </summary>
    /// <returns></returns>
    public AsyncManualResetEventAwaiter GetAwaiter() => awaiter;
    /// <summary>
    /// 等待一次信号
    /// </summary>
    /// <returns></returns>
    public async Task Wait() => await this;
    private readonly EmptyResult _empty = new();
    /// <summary>
    /// 设置结果
    /// </summary>
    public void Set() => awaiter.Exception = _empty;
    /// <summary>
    /// 设置异常结果
    /// </summary>
    public void Set(Exception exception) => awaiter.Exception = new ExceptionResult(exception);
    /// <summary>
    /// 重置状态
    /// </summary>
    public void Reset() => awaiter.Exception = null;
}
