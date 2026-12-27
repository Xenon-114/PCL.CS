using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using XeF4Core.HttpService;

namespace Downloader.Extensions;

internal static class ExceptionHelper
{
    internal static bool IsRedirectStatus(this HttpStatusCode statusCode)
    {
        return statusCode is
            HttpStatusCode.Moved or
            HttpStatusCode.Redirect or
            HttpStatusCode.RedirectMethod or
            HttpStatusCode.TemporaryRedirect or
            HttpStatusCodes.PermanentRedirect;
    }
    public static void EnsureSuccess(this HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new MyHttpRequestException();
    }
    extension(Exception error)
    {
        internal bool IsRequestedRangeNotSatisfiable()
        {
            return error is MyHttpRequestException { StatusCode: HttpStatusCode.RequestedRangeNotSatisfiable };
        }

        internal bool IsMomentumError()
        {
            // Classify retry-ability by exception type and HTTP status code only — never by
            // Exception.Source. Source is derived from stack/reflection metadata that is empty
            // under AOT/trimming, which previously made identical errors fatal only in AOT builds
            // (issue #226). Type/status classification is deterministic across JIT and AOT.
            bool isMomentum = error switch {
                // Transient transport / timeout / stream-teardown failures.
                SocketException => true,
                IOException => true, // includes HttpIOException (connection reset / premature end)
                TaskCanceledException => true, // request/read timeout (user cancellation is checked before this is consulted)
                ObjectDisposedException => true, // stream closed on timeout/cancel
                WebException { Status: WebExceptionStatus.Timeout } => true,

                // HTTP responses: retry only transient / overload / redirect statuses.
                MyHttpRequestException { StatusCode: null } => true, // no response received → transport failure
                MyHttpRequestException {
                    StatusCode:
                        HttpStatusCode.RequestTimeout or       // 408
                        HttpStatusCodes.PreconditionRequired or // 428 — some CDNs (e.g. BunnyCDN) use it as a concurrency throttle (#226)
                        HttpStatusCodes.TooManyRequests or      // 429
                        HttpStatusCode.ServiceUnavailable or   // 503
                        HttpStatusCode.GatewayTimeout or       // 504
                        HttpStatusCode.Ambiguous or            // 300
                        HttpStatusCode.Moved or                // 301
                        HttpStatusCode.Redirect or             // 302
                        HttpStatusCode.RedirectMethod or       // 303
                        HttpStatusCode.TemporaryRedirect or    // 307
                        HttpStatusCodes.PermanentRedirect       // 308
                } => true,

                // Permanent client errors (400/401/403/404/...) and server errors such as
                // 500/502 are not worth retrying.
                _ => false
            };

            if (isMomentum)
                return true;

            return error.InnerException?.IsMomentumError() ?? false;
        }

        internal bool HasTypeOf(params Type[] types)
        {
            Exception innerException = error;
            while (innerException != null)
            {
                if (types.Any(type => innerException.GetType() == type))
                    return true;

                innerException = innerException.InnerException;
            }

            return false;
        }

        internal bool HasSource(params string[] sources)
        {
            Exception innerException = error;
            while (innerException != null)
            {
                foreach (string source in sources)
                {
                    if (string.Equals(innerException.Source, source, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                innerException = innerException.InnerException;
            }

            return false;
        }

        internal bool IsRedirectError()
        {
            return error is MyHttpRequestException { StatusCode: not null } responseException &&
                   responseException.StatusCode.Value.IsRedirectStatus();
        }
    }

    /// <summary>
    /// Sometimes a server get certificate validation error
    /// https://stackoverflow.com/questions/777607/the-remote-certificate-is-invalid-according-to-the-validation-procedure-using
    /// </summary>
    internal static bool CertificateValidationCallBack(object sender,
        X509Certificate certificate,
        X509Chain chain,
        SslPolicyErrors sslPolicyErrors)
    {
        // If the certificate is a valid, signed certificate, return true.
        if (sslPolicyErrors == SslPolicyErrors.None)
            return true;

        // If there are errors in the certificate chain, look at each error to determine the cause.
        if ((sslPolicyErrors & SslPolicyErrors.RemoteCertificateChainErrors) != 0)
        {
            if (chain?.ChainStatus != null)
            {
                foreach (X509ChainStatus status in chain.ChainStatus)
                {
                    if (status.Status == X509ChainStatusFlags.NotTimeValid)
                    {
                        // If the error is for certificate expiration then it can be continued
                        return true;
                    }

                    if (status.Status == X509ChainStatusFlags.UntrustedRoot &&
                        certificate.Subject == certificate.Issuer)
                    {
                        // Self-signed certificates with an untrusted root are valid. 
                    }
                    else if (status.Status != X509ChainStatusFlags.NoError)
                    {
                        // If there are any other errors in the certificate chain, the certificate is invalid,
                        // so the method returns false.
                        return false;
                    }
                }
            }

            // When processing reaches this line, the only errors in the certificate chain are 
            // untrusted root errors for self-signed certificates. These certificates are valid
            // for default Exchange server installations, so return true.
            return true;
        }

        // In all other cases, return false.
        return false;
    }
}


    /// <summary>Contains the values of status codes defined for HTTP defined in RFC 2616 for HTTP 1.1.</summary>
    // Token: 0x02000024 RID: 36
    public static class HttpStatusCodes
    {
    /// <summary>Equivalent to HTTP status 100. <see cref="F:System.Net.HttpStatusCode.Continue" /> indicates that the client can continue with its request.</summary>
    // Token: 0x04000082 RID: 130
    public const HttpStatusCode Continue = (HttpStatusCode)100;
    /// <summary>Equivalent to HTTP status 101. <see cref="F:System.Net.HttpStatusCode.SwitchingProtocols" /> indicates that the protocol version or protocol is being changed.</summary>
    // Token: 0x04000083 RID: 131
    public const HttpStatusCode SwitchingProtocols = (HttpStatusCode)101;
    /// <summary>Equivalent to HTTP status 102. <see cref="F:System.Net.HttpStatusCode.Processing" /> indicates that the server has accepted the complete request but hasn't completed it yet.</summary>
    // Token: 0x04000084 RID: 132
    public const HttpStatusCode Processing = (HttpStatusCode)102;
    /// <summary>Equivalent to HTTP status 103. <see cref="F:System.Net.HttpStatusCode.EarlyHints" /> indicates to the client that the server is likely to send a final response with the header fields included in the informational response.</summary>
    // Token: 0x04000085 RID: 133
    public const HttpStatusCode EarlyHints = (HttpStatusCode)103;
    /// <summary>Equivalent to HTTP status 200. <see cref="F:System.Net.HttpStatusCode.OK" /> indicates that the request succeeded and that the requested information is in the response. This is the most common status code to receive.</summary>
    // Token: 0x04000086 RID: 134
    public const HttpStatusCode OK = (HttpStatusCode)200;
    /// <summary>Equivalent to HTTP status 201. <see cref="F:System.Net.HttpStatusCode.Created" /> indicates that the request resulted in a new resource created before the response was sent.</summary>
    // Token: 0x04000087 RID: 135
    public const HttpStatusCode Created = (HttpStatusCode)201;
    /// <summary>Equivalent to HTTP status 202. <see cref="F:System.Net.HttpStatusCode.Accepted" /> indicates that the request has been accepted for further processing.</summary>
    // Token: 0x04000088 RID: 136
    public const HttpStatusCode Accepted = (HttpStatusCode)202;
    /// <summary>Equivalent to HTTP status 203. <see cref="F:System.Net.HttpStatusCode.NonAuthoritativeInformation" /> indicates that the returned meta information is from a cached copy instead of the origin server and therefore may be incorrect.</summary>
    // Token: 0x04000089 RID: 137
    public const HttpStatusCode NonAuthoritativeInformation = (HttpStatusCode)203;
    /// <summary>Equivalent to HTTP status 204. <see cref="F:System.Net.HttpStatusCode.NoContent" /> indicates that the request has been successfully processed and that the response is intentionally blank.</summary>
    // Token: 0x0400008A RID: 138
    public const HttpStatusCode NoContent = (HttpStatusCode)204;
    /// <summary>Equivalent to HTTP status 205. <see cref="F:System.Net.HttpStatusCode.ResetContent" /> indicates that the client should reset (not reload) the current resource.</summary>
    // Token: 0x0400008B RID: 139
    public const HttpStatusCode ResetContent = (HttpStatusCode)205;
    /// <summary>Equivalent to HTTP status 206. <see cref="F:System.Net.HttpStatusCode.PartialContent" /> indicates that the response is a partial response as requested by a GET request that includes a byte range.</summary>
    // Token: 0x0400008C RID: 140
    public const HttpStatusCode PartialContent = (HttpStatusCode)206;
    /// <summary>Equivalent to HTTP status 207. <see cref="F:System.Net.HttpStatusCode.MultiStatus" /> indicates multiple status codes for a single response during a Web Distributed Authoring and Versioning (WebDAV) operation. The response body contains XML that describes the status codes.</summary>
    // Token: 0x0400008D RID: 141
    public const HttpStatusCode MultiStatus = (HttpStatusCode)207;
    /// <summary>Equivalent to HTTP status 208. <see cref="F:System.Net.HttpStatusCode.AlreadyReported" /> indicates that the members of a WebDAV binding have already been enumerated in a preceding part of the multistatus response, and are not being included again.</summary>
    // Token: 0x0400008E RID: 142
    public const HttpStatusCode AlreadyReported = (HttpStatusCode)208;
    /// <summary>Equivalent to HTTP status 226. <see cref="F:System.Net.HttpStatusCode.IMUsed" /> indicates that the server has fulfilled a request for the resource, and the response is a representation of the result of one or more instance-manipulations applied to the current instance.</summary>
    // Token: 0x0400008F RID: 143
    public const HttpStatusCode IMUsed = (HttpStatusCode)226;
    /// <summary>Equivalent to HTTP status 300. <see cref="F:System.Net.HttpStatusCode.MultipleChoices" /> indicates that the requested information has multiple representations. The default action is to treat this status as a redirect and follow the contents of the Location header associated with this response. <c>MultipleChoices</c> is a synonym for <c>Ambiguous</c>.</summary>
    // Token: 0x04000090 RID: 144
    public const HttpStatusCode MultipleChoices = (HttpStatusCode)300;
    /// <summary>Equivalent to HTTP status 300. <see cref="F:System.Net.HttpStatusCode.Ambiguous" /> indicates that the requested information has multiple representations. The default action is to treat this status as a redirect and follow the contents of the Location header associated with this response. <c>Ambiguous</c> is a synonym for <c>MultipleChoices</c>.</summary>
    // Token: 0x04000091 RID: 145
    public const HttpStatusCode Ambiguous = (HttpStatusCode)300;
    /// <summary>Equivalent to HTTP status 301. <see cref="F:System.Net.HttpStatusCode.MovedPermanently" /> indicates that the requested information has been moved to the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. <c>MovedPermanently</c> is a synonym for <c>Moved</c>.</summary>
    // Token: 0x04000092 RID: 146
    public const HttpStatusCode MovedPermanently = (HttpStatusCode)301;
    /// <summary>Equivalent to HTTP status 301. <see cref="F:System.Net.HttpStatusCode.Moved" /> indicates that the requested information has been moved to the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will use the GET method. <c>Moved</c> is a synonym for <c>MovedPermanently</c>.</summary>
    // Token: 0x04000093 RID: 147
    public const HttpStatusCode Moved = (HttpStatusCode)301;
    /// <summary>Equivalent to HTTP status 302. <see cref="F:System.Net.HttpStatusCode.Found" /> indicates that the requested information is located at the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will use the GET method. <c>Found</c> is a synonym for <c>Redirect</c>.</summary>
    // Token: 0x04000094 RID: 148
    public const HttpStatusCode Found = (HttpStatusCode)302;
    /// <summary>Equivalent to HTTP status 302. <see cref="F:System.Net.HttpStatusCode.Redirect" /> indicates that the requested information is located at the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will use the GET method. <c>Redirect</c> is a synonym for <c>Found</c>.</summary>
    // Token: 0x04000095 RID: 149
    public const HttpStatusCode Redirect = (HttpStatusCode)302;
    /// <summary>Equivalent to HTTP status 303. <see cref="F:System.Net.HttpStatusCode.SeeOther" /> automatically redirects the client to the URI specified in the Location header as the result of a POST. The request to the resource specified by the Location header will be made with a GET. <c>SeeOther</c> is a synonym for <c>RedirectMethod</c>.</summary>
    // Token: 0x04000096 RID: 150
    public const HttpStatusCode SeeOther = (HttpStatusCode)303;
    /// <summary>Equivalent to HTTP status 303. <see cref="F:System.Net.HttpStatusCode.RedirectMethod" /> automatically redirects the client to the URI specified in the Location header as the result of a POST. The request to the resource specified by the Location header will be made with a GET. <c>RedirectMethod</c> is a synonym for <c>SeeOther</c>.</summary>
    // Token: 0x04000097 RID: 151
    public const HttpStatusCode RedirectMethod = (HttpStatusCode)303;
    /// <summary>Equivalent to HTTP status 304. <see cref="F:System.Net.HttpStatusCode.NotModified" /> indicates that the client's cached copy is up to date. The contents of the resource are not transferred.</summary>
    // Token: 0x04000098 RID: 152
    public const HttpStatusCode NotModified = (HttpStatusCode)304;
    /// <summary>Equivalent to HTTP status 305. <see cref="F:System.Net.HttpStatusCode.UseProxy" /> indicates that the request should use the proxy server at the URI specified in the Location header.</summary>
    // Token: 0x04000099 RID: 153
    public const HttpStatusCode UseProxy = (HttpStatusCode)305;
        /// <summary>Equivalent to HTTP status 306. <see cref="F:System.Net.HttpStatusCode.Unused" /> is a proposed extension to the HTTP/1.1 specification that is not fully specified.</summary>
        // Token: 0x0400009A RID: 154
     public const HttpStatusCode Unused= (HttpStatusCode)306;
    /// <summary>Equivalent to HTTP status 307. <see cref="F:System.Net.HttpStatusCode.TemporaryRedirect" /> indicates that the request information is located at the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will also use the POST method. <c>TemporaryRedirect</c> is a synonym for <c>RedirectKeepVerb</c>.</summary>
    // Token: 0x0400009B RID: 155
    public const HttpStatusCode TemporaryRedirect = (HttpStatusCode)307;
        /// <summary>Equivalent to HTTP status 307. <see cref="F:System.Net.HttpStatusCode.RedirectKeepVerb" /> indicates that the request information is located at the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will also use the POST method. <c>RedirectKeepVerb</c> is a synonym for <c>TemporaryRedirect</c>.</summary>
        // Token: 0x0400009C RID: 156
      public const HttpStatusCode RedirectKeepVerb = (HttpStatusCode)307;
    /// <summary>Equivalent to HTTP status 308. <see cref="F:System.Net.HttpStatusCode.PermanentRedirect" /> indicates that the request information is located at the URI specified in the Location header. The default action when this status is received is to follow the Location header associated with the response. When the original request method was POST, the redirected request will also use the POST method.</summary>
    // Token: 0x0400009D RID: 157
    public const HttpStatusCode PermanentRedirect = (HttpStatusCode)308;
    /// <summary>Equivalent to HTTP status 400. <see cref="F:System.Net.HttpStatusCode.BadRequest" /> indicates that the request could not be understood by the server. <see cref="F:System.Net.HttpStatusCode.BadRequest" /> is sent when no other error is applicable, or if the exact error is unknown or does not have its own error code.</summary>
    // Token: 0x0400009E RID: 158
    public const HttpStatusCode BadRequest = (HttpStatusCode)400;
    /// <summary>Equivalent to HTTP status 401. <see cref="F:System.Net.HttpStatusCode.Unauthorized" /> indicates that the requested resource requires authentication. The WWW-Authenticate header contains the details of how to perform the authentication.</summary>
    // Token: 0x0400009F RID: 159
    public const HttpStatusCode Unauthorized = (HttpStatusCode)401;
    /// <summary>Equivalent to HTTP status 402. <see cref="F:System.Net.HttpStatusCode.PaymentRequired" /> is reserved for future use.</summary>
    // Token: 0x040000A0 RID: 160
    public const HttpStatusCode PaymentRequired = (HttpStatusCode)402;
    /// <summary>Equivalent to HTTP status 403. <see cref="F:System.Net.HttpStatusCode.Forbidden" /> indicates that the server refuses to fulfill the request.</summary>
    // Token: 0x040000A1 RID: 161
    public const HttpStatusCode Forbidden = (HttpStatusCode)403;
    /// <summary>Equivalent to HTTP status 404. <see cref="F:System.Net.HttpStatusCode.NotFound" /> indicates that the requested resource does not exist on the server.</summary>
    // Token: 0x040000A2 RID: 162
    public const HttpStatusCode NotFound = (HttpStatusCode)404;
    /// <summary>Equivalent to HTTP status 405. <see cref="F:System.Net.HttpStatusCode.MethodNotAllowed" /> indicates that the request method (POST or GET) is not allowed on the requested resource.</summary>
    // Token: 0x040000A3 RID: 163
    public const HttpStatusCode MethodNotAllowed = (HttpStatusCode)405;
    /// <summary>Equivalent to HTTP status 406. <see cref="F:System.Net.HttpStatusCode.NotAcceptable" /> indicates that the client has indicated with Accept headers that it will not accept any of the available representations of the resource.</summary>
    // Token: 0x040000A4 RID: 164
    public const HttpStatusCode NotAcceptable = (HttpStatusCode)406;
    /// <summary>Equivalent to HTTP status 407. <see cref="F:System.Net.HttpStatusCode.ProxyAuthenticationRequired" /> indicates that the requested proxy requires authentication. The Proxy-authenticate header contains the details of how to perform the authentication.</summary>
    // Token: 0x040000A5 RID: 165
    public const HttpStatusCode ProxyAuthenticationRequired = (HttpStatusCode)407;
    /// <summary>Equivalent to HTTP status 408. <see cref="F:System.Net.HttpStatusCode.RequestTimeout" /> indicates that the client did not send a request within the time the server was expecting the request.</summary>
    // Token: 0x040000A6 RID: 166
    public const HttpStatusCode RequestTimeout = (HttpStatusCode)408;
    /// <summary>Equivalent to HTTP status 409. <see cref="F:System.Net.HttpStatusCode.Conflict" /> indicates that the request could not be carried out because of a conflict on the server.</summary>
    // Token: 0x040000A7 RID: 167
    public const HttpStatusCode Conflict = (HttpStatusCode)409;
    /// <summary>Equivalent to HTTP status 410. <see cref="F:System.Net.HttpStatusCode.Gone" /> indicates that the requested resource is no longer available.</summary>
    // Token: 0x040000A8 RID: 168
    public const HttpStatusCode Gone = (HttpStatusCode)410;
    /// <summary>Equivalent to HTTP status 411. <see cref="F:System.Net.HttpStatusCode.LengthRequired" /> indicates that the required Content-length header is missing.</summary>
    // Token: 0x040000A9 RID: 169
    public const HttpStatusCode LengthRequired = (HttpStatusCode)411;
    /// <summary>Equivalent to HTTP status 412. <see cref="F:System.Net.HttpStatusCode.PreconditionFailed" /> indicates that a condition set for this request failed, and the request cannot be carried out. Conditions are set with conditional request headers like If-Match, If-None-Match, or If-Unmodified-Since.</summary>
    // Token: 0x040000AA RID: 170
    public const HttpStatusCode PreconditionFailed = (HttpStatusCode)412;
    /// <summary>Equivalent to HTTP status 413. <see cref="F:System.Net.HttpStatusCode.RequestEntityTooLarge" /> indicates that the request is too large for the server to process.</summary>
    // Token: 0x040000AB RID: 171
    public const HttpStatusCode RequestEntityTooLarge = (HttpStatusCode)413;
    /// <summary>Equivalent to HTTP status 414. <see cref="F:System.Net.HttpStatusCode.RequestUriTooLong" /> indicates that the URI is too long.</summary>
    // Token: 0x040000AC RID: 172
    public const HttpStatusCode RequestUriTooLong = (HttpStatusCode)414;
    /// <summary>Equivalent to HTTP status 415. <see cref="F:System.Net.HttpStatusCode.UnsupportedMediaType" /> indicates that the request is an unsupported type.</summary>
    // Token: 0x040000AD RID: 173
    public const HttpStatusCode UnsupportedMediaType = (HttpStatusCode)415;
    /// <summary>Equivalent to HTTP status 416. <see cref="F:System.Net.HttpStatusCode.RequestedRangeNotSatisfiable" /> indicates that the range of data requested from the resource cannot be returned, either because the beginning of the range is before the beginning of the resource, or the end of the range is after the end of the resource.</summary>
    // Token: 0x040000AE RID: 174
    public const HttpStatusCode RequestedRangeNotSatisfiable = (HttpStatusCode)416;
    /// <summary>Equivalent to HTTP status 417. <see cref="F:System.Net.HttpStatusCode.ExpectationFailed" /> indicates that an expectation given in an Expect header could not be met by the server.</summary>
    // Token: 0x040000AF RID: 175
    public const HttpStatusCode ExpectationFailed = (HttpStatusCode)417;
    /// <summary>Equivalent to HTTP status 421. <see cref="F:System.Net.HttpStatusCode.MisdirectedRequest" /> indicates that the request was directed at a server that is not able to produce a response.</summary>
    // Token: 0x040000B0 RID: 176
    public const HttpStatusCode MisdirectedRequest = (HttpStatusCode)421;
    /// <summary>Equivalent to HTTP status 422. <see cref="F:System.Net.HttpStatusCode.UnprocessableEntity" /> indicates that the request was well-formed but was unable to be followed due to semantic errors.
    ///   UnprocessableEntity is a synonym for UnprocessableContent.</summary>
    // Token: 0x040000B1 RID: 177
    public const HttpStatusCode UnprocessableEntity = (HttpStatusCode)422;
    /// <summary>Equivalent to HTTP status 422. <see cref="F:System.Net.HttpStatusCode.UnprocessableContent" /> indicates that the request was well-formed but was unable to be followed due to semantic errors.
    ///   UnprocessableContent is a synonym for UnprocessableEntity.</summary>
    // Token: 0x040000B2 RID: 178
    public const HttpStatusCode UnprocessableContent = (HttpStatusCode)422;
    /// <summary>Equivalent to HTTP status 423. <see cref="F:System.Net.HttpStatusCode.Locked" /> indicates that the source or destination resource is locked.</summary>
    // Token: 0x040000B3 RID: 179
    public const HttpStatusCode Locked = (HttpStatusCode)423;
    /// <summary>Equivalent to HTTP status 424. <see cref="F:System.Net.HttpStatusCode.FailedDependency" /> indicates that the method couldn't be performed on the resource because the requested action depended on another action and that action failed.</summary>
    // Token: 0x040000B4 RID: 180
    public const HttpStatusCode FailedDependency = (HttpStatusCode)424;
    /// <summary>Equivalent to HTTP status 426. <see cref="F:System.Net.HttpStatusCode.UpgradeRequired" /> indicates that the client should switch to a different protocol such as TLS/1.0.</summary>
    // Token: 0x040000B5 RID: 181
    public const HttpStatusCode UpgradeRequired = (HttpStatusCode)426;
    /// <summary>Equivalent to HTTP status 428. <see cref="F:System.Net.HttpStatusCode.PreconditionRequired" /> indicates that the server requires the request to be conditional.</summary>
    // Token: 0x040000B6 RID: 182
    public const HttpStatusCode PreconditionRequired = (HttpStatusCode)428;
    /// <summary>Equivalent to HTTP status 429. <see cref="F:System.Net.HttpStatusCode.TooManyRequests" /> indicates that the user has sent too many requests in a given amount of time.</summary>
    // Token: 0x040000B7 RID: 183
    public const HttpStatusCode TooManyRequests = (HttpStatusCode)429;
    /// <summary>Equivalent to HTTP status 431. <see cref="F:System.Net.HttpStatusCode.RequestHeaderFieldsTooLarge" /> indicates that the server is unwilling to process the request because its header fields (either an individual header field or all the header fields collectively) are too large.</summary>
    // Token: 0x040000B8 RID: 184
    public const HttpStatusCode RequestHeaderFieldsTooLarge = (HttpStatusCode)431;
    /// <summary>Equivalent to HTTP status 451. <see cref="F:System.Net.HttpStatusCode.UnavailableForLegalReasons" /> indicates that the server is denying access to the resource as a consequence of a legal demand.</summary>
    // Token: 0x040000B9 RID: 185
    public const HttpStatusCode UnavailableForLegalReasons = (HttpStatusCode)451;
    /// <summary>Equivalent to HTTP status 500. <see cref="F:System.Net.HttpStatusCode.InternalServerError" /> indicates that a generic error has occurred on the server.</summary>
    // Token: 0x040000BA RID: 186
    public const HttpStatusCode InternalServerError = (HttpStatusCode)500;
    /// <summary>Equivalent to HTTP status 501. <see cref="F:System.Net.HttpStatusCode.NotImplemented" /> indicates that the server does not support the requested function.</summary>
    // Token: 0x040000BB RID: 187
    public const HttpStatusCode NotImplemented = (HttpStatusCode)501;
    /// <summary>Equivalent to HTTP status 502. <see cref="F:System.Net.HttpStatusCode.BadGateway" /> indicates that an intermediate proxy server received a bad response from another proxy or the origin server.</summary>
    // Token: 0x040000BC RID: 188
    public const HttpStatusCode BadGateway = (HttpStatusCode)502;
    /// <summary>Equivalent to HTTP status 503. <see cref="F:System.Net.HttpStatusCode.ServiceUnavailable" /> indicates that the server is temporarily unavailable, usually due to high load or maintenance.</summary>
    // Token: 0x040000BD RID: 189
    public const HttpStatusCode ServiceUnavailable = (HttpStatusCode)503;
    /// <summary>Equivalent to HTTP status 504. <see cref="F:System.Net.HttpStatusCode.GatewayTimeout" /> indicates that an intermediate proxy server timed out while waiting for a response from another proxy or the origin server.</summary>
    // Token: 0x040000BE RID: 190
    public const HttpStatusCode GatewayTimeout = (HttpStatusCode)504;
    /// <summary>Equivalent to HTTP status 505. <see cref="F:System.Net.HttpStatusCode.HttpVersionNotSupported" /> indicates that the requested HTTP version is not supported by the server.</summary>
    // Token: 0x040000BF RID: 191
    public const HttpStatusCode HttpVersionNotSupported = (HttpStatusCode)505;
    /// <summary>Equivalent to HTTP status 506. <see cref="F:System.Net.HttpStatusCode.VariantAlsoNegotiates" /> indicates that the chosen variant resource is configured to engage in transparent content negotiation itself and, therefore, isn't a proper endpoint in the negotiation process.</summary>
    // Token: 0x040000C0 RID: 192
    public const HttpStatusCode VariantAlsoNegotiates = (HttpStatusCode)506;
    /// <summary>Equivalent to HTTP status 507. <see cref="F:System.Net.HttpStatusCode.InsufficientStorage" /> indicates that the server is unable to store the representation needed to complete the request.</summary>
    // Token: 0x040000C1 RID: 193
    public const HttpStatusCode InsufficientStorage = (HttpStatusCode)507;
    /// <summary>Equivalent to HTTP status 508. <see cref="F:System.Net.HttpStatusCode.LoopDetected" /> indicates that the server terminated an operation because it encountered an infinite loop while processing a WebDAV request with "Depth: infinity". This status code is meant for backward compatibility with clients not aware of the 208 status code <see cref="F:System.Net.HttpStatusCode.AlreadyReported" /> appearing in multistatus response bodies.</summary>
    // Token: 0x040000C2 RID: 194
    public const HttpStatusCode LoopDetected = (HttpStatusCode)508;
    /// <summary>Equivalent to HTTP status 510. <see cref="F:System.Net.HttpStatusCode.NotExtended" /> indicates that further extensions to the request are required for the server to fulfill it.</summary>
    // Token: 0x040000C3 RID: 195
    public const HttpStatusCode NotExtended = (HttpStatusCode)510;
    /// <summary>Equivalent to HTTP status 511. <see cref="F:System.Net.HttpStatusCode.NetworkAuthenticationRequired" /> indicates that the client needs to authenticate to gain network access; it's intended for use by intercepting proxies used to control access to the network.</summary>
    // Token: 0x040000C4 RID: 196
    public const HttpStatusCode NetworkAuthenticationRequired = (HttpStatusCode)511;
    }

