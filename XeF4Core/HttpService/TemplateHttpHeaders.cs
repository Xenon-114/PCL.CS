using System;
using System.Reflection;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Collections;

namespace XeF4Core.HttpService;

internal static class TemplateHttpHeaders
{
    private static volatile ConstructorInfo? CtorOfRequest;
    private static readonly object locker_CtorOfRequest = new();
    public static HttpRequestHeaders NewRequestHeaders()
    {
        if (CtorOfRequest is null)//快检
            lock (locker_CtorOfRequest)//慢检
                CtorOfRequest ??= typeof(HttpRequestHeaders).GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, [], null)?? throw new MissingMethodException("目标运行时缺少 HttpRequestHeaders..ctor() 方法");
        return (HttpRequestHeaders)CtorOfRequest.Invoke(null);
    }
    private static volatile Action<HttpHeaders, HttpHeaders>? _addHeaders;
    private static readonly object locker_addHeaders = new();
    public static void AddHeaders(this HttpHeaders targetHeader, HttpHeaders sourceHeaders)
    {
        if (_addHeaders is null)//快检
            lock (locker_addHeaders)
                if (_addHeaders is null)//慢检
                {
                    MethodInfo method = typeof(HttpHeaders).GetMethod("AddHeaders", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [typeof(HttpHeaders)], null) ?? throw new MissingMethodException("目标运行时缺少 HttpHeaders.AddHeaders(HttpHeaders) 方法");
                    _addHeaders = (Action<HttpHeaders, HttpHeaders>)Delegate.CreateDelegate(typeof(Action<HttpHeaders, HttpHeaders>), method);
                }
        _addHeaders.Invoke(targetHeader, sourceHeaders);
    }
}