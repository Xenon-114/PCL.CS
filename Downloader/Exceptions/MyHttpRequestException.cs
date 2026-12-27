using System;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;

namespace XeF4Core.HttpService;

#pragma warning disable CS1591 // 缺少对公共可见类型或成员的 XML 注释
internal sealed class MyHttpRequestException : HttpRequestException
{
    public MyHttpRequestException()
    {
    }

    public MyHttpRequestException(string message) : base(message)
    {
    }

    public MyHttpRequestException(string message, Exception inner) : base(message, inner)
    {
    }
    public MyHttpRequestException(string message, Exception inner, HttpResponseMessage response) : base(message, inner)
    {
        this.Response = response;
    }

    public MyHttpRequestException(string message, Exception inner, HttpStatusCode? statusCode) : base(message, inner)
    {
        this.StatusCode = statusCode;
    }
    public MyHttpRequestException(string message, Exception inner, HttpStatusCode? statusCode, HttpResponseMessage response) : base(message, inner)
    {
        this.StatusCode = statusCode;
        this.Response = response;
    }
    public MyHttpRequestException(string message, HttpStatusCode? statusCode) : base(message)
    {
        this.StatusCode = statusCode;
    }
    public MyHttpRequestException(string message, HttpStatusCode? statusCode, HttpResponseMessage response) : base(message)
    {
        this.StatusCode = statusCode;
        this.Response = response;
    }

    public HttpStatusCode? StatusCode { get; }
    public HttpResponseMessage? Response { get; }
    public static bool IsModernNETUseable
    {
        get
        {
            if (M_NET_use is not null) return (bool)M_NET_use;
            var t = typeof(HttpRequestException);
            var prop = t.GetProperty(nameof(StatusCode));
            M_NET_use = prop is not null;
            return (bool)M_NET_use;
        }
    }
    private static bool? M_NET_use;
}

#pragma warning restore CS1591 // 缺少对公共可见类型或成员的 XML 注释
