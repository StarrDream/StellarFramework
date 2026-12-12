using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace StellarFramework
{
    /// <summary>
    /// 结构化的 HTTP 失败分类。
    /// 调用方无需依赖字符串匹配 <see cref="HttpResponse.error"/> 即可区分网络、协议、超时、取消或去重拦截。
    /// </summary>
    public enum HttpErrorKind
    {
        /// <summary>请求成功。</summary>
        None = 0,
        /// <summary>网络连接失败（断网、DNS、TLS 或主机不可达）。</summary>
        NetworkError = 1,
        /// <summary>服务端返回非 2xx HTTP 状态码。</summary>
        ProtocolError = 2,
        /// <summary>响应数据处理失败。</summary>
        DataError = 3,
        /// <summary>请求超过配置超时时间。</summary>
        Timeout = 4,
        /// <summary>请求被调用方或账号切换主动取消。</summary>
        Cancelled = 5,
        /// <summary>开启 preventDuplicate 后被同签名在途请求拦截。</summary>
        DuplicateRejected = 6,
        /// <summary>应用正在退出或 HttpKit 实例不可用。</summary>
        Unavailable = 7,
        /// <summary>未分类异常。</summary>
        Unknown = 8
    }

    /// <summary>
    /// HTTP 自动重试策略。
    /// 默认不重试（<see cref="None"/>）；启用后按指数退避仅重试瞬态错误。
    /// </summary>
    public sealed class HttpRetryPolicy
    {
        private static readonly HashSet<long> DefaultRetryStatusCodes = new HashSet<long>
        {
            408, // Request Timeout
            429, // Too Many Requests
            500, // Internal Server Error
            502, // Bad Gateway
            503, // Service Unavailable
            504  // Gateway Timeout
        };

        /// <summary>禁用自动重试的共享策略实例。</summary>
        public static readonly HttpRetryPolicy None = new HttpRetryPolicy { MaxRetries = 0 };

        /// <summary>最大重试次数（不含首次发送）。0 表示不重试。</summary>
        public int MaxRetries { get; set; }

        /// <summary>第 1 次重试前的初始等待秒数。</summary>
        public float InitialDelaySeconds { get; set; } = 0.5f;

        /// <summary>指数退避乘数，默认 2.0。</summary>
        public float BackoffMultiplier { get; set; } = 2.0f;

        /// <summary>单次退避等待上限秒数，默认 10 秒。</summary>
        public float MaxDelaySeconds { get; set; } = 10f;

        /// <summary>是否重试网络连接失败。</summary>
        public bool RetryOnConnectionError { get; set; } = true;

        /// <summary>是否重试超时错误。</summary>
        public bool RetryOnTimeout { get; set; } = true;

        /// <summary>允许重试的 HTTP 状态码集合。</summary>
        public HashSet<long> RetryStatusCodes { get; set; } = new HashSet<long>(DefaultRetryStatusCodes);

        /// <summary>
        /// 可选自定义重试判定委托；返回 true/false 时覆盖默认状态码与错误类型判定。
        /// </summary>
        public Func<HttpResponse, int, bool> CustomShouldRetry { get; set; }

        /// <summary>创建推荐的瞬态错误指数退避重试策略。</summary>
        public static HttpRetryPolicy CreateDefault(int maxRetries = 2, float initialDelaySeconds = 0.5f)
        {
            return new HttpRetryPolicy
            {
                MaxRetries = Math.Max(0, maxRetries),
                InitialDelaySeconds = Math.Max(0f, initialDelaySeconds),
                BackoffMultiplier = 2.0f,
                MaxDelaySeconds = 10f
            };
        }

        /// <summary>
        /// 判断第 <paramref name="attempt"/> 次尝试（0-based）失败后是否应继续重试。
        /// </summary>
        public bool ShouldRetry(HttpResponse response, int attempt)
        {
            if (response == null || response.isSuccess || attempt >= MaxRetries)
            {
                return false;
            }

            if (response.errorKind == HttpErrorKind.Cancelled ||
                response.errorKind == HttpErrorKind.DuplicateRejected ||
                response.errorKind == HttpErrorKind.Unavailable)
            {
                return false;
            }

            if (CustomShouldRetry != null)
            {
                return CustomShouldRetry(response, attempt);
            }

            if (response.errorKind == HttpErrorKind.NetworkError)
            {
                return RetryOnConnectionError;
            }

            if (response.errorKind == HttpErrorKind.Timeout)
            {
                return RetryOnTimeout;
            }

            if (response.errorKind == HttpErrorKind.ProtocolError && RetryStatusCodes != null)
            {
                return RetryStatusCodes.Contains(response.responseCode);
            }

            return false;
        }

        /// <summary>计算第 <paramref name="retryIndex"/> 次重试（0-based）的等待秒数。</summary>
        public float GetDelaySeconds(int retryIndex)
        {
            if (InitialDelaySeconds <= 0f)
            {
                return 0f;
            }

            double multiplier = BackoffMultiplier <= 0f ? 1.0 : BackoffMultiplier;
            double delay = InitialDelaySeconds * Math.Pow(multiplier, Math.Max(0, retryIndex));
            double maxDelay = MaxDelaySeconds <= 0f ? delay : MaxDelaySeconds;
            return (float)Math.Min(delay, maxDelay);
        }
    }

    /// <summary>
    /// 单次 HTTP 请求在拦截器管线中的上下文。
    /// </summary>
    /// <remarks>
    /// 拦截器可在 <see cref="IHttpInterceptor.OnBeforeSendAsync"/> 中修改 <see cref="Url"/> 与 <see cref="Config"/> 请求头（如签名、动态 Token）；
    /// 在 <see cref="IHttpInterceptor.OnAfterReceiveAsync"/> 中可借助 <see cref="ResendAsync"/> 实现 401 刷新 Token 后重放。
    /// </remarks>
    public sealed class HttpRequestContext
    {
        private readonly Func<CancellationToken, UniTask<HttpResponse>> _resendDelegate;
        private int _replayCount;
        internal const int MaxInterceptorReplays = 2;

        /// <summary>HTTP 方法（已规范化为大写）。</summary>
        public string Method { get; }

        /// <summary>最终解析后的请求 URL；可在 OnBeforeSendAsync 中改写。</summary>
        public string Url { get; set; }

        /// <summary>文本请求体（UTF-8）；使用二进制请求时可能为 null。</summary>
        public string Body { get; set; }

        /// <summary>二进制请求体；使用文本请求时为 null。</summary>
        public byte[] BodyBytes { get; set; }

        /// <summary>本次请求的快照配置，可安全修改其 headers。</summary>
        public RequestConfig Config { get; }

        /// <summary>当前发送尝试序号（0 表示首次发送）。</summary>
        public int Attempt { get; internal set; }

        /// <summary>本次请求已被拦截器重放的次数。</summary>
        public int ReplayCount => _replayCount;

        /// <summary>请求发起时捕获的账号会话代次；用于检测切号或登出后的过期会话。</summary>
        public long SessionEpoch { get; }

        /// <summary>请求发起时归属的账号作用域快照。</summary>
        public string RequestScope => Config?.requestScope ?? string.Empty;

        /// <summary>用于在同一次请求的 OnBeforeSendAsync 与 OnAfterReceiveAsync 间传递上下文数据。</summary>
        public Dictionary<string, object> Items { get; } = new Dictionary<string, object>(StringComparer.Ordinal);

        internal HttpRequestContext(
            string method,
            string url,
            string body,
            byte[] bodyBytes,
            RequestConfig config,
            long sessionEpoch,
            Func<CancellationToken, UniTask<HttpResponse>> resendDelegate)
        {
            Method = method;
            Url = url;
            Body = body;
            BodyBytes = bodyBytes;
            Config = config;
            SessionEpoch = sessionEpoch;
            _resendDelegate = resendDelegate;
        }

        /// <summary>
        /// 在 <see cref="IHttpInterceptor.OnAfterReceiveAsync"/> 中重新发送本次请求（例如刷新过期 Token 后重放）。
        /// </summary>
        /// <remarks>
        /// 为防止拦截器逻辑错误导致死循环，单次请求最多允许重放 2 次；超出上限时抛出 <see cref="InvalidOperationException"/>。
        /// </remarks>
        public UniTask<HttpResponse> ResendAsync(CancellationToken cancellationToken = default)
        {
            if (_resendDelegate == null)
            {
                throw new InvalidOperationException("ResendAsync is not available for this request context.");
            }

            if (_replayCount >= MaxInterceptorReplays)
            {
                throw new InvalidOperationException(
                    $"HttpKit interceptor replay limit ({MaxInterceptorReplays}) exceeded for {Method} {Url}.");
            }

            _replayCount++;
            return _resendDelegate(cancellationToken);
        }
    }

    /// <summary>
    /// HTTP 请求/响应拦截器契约。
    /// 适用于统一签名、公共业务头注入、请求耗时埋点、401 自动刷新 Token 重放及统一错误码处理。
    /// </summary>
    public interface IHttpInterceptor
    {
        /// <summary>
        /// 请求发出前调用（按注册顺序正序执行）。
        /// </summary>
        UniTask OnBeforeSendAsync(HttpRequestContext context, CancellationToken cancellationToken);

        /// <summary>
        /// 收到响应后调用（按注册顺序逆序执行）。返回最终交给调用方的 <see cref="HttpResponse"/>。
        /// </summary>
        UniTask<HttpResponse> OnAfterReceiveAsync(HttpRequestContext context, HttpResponse response,
            CancellationToken cancellationToken);
    }
}
