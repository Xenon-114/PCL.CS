using System.Collections.Generic;
using System.Threading.Tasks;
using XeF4Core;

namespace System.Threading.Tasks;

/// <summary>
/// 提供一个手动控制Task状态的方法
/// </summary>
public class TaskCompletionSource
{
    private readonly object locker = new();
    private TaskCompletionSource<ValueTuple> Inner
    {
        get
        {
            if (field is not null) return field;
            lock (locker)
                return field ??= new();
        }
    }
    /// <summary>
    /// 提供一个手动控制Task状态的方法
    /// </summary>
    public TaskCompletionSource() { }
    /// <summary>
    /// 提供一个手动控制Task状态的方法
    /// </summary>
    public TaskCompletionSource(TaskCreationOptions creationOptions) => Inner = new(creationOptions);

    /// <summary>
    /// 提供一个手动控制Task状态的方法
    /// </summary>
    public TaskCompletionSource(object? state) => Inner = new(state);

    /// <summary>
    /// 提供一个手动控制Task状态的方法
    /// </summary>
    public TaskCompletionSource(object? state, TaskCreationOptions creationOptions) => Inner = new(state, creationOptions);

    /// <summary>
    /// 获得对应的 <see cref="System.Threading.Tasks.Task"/>
    /// </summary>
    public Task Task => Inner.Task;
    /// <summary>
    /// 将 <see cref="TaskCompletionSource.Task"/> 取消
    /// </summary>
    public void SetCanceled() => Inner.SetCanceled();
    /// <summary>
    /// 设置异常
    /// </summary>
    public void SetException(Exception exception) => Inner.SetException(exception);
    /// <summary>
    /// 设置异常
    /// </summary>
    public void SetException(IEnumerable<Exception> exceptions) => Inner.SetException(exceptions);
    /// <summary>
    /// 标记完成
    /// </summary>
    public void SetResult() => Inner.SetResult(default);
    /// <summary>
    /// 尝试取消
    /// </summary>
    /// <returns>当为 <see langword="true"/> 时，操作成功</returns>
    public bool TrySetCanceled() => Inner.TrySetCanceled();
    /// <summary>
    /// 尝试设置异常
    /// </summary>
    /// <returns>当为 <see langword="true"/> 时，操作成功</returns>
    public bool TrySetException(Exception exception) => Inner.TrySetException(exception);
    /// <summary>
    /// 尝试设置异常
    /// </summary>
    /// <returns>当为 <see langword="true"/> 时，操作成功</returns>
    public bool TrySetException(IEnumerable<Exception> exceptions) => Inner.TrySetException(exceptions);

    /// <summary>
    /// 尝试标记完成
    /// </summary>
    /// <returns>当为 <see langword="true"/> 时，操作成功</returns>
    public bool TrySetResult() => Inner.TrySetResult(default);
    ///
    public System.Runtime.CompilerServices.TaskAwaiter GetAwaiter() => Task.GetAwaiter();
}
