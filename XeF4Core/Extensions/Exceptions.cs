namespace System;
/// <summary>
/// 不可能的异常
/// </summary>
public sealed class ImpossibleException : Exception
{
    private const string defaultMessage = "这个异常不可能被抛出。请打死Microsoft来解决问题";
    /// <summary>
    /// 不可能的异常
    /// </summary>
    public ImpossibleException() : base(defaultMessage) { }
    /// <summary>
    /// 不可能的异常
    /// </summary>
    public ImpossibleException(string message) : base(message) { }
    /// <summary>
    /// 不可能的异常
    /// </summary>
    public ImpossibleException(string message, Exception innerException) : base(message, innerException) { }
    /// <summary>
    /// 不可能的异常
    /// </summary>
    public ImpossibleException(Exception innerException) : base(defaultMessage, innerException) { }
    /// <summary>
    /// 不可能的异常
    /// </summary>
    public ImpossibleException(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context) : base(info, context) { }
}