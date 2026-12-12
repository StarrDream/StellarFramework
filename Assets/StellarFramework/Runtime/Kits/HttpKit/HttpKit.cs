using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace StellarFramework
{
    /// <summary>
    /// HttpKit 的统一响应结果。
    /// </summary>
    /// <remarks>
    /// 网络失败、HTTP 协议错误和数据处理错误都会令 <see cref="isSuccess"/> 为 false。
    /// responseText 保留原始响应体，便于上层按业务协议自行解析。
    /// </remarks>
    [Serializable]
    public class HttpResponse
    {
        /// <summary>请求是否成功完成。</summary>
        public bool isSuccess;
        /// <summary>HTTP 状态码；未收到服务器响应时通常为 0。</summary>
        public long responseCode;
        /// <summary>原始文本响应体。</summary>
        public string responseText;
        /// <summary>失败原因；成功时通常为空。</summary>
        public string error;
        /// <summary>结构化失败分类；成功时为 <see cref="HttpErrorKind.None"/>。</summary>
        public HttpErrorKind errorKind;
        /// <summary>原始二进制响应体（支持 Protobuf 或自定义协议）；无内容时为空或长度 0。</summary>
        public byte[] responseBytes;
        /// <summary>实际尝试发送的次数（含重试）。</summary>
        public int attemptCount;
        /// <summary>响应头快照。</summary>
        public Dictionary<string, string> headers;

        /// <summary>创建空响应并初始化 Headers 容器。</summary>
        public HttpResponse()
        {
            headers = new Dictionary<string, string>();
        }

        /// <summary>
        /// 使用 Newtonsoft.Json 将成功响应反序列化为 T。
        /// </summary>
        /// <returns>反序列化失败或请求失败时返回 default。</returns>
        public T Deserialize<T>()
        {
            if (!isSuccess || string.IsNullOrEmpty(responseText))
            {
                return default;
            }

            try
            {
                return JsonConvert.DeserializeObject<T>(responseText);
            }
            catch (Exception ex)
            {
                LogKit.LogError(
                    $"[HttpKit] JSON反序列化失败 | Type={typeof(T).Name} | Exception={ex.Message}\nResponse={responseText}");
                return default;
            }
        }

        /// <summary>
        /// 尝试将成功响应反序列化为 T。
        /// </summary>
        /// <returns>请求成功且 JSON 可解析为非 null T 时返回 true。</returns>
        public bool TryDeserialize<T>(out T result)
        {
            result = default;

            if (!isSuccess || string.IsNullOrEmpty(responseText))
            {
                return false;
            }

            try
            {
                result = JsonConvert.DeserializeObject<T>(responseText);
                return result != null;
            }
            catch (Exception ex)
            {
                LogKit.LogError(
                    $"[HttpKit] TryDeserialize 失败 | Type={typeof(T).Name} | Exception={ex.Message}\nResponse={responseText}");
                return false;
            }
        }
    }

    /// <summary>
    /// 单次 HTTP 请求的可选配置。
    /// </summary>
    public class RequestConfig
    {
        /// <summary>存在全局 Auth Token 时是否自动注入 Authorization Header。</summary>
        public bool autoInjectToken = true;
        /// <summary>额外请求头；显式 Authorization 会覆盖自动注入。</summary>
        public Dictionary<string, string> headers;
        /// <summary>上传/下载进度回调，范围通常为 0~1。</summary>
        public Action<float> onProgress;
        /// <summary>是否阻止同一作用域、认证与请求头下 Method + URL + Body 相同的并发请求。</summary>
        public bool preventDuplicate;
        /// <summary>请求所属作用域，例如 account:123；null 使用 HttpKit 当前作用域。</summary>
        public string requestScope;
        /// <summary>UnityWebRequest timeout，单位秒。</summary>
        public int timeout = 30;
        /// <summary>调用方外部取消令牌（例如 MonoBehaviour.GetCancellationTokenOnDestroy()）。</summary>
        public CancellationToken cancellationToken;
        /// <summary>本次请求的重试策略；为 null 时使用 <see cref="HttpKit.GetDefaultRetryPolicy"/>。</summary>
        public HttpRetryPolicy retryPolicy;
        /// <summary>为 true 时跳过全局拦截器管线（适合拦截器内部发送刷新 Token 请求，避免重入）。</summary>
        public bool skipInterceptors;

        /// <summary>创建默认请求配置。</summary>
        public RequestConfig()
        {
            headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// 基于 UnityWebRequest + UniTask 的轻量 HTTP 门面。
    /// </summary>
    /// <remarks>
    /// 首次使用时会创建 DontDestroyOnLoad 的运行时宿主。
    /// 请求取消与重复请求检测包含作用域、有效请求头、Method、URL 和 Body。
    /// JSON 适配当前使用 Newtonsoft.Json。
    /// </remarks>
    public class HttpKit : MonoBehaviour
    {
        private static HttpKit _instance;
        private static bool _isQuitting;

        // Header values (including credentials) are hashed, never stored in the diagnostic key.
        private readonly Dictionary<string, HashSet<CancellationTokenSource>> _activeCTS =
            new Dictionary<string, HashSet<CancellationTokenSource>>();

        private readonly object _requestLock = new object();

        private string _authToken;
        private string _tokenType = "Bearer";
        private string _requestScope = string.Empty;
        private long _sessionEpoch;
        private string _baseUrl = string.Empty;
        private HttpRetryPolicy _defaultRetryPolicy = HttpRetryPolicy.None;
        private readonly Dictionary<string, string> _defaultHeaders =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<IHttpInterceptor> _interceptors = new List<IHttpInterceptor>();

        /// <summary>
        /// 获取运行时 HttpKit 实例；应用退出阶段可能返回 null。
        /// </summary>
        public static HttpKit Instance
        {
            get
            {
                return GetOrCreateInstance();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitRuntimeState()
        {
            _instance = null;
            _isQuitting = false;
            Application.quitting -= OnApplicationQuitting;
            Application.quitting += OnApplicationQuitting;
        }

        private static void OnApplicationQuitting()
        {
            _isQuitting = true;
        }

        private static HttpKit GetOrCreateInstance()
        {
            if (_isQuitting)
            {
                return null;
            }

            if (_instance == null)
            {
                GameObject go = new GameObject("[HttpKit]");
                _instance = go.AddComponent<HttpKit>();
                DontDestroyOnLoad(go);
            }

            return _instance;
        }

        private static bool TryGetInstance(out HttpKit instance)
        {
            instance = GetOrCreateInstance();
            if (instance != null)
            {
                return true;
            }

            LogKit.LogWarning("[HttpKit] 当前处于退出或销毁阶段，本次调用已忽略");
            return false;
        }

        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
                return;
            }

            if (_instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this))
            {
                _isQuitting |= !Application.isPlaying;
            }

            CancelAllRequests();
            if (_instance == this)
            {
                _instance = null;
            }
        }

        #region Token 管理

        /// <summary>
        /// 校验认证 Token 格式是否合法（非空白且不含 CR/LF 请求头注入字符）。
        /// </summary>
        public static bool IsValidAuthToken(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return false;
            }

            return token.IndexOf('\r') < 0 && token.IndexOf('\n') < 0;
        }

        private static string NormalizeTokenOrNull(string token, string callerName)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return null;
            }

            if (token.IndexOf('\r') >= 0 || token.IndexOf('\n') >= 0)
            {
                LogKit.LogError($"[HttpKit] {callerName} 拒绝非法 Token: 包含换行控制字符");
                return null;
            }

            return token.Trim();
        }

        private static string NormalizeTokenType(string tokenType)
        {
            if (string.IsNullOrWhiteSpace(tokenType) ||
                tokenType.IndexOf('\r') >= 0 || tokenType.IndexOf('\n') >= 0)
            {
                return "Bearer";
            }

            return tokenType.Trim();
        }

        /// <summary>
        /// 设置全局认证 Token（适用于同账号刷新 Token）。
        /// 默认以 "Bearer {token}" 形式自动注入请求；传入空白字符串等价于清除 Token。
        /// </summary>
        public static void SetAuthToken(string token, string tokenType = "Bearer")
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return;
            }

            string normalizedToken = NormalizeTokenOrNull(token, nameof(SetAuthToken));
            string normalizedType = NormalizeTokenType(tokenType);
            lock (instance._requestLock)
            {
                instance._authToken = normalizedToken;
                instance._tokenType = normalizedType;
            }
        }

        /// <summary>
        /// 仅在当前活动账号作用域与 <paramref name="expectedScope"/> 一致时原子刷新 Token。
        /// 适用于 401 异步刷新场景：若刷新期间用户已登出或切换为新账号，旧账号的刷新结果会被拒绝，避免污染新账号会话。
        /// </summary>
        /// <returns>作用域匹配且 Token 合法并成功更新时返回 true。</returns>
        public static bool TryRefreshAuthToken(string expectedScope, string newToken, string tokenType = "Bearer")
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return false;
            }

            string normalizedToken = NormalizeTokenOrNull(newToken, nameof(TryRefreshAuthToken));
            if (string.IsNullOrEmpty(normalizedToken))
            {
                return false;
            }

            string normalizedType = NormalizeTokenType(tokenType);
            string targetScope = expectedScope ?? string.Empty;
            lock (instance._requestLock)
            {
                if (!string.Equals(instance._requestScope, targetScope, StringComparison.Ordinal))
                {
                    LogKit.LogWarning(
                        $"[HttpKit] TryRefreshAuthToken 已忽略: 账号作用域已切换, Expected={targetScope}, Current={instance._requestScope}");
                    return false;
                }

                instance._authToken = normalizedToken;
                instance._tokenType = normalizedType;
                return true;
            }
        }

        /// <summary>返回当前全局认证 Token。</summary>
        public static string GetAuthToken()
        {
            if (!TryGetInstance(out HttpKit instance)) return null;
            lock (instance._requestLock) return instance._authToken;
        }

        /// <summary>返回当前全局请求作用域。</summary>
        public static string GetRequestScope()
        {
            if (!TryGetInstance(out HttpKit instance)) return string.Empty;
            lock (instance._requestLock) return instance._requestScope;
        }

        /// <summary>清除全局认证 Token，并恢复 Bearer 类型（不切换作用域；退出账号请优先调用 <see cref="Logout"/>）。</summary>
        public static void ClearAuthToken()
        {
            SetAuthToken(null);
        }

        /// <summary>
        /// 原子退出当前账号会话：清空作用域与 Token、推进会话代次、默认取消所有旧会话在途请求并清空图片缓存，
        /// 确保前账号任何残留重试或拦截器回调都不会影响后续登录的新账号。
        /// </summary>
        public static void Logout(bool cancelPendingRequests = true)
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            instance.ApplyAuthContext(string.Empty, null, "Bearer", cancelPendingRequests,
                onlyWhenScopeChanges: false, forceEpochAdvance: true);
        }

        /// <summary>
        /// 切换当前请求作用域。登录、退出或更换账号时调用；默认取消旧会话的全部活动请求。
        /// 使用 Cookie 或无 Token 的认证方式时也应设置账号作用域。
        /// </summary>
        public static void SetRequestScope(string scope, bool cancelPendingRequests = true)
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            instance.ApplyAuthContext(scope, null, "Bearer", cancelPendingRequests,
                onlyWhenScopeChanges: true, forceEpochAdvance: false);
        }

        /// <summary>原子切换账号作用域与认证 Token，默认取消旧会话请求和图片下载并清理图片缓存。</summary>
        public static void SetAuthContext(string scope, string token, string tokenType = "Bearer",
            bool cancelPendingRequests = true)
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            instance.ApplyAuthContext(scope, token, tokenType, cancelPendingRequests,
                onlyWhenScopeChanges: false, forceEpochAdvance: false);
        }

        private void ApplyAuthContext(string scope, string token, string tokenType, bool cancelPendingRequests,
            bool onlyWhenScopeChanges, bool forceEpochAdvance)
        {
            CancellationTokenSource[] pending;
            string normalizedToken = NormalizeTokenOrNull(token, nameof(SetAuthContext));
            string normalizedType = NormalizeTokenType(tokenType);
            lock (_requestLock)
            {
                scope = scope ?? string.Empty;
                bool sameScope = string.Equals(_requestScope, scope, StringComparison.Ordinal);
                if (!forceEpochAdvance && sameScope && (onlyWhenScopeChanges ||
                    (string.Equals(_authToken, normalizedToken, StringComparison.Ordinal) &&
                     string.Equals(_tokenType, normalizedType, StringComparison.Ordinal)))) return;
                _requestScope = scope;
                _authToken = normalizedToken;
                _tokenType = normalizedType;
                if (!sameScope || forceEpochAdvance)
                {
                    _sessionEpoch++;
                }
                pending = cancelPendingRequests
                    ? _activeCTS.Values.SelectMany(group => group).ToArray()
                    : Array.Empty<CancellationTokenSource>();
                if (cancelPendingRequests) _activeCTS.Clear();
            }
            // Clear image tasks before cancelling HTTP tasks: cancellation callbacks can
            // already start requests for the new account, which must not be cancelled again.
            if (cancelPendingRequests) HttpImageDownload.ClearCache();
            CancelSources(pending);
        }

        /// <summary>当前是否配置了非空认证 Token。</summary>
        public static bool HasAuthToken()
        {
            if (!TryGetInstance(out HttpKit instance)) return false;
            lock (instance._requestLock) return !string.IsNullOrEmpty(instance._authToken);
        }

        #endregion

        #region 全局配置：BaseUrl / 默认请求头 / 拦截器 / 重试策略

        /// <summary>
        /// 配置全局 BaseUrl（例如 "https://api.example.com"）。
        /// 相对路径（如 "v1/login" 或 "/v1/login"）会自动拼接 BaseUrl；绝对 URL 保持原样。
        /// </summary>
        public static void SetBaseUrl(string baseUrl)
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._baseUrl = string.IsNullOrWhiteSpace(baseUrl) ? string.Empty : baseUrl.Trim().TrimEnd('/');
            }
        }

        /// <summary>返回当前全局 BaseUrl。</summary>
        public static string GetBaseUrl()
        {
            if (!TryGetInstance(out HttpKit instance)) return string.Empty;
            lock (instance._requestLock) return instance._baseUrl;
        }

        /// <summary>清除全局 BaseUrl。</summary>
        public static void ClearBaseUrl()
        {
            SetBaseUrl(string.Empty);
        }

        /// <summary>
        /// 按当前 BaseUrl 解析最终请求 URL。绝对 URL（包含 scheme://）原样返回。
        /// </summary>
        public static string ResolveUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return url;
            }

            string trimmed = url.Trim();
            if (trimmed.Contains("://"))
            {
                return trimmed;
            }

            string baseUrl = GetBaseUrl();
            return CombineBaseAndRelativeUrl(baseUrl, trimmed);
        }

        internal static string CombineBaseAndRelativeUrl(string baseUrl, string url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return url;
            }

            string trimmed = url.Trim();
            if (trimmed.Contains("://") || string.IsNullOrWhiteSpace(baseUrl))
            {
                return trimmed;
            }

            return $"{baseUrl.Trim().TrimEnd('/')}/{trimmed.TrimStart('/')}";
        }

        /// <summary>设置全局默认请求头（每次请求自动附带，单次请求的 RequestConfig.headers 可覆盖）。</summary>
        public static void SetDefaultHeader(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name) || !TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._defaultHeaders[name.Trim()] = value ?? string.Empty;
            }
        }

        /// <summary>移除指定全局默认请求头。</summary>
        public static void RemoveDefaultHeader(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || !TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._defaultHeaders.Remove(name.Trim());
            }
        }

        /// <summary>清空全部全局默认请求头。</summary>
        public static void ClearDefaultHeaders()
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._defaultHeaders.Clear();
            }
        }

        /// <summary>注册全局请求/响应拦截器；重复注册同一实例会被忽略。</summary>
        public static void AddInterceptor(IHttpInterceptor interceptor)
        {
            if (interceptor == null || !TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                if (!instance._interceptors.Contains(interceptor))
                {
                    instance._interceptors.Add(interceptor);
                }
            }
        }

        /// <summary>移除指定全局拦截器。</summary>
        public static void RemoveInterceptor(IHttpInterceptor interceptor)
        {
            if (interceptor == null || !TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._interceptors.Remove(interceptor);
            }
        }

        /// <summary>清空全部全局拦截器。</summary>
        public static void ClearInterceptors()
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._interceptors.Clear();
            }
        }

        /// <summary>配置全局默认重试策略；传入 null 等价于禁用默认重试。</summary>
        public static void SetDefaultRetryPolicy(HttpRetryPolicy policy)
        {
            if (!TryGetInstance(out HttpKit instance)) return;
            lock (instance._requestLock)
            {
                instance._defaultRetryPolicy = policy ?? HttpRetryPolicy.None;
            }
        }

        /// <summary>返回当前全局默认重试策略。</summary>
        public static HttpRetryPolicy GetDefaultRetryPolicy()
        {
            if (!TryGetInstance(out HttpKit instance)) return HttpRetryPolicy.None;
            lock (instance._requestLock)
            {
                return instance._defaultRetryPolicy ?? HttpRetryPolicy.None;
            }
        }

        #endregion

        #region 文件下载

        /// <summary>
        /// 将远端文件直接下载到指定磁盘路径。
        /// </summary>
        /// <remarks>
        /// 自动创建父目录；先流式写入临时文件 <c>.tmp</c>，成功后原子替换目标路径，避免中断导致目标文件损坏。
        /// 开启 <paramref name="resumeIfPartial"/> 时，若存在未完成的 <c>.tmp</c> 文件会发送 Range 请求续传。
        /// </remarks>
        public static async UniTask<bool> DownloadFileAsync(string url, string savePath,
            Action<float> onProgress = null, int timeout = 60,
            CancellationToken cancellationToken = default, bool resumeIfPartial = false)
        {
            if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(savePath))
            {
                LogKit.LogError($"[HttpKit] 下载参数非法 | URL={url} | SavePath={savePath}");
                return false;
            }

            string resolvedUrl = ResolveUrl(url);
            string dir = Path.GetDirectoryName(savePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                try
                {
                    Directory.CreateDirectory(dir);
                }
                catch (Exception ex)
                {
                    LogKit.LogError($"[HttpKit] 创建下载目录失败 | Dir={dir} | Exception={ex.Message}");
                    return false;
                }
            }

            string tempPath = savePath + ".tmp";
            long existingLength = 0;
            if (resumeIfPartial && File.Exists(tempPath))
            {
                existingLength = new FileInfo(tempPath).Length;
            }
            else if (!resumeIfPartial && File.Exists(tempPath))
            {
                TryDeleteFile(tempPath);
            }

            IProgress<float> progress = onProgress != null ? Progress.Create<float>(onProgress) : null;
            UnityWebRequest.Result requestResult;
            long responseCode;
            string requestError;

            try
            {
                using (UnityWebRequest request = UnityWebRequest.Get(resolvedUrl))
                using (var fileHandler = new StreamingFileDownloadHandler(request, tempPath, existingLength > 0))
                {
                    request.downloadHandler = fileHandler;
                    request.timeout = timeout;
                    if (existingLength > 0)
                    {
                        request.SetRequestHeader("Range", $"bytes={existingLength}-");
                    }

                    await request.SendWebRequest().ToUniTask(progress: progress, cancellationToken: cancellationToken);
                    requestResult = request.result;
                    responseCode = request.responseCode;
                    requestError = request.error;
                }

                if (requestResult != UnityWebRequest.Result.Success)
                {
                    LogKit.LogError($"[HttpKit] 文件下载失败 | URL={resolvedUrl} | Code={responseCode} | Error={requestError}");
                    if (!resumeIfPartial) TryDeleteFile(tempPath);
                    return false;
                }

                if (File.Exists(savePath))
                {
                    File.Delete(savePath);
                }
                File.Move(tempPath, savePath);
                return true;
            }
            catch (OperationCanceledException)
            {
                if (!resumeIfPartial) TryDeleteFile(tempPath);
                LogKit.LogWarning($"[HttpKit] 文件下载被取消 | URL={resolvedUrl}");
                return false;
            }
            catch (Exception ex)
            {
                if (!resumeIfPartial) TryDeleteFile(tempPath);
                LogKit.LogError($"[HttpKit] 文件下载异常 | URL={resolvedUrl} | Exception={ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// 受管流式文件下载处理器。
        /// 相比 Unity 内置 DownloadHandlerFile，确保 Dispose 时同步释放 Windows 文件句柄，并原生支持 206 续传与 200 覆盖切换。
        /// </summary>
        private sealed class StreamingFileDownloadHandler : DownloadHandlerScript
        {
            private readonly UnityWebRequest _request;
            private readonly string _targetPath;
            private readonly bool _requestedResume;
            private FileStream _stream;
            private bool _disposed;

            public StreamingFileDownloadHandler(UnityWebRequest request, string targetPath, bool requestedResume)
                : base(new byte[64 * 1024])
            {
                _request = request;
                _targetPath = targetPath;
                _requestedResume = requestedResume;
            }

            protected override bool ReceiveData(byte[] data, int dataLength)
            {
                if (data == null || dataLength <= 0 || _disposed)
                {
                    return true;
                }

                EnsureStreamOpen();
                _stream.Write(data, 0, dataLength);
                return true;
            }

            protected override void CompleteContent()
            {
                EnsureStreamOpen();
                CloseStream();
            }

            public new void Dispose()
            {
                if (!_disposed)
                {
                    _disposed = true;
                    CloseStream();
                }

                base.Dispose();
            }

            private void EnsureStreamOpen()
            {
                if (_stream != null) return;
                bool append = _requestedResume && _request.responseCode == 206;
                FileMode mode = append ? FileMode.Append : FileMode.Create;
                _stream = new FileStream(_targetPath, mode, FileAccess.Write, FileShare.None, 64 * 1024);
            }

            private void CloseStream()
            {
                if (_stream == null) return;
                try
                {
                    _stream.Flush();
                    _stream.Dispose();
                }
                finally
                {
                    _stream = null;
                }
            }
        }

        private static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        #endregion

        #region 核心异步逻辑

        private UniTask<HttpResponse> SendRequestAsync(string method, string url, string body,
            RequestConfig config)
        {
            return SendRequestInternalAsync(method, url, body, null, config, includeJsonHeaders: true);
        }

        private async UniTask<HttpResponse> SendRequestInternalAsync(string method, string url, string body,
            byte[] bodyBytes, RequestConfig config, bool includeJsonHeaders)
        {
            if (string.IsNullOrEmpty(url))
            {
                LogKit.LogError($"[HttpKit] 请求失败: URL 不能为空 | Method={method}");
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.Unknown,
                    error = "URL is null or empty"
                };
            }

            if (config == null)
            {
                LogKit.LogError($"[HttpKit] 请求失败: config 为空 | Method={method} | URL={url}");
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.Unknown,
                    error = "RequestConfig is null"
                };
            }

            string resolvedUrl = ResolveUrl(url);
            // The same snapshot is used by deduplication and UnityWebRequest. Reusing or
            // modifying a RequestConfig, or switching tokens, cannot change an in-flight request.
            RequestConfig snapshot = CaptureConfig(config, includeJsonHeaders);
            method = method.ToUpperInvariant();
            string identityPayload = bodyBytes != null
                ? ComputeStableBytesHash(bodyBytes)
                : body;
            string requestKey = GenerateRequestKey(method, resolvedUrl, identityPayload, snapshot);
            CancellationTokenSource internalCts = new CancellationTokenSource();
            if (!TryAddPendingRequest(requestKey, internalCts, snapshot.preventDuplicate))
            {
                internalCts.Dispose();
                LogKit.LogWarning($"[HttpKit] 拦截重复请求 | Key={requestKey} | Method={method} | URL={resolvedUrl}");
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.DuplicateRejected,
                    error = "Request is pending (Duplicate)",
                    responseCode = 0
                };
            }

            CancellationTokenSource linkedCts = snapshot.cancellationToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(internalCts.Token, snapshot.cancellationToken)
                : null;
            CancellationToken effectiveToken = linkedCts != null ? linkedCts.Token : internalCts.Token;

            IHttpInterceptor[] interceptors = snapshot.skipInterceptors
                ? Array.Empty<IHttpInterceptor>()
                : SnapshotInterceptors();

            long capturedEpoch;
            lock (_requestLock)
            {
                capturedEpoch = _sessionEpoch;
            }

            HttpRequestContext context = null;
            context = new HttpRequestContext(
                method,
                resolvedUrl,
                body,
                bodyBytes,
                snapshot,
                capturedEpoch,
                resendToken => ExecuteSingleWithRetryAsync(
                    context,
                    resendToken.CanBeCanceled ? resendToken : effectiveToken,
                    refreshAuthHeader: true));

            try
            {
                for (int i = 0; i < interceptors.Length; i++)
                {
                    await interceptors[i].OnBeforeSendAsync(context, effectiveToken);
                }

                HttpResponse response = await ExecuteSingleWithRetryAsync(context, effectiveToken, refreshAuthHeader: false);

                for (int i = interceptors.Length - 1; i >= 0; i--)
                {
                    response = await interceptors[i].OnAfterReceiveAsync(context, response, effectiveToken)
                               ?? response;
                }

                return response;
            }
            catch (OperationCanceledException)
            {
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.Cancelled,
                    error = "Request Cancelled",
                    attemptCount = context.Attempt + 1
                };
            }
            catch (Exception ex)
            {
                LogKit.LogError($"[HttpKit] 拦截器或管线异常 | Method={method} | URL={resolvedUrl} | Exception={ex.Message}");
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.Unknown,
                    error = ex.Message,
                    attemptCount = context.Attempt + 1
                };
            }
            finally
            {
                RemovePendingRequest(requestKey, internalCts);
                linkedCts?.Dispose();
                internalCts.Dispose();
            }
        }

        private async UniTask<HttpResponse> ExecuteSingleWithRetryAsync(
            HttpRequestContext context,
            CancellationToken token,
            bool refreshAuthHeader)
        {
            HttpRetryPolicy policy = context.Config.retryPolicy ?? GetDefaultRetryPolicy();
            int attempt = 0;
            while (true)
            {
                if (!IsSessionEpochCurrent(context.SessionEpoch))
                {
                    return new HttpResponse
                    {
                        isSuccess = false,
                        errorKind = HttpErrorKind.Cancelled,
                        error = "Request Cancelled",
                        attemptCount = attempt
                    };
                }

                context.Attempt = attempt;
                if (refreshAuthHeader)
                {
                    ApplyLatestAuthHeader(context);
                }

                HttpResponse response = await SendOneAttemptAsync(context, token);
                response.attemptCount = attempt + 1;

                if (policy == null || !policy.ShouldRetry(response, attempt))
                {
                    return response;
                }

                float delaySeconds = policy.GetDelaySeconds(attempt);
                attempt++;
                if (delaySeconds > 0f)
                {
                    try
                    {
                        await UniTask.Delay(TimeSpan.FromSeconds(delaySeconds), DelayType.UnscaledDeltaTime,
                            PlayerLoopTiming.Update, token);
                    }
                    catch (OperationCanceledException)
                    {
                        return new HttpResponse
                        {
                            isSuccess = false,
                            errorKind = HttpErrorKind.Cancelled,
                            error = "Request Cancelled",
                            attemptCount = attempt
                        };
                    }
                }
            }
        }

        private async UniTask<HttpResponse> SendOneAttemptAsync(HttpRequestContext context, CancellationToken token)
        {
            HttpResponse response = new HttpResponse();
            UnityWebRequest request = null;

            try
            {
                request = CreateWebRequest(context.Method, context.Url, context.Body, context.BodyBytes, context.Config);

                IProgress<float> progress = context.Config.onProgress != null
                    ? Progress.Create<float>(context.Config.onProgress)
                    : null;

                await request.SendWebRequest().ToUniTask(progress: progress, cancellationToken: token);
                response = ProcessResponse(request);

                if (!response.isSuccess)
                {
                    LogKit.LogWarning(
                        $"[HttpKit] 请求失败 | Method={context.Method} | URL={context.Url} | Code={response.responseCode} | Kind={response.errorKind} | Error={response.error}");
                }
            }
            catch (OperationCanceledException)
            {
                response.isSuccess = false;
                response.errorKind = HttpErrorKind.Cancelled;
                response.error = "Request Cancelled";
                LogKit.Log($"[HttpKit] 请求已取消 | Method={context.Method} | URL={context.Url}");
            }
            catch (UnityWebRequestException uwrEx)
            {
                response = ProcessResponse(uwrEx.UnityWebRequest);
                if (response.errorKind == HttpErrorKind.ProtocolError)
                {
                    // 4xx/5xx 协议响应常被拦截器（如 401 刷新 Token）或重试策略恢复，使用 Warning 避免误报红错。
                    LogKit.LogWarning(
                        $"[HttpKit] HTTP 协议失败 | Method={context.Method} | URL={context.Url} | Code={response.responseCode} | Error={response.error}");
                }
                else
                {
                    LogKit.LogError($"[HttpKit] 网络异常 | Method={context.Method} | URL={context.Url} | Exception={uwrEx.Message}");
                }
            }
            catch (Exception ex)
            {
                response.isSuccess = false;
                response.errorKind = HttpErrorKind.Unknown;
                response.error = ex.Message;
                LogKit.LogError($"[HttpKit] 未知异常 | Method={context.Method} | URL={context.Url} | Exception={ex.Message}");
            }
            finally
            {
                request?.Dispose();
            }

            return response;
        }

        private UnityWebRequest CreateWebRequest(string method, string url, string body, byte[] bodyBytes,
            RequestConfig config)
        {
            UnityWebRequest request = new UnityWebRequest(url, method);

            if (bodyBytes != null && bodyBytes.Length > 0)
            {
                request.uploadHandler = new UploadHandlerRaw(bodyBytes);
            }
            else if (!string.IsNullOrEmpty(body))
            {
                byte[] bodyRaw = Encoding.UTF8.GetBytes(body);
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            }

            request.downloadHandler = new DownloadHandlerBuffer();
            if (config.headers != null)
            {
                foreach (KeyValuePair<string, string> header in config.headers)
                {
                    request.SetRequestHeader(header.Key, header.Value);
                }
            }

            request.timeout = config.timeout;
            return request;
        }

        private HttpResponse ProcessResponse(UnityWebRequest request)
        {
            if (request == null)
            {
                return new HttpResponse
                {
                    isSuccess = false,
                    errorKind = HttpErrorKind.Unknown,
                    error = "Request object is null"
                };
            }

            byte[] rawData = request.downloadHandler?.data;
            HttpResponse response = new HttpResponse
            {
                responseCode = request.responseCode,
                responseBytes = rawData,
                responseText = request.downloadHandler?.text ?? string.Empty
            };

            bool isNetworkError = request.result == UnityWebRequest.Result.ConnectionError;
            bool isProtocolError = request.result == UnityWebRequest.Result.ProtocolError;
            bool isDataError = request.result == UnityWebRequest.Result.DataProcessingError;

            if (isNetworkError || isProtocolError || isDataError)
            {
                response.isSuccess = false;
                response.error = request.error;
                if (isProtocolError)
                {
                    response.errorKind = HttpErrorKind.ProtocolError;
                }
                else if (isDataError)
                {
                    response.errorKind = HttpErrorKind.DataError;
                }
                else if (!string.IsNullOrEmpty(request.error) &&
                         request.error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    response.errorKind = HttpErrorKind.Timeout;
                }
                else
                {
                    response.errorKind = HttpErrorKind.NetworkError;
                }
            }
            else
            {
                response.isSuccess = true;
                response.errorKind = HttpErrorKind.None;
            }

            Dictionary<string, string> responseHeaders = request.GetResponseHeaders();
            if (responseHeaders != null)
            {
                foreach (KeyValuePair<string, string> kvp in responseHeaders)
                {
                    response.headers[kvp.Key] = kvp.Value;
                }
            }

            return response;
        }

        private IHttpInterceptor[] SnapshotInterceptors()
        {
            lock (_requestLock)
            {
                return _interceptors.Count == 0 ? Array.Empty<IHttpInterceptor>() : _interceptors.ToArray();
            }
        }

        private bool IsSessionEpochCurrent(long capturedEpoch)
        {
            lock (_requestLock)
            {
                return _sessionEpoch == capturedEpoch;
            }
        }

        private void ApplyLatestAuthHeader(HttpRequestContext context)
        {
            if (context?.Config == null) return;
            lock (_requestLock)
            {
                // 仅当会话代次未变且作用域一致时才刷新 Authorization，严禁跨账号读取新账号 Token。
                if (_sessionEpoch != context.SessionEpoch ||
                    !string.Equals(_requestScope, context.RequestScope, StringComparison.Ordinal))
                {
                    return;
                }

                if (!string.IsNullOrEmpty(_authToken))
                {
                    context.Config.headers["Authorization"] = $"{_tokenType} {_authToken}";
                }
            }
        }

        internal static RequestConfig SnapshotRequestConfig(RequestConfig config, bool includeJsonHeaders)
        {
            return TryGetInstance(out HttpKit instance) ? instance.CaptureConfig(config, includeJsonHeaders) : null;
        }

        private RequestConfig CaptureConfig(RequestConfig config, bool includeJsonHeaders = true)
        {
            var snapshot = new RequestConfig
            {
                autoInjectToken = false,
                preventDuplicate = config.preventDuplicate,
                timeout = config.timeout,
                onProgress = config.onProgress,
                cancellationToken = config.cancellationToken,
                retryPolicy = config.retryPolicy,
                skipInterceptors = config.skipInterceptors
            };
            if (includeJsonHeaders)
            {
                snapshot.headers["Content-Type"] = "application/json";
                snapshot.headers["Accept"] = "application/json";
            }

            lock (_requestLock)
            {
                if (includeJsonHeaders)
                {
                    foreach (KeyValuePair<string, string> header in _defaultHeaders)
                    {
                        snapshot.headers[header.Key] = header.Value;
                    }
                }
            }

            if (config.headers != null)
                foreach (KeyValuePair<string, string> header in config.headers)
                    snapshot.headers[header.Key] = header.Value;

            lock (_requestLock)
            {
                snapshot.requestScope = config.requestScope ?? _requestScope;
                if (config.autoInjectToken && !string.IsNullOrEmpty(_authToken) &&
                    !snapshot.headers.ContainsKey("Authorization"))
                    snapshot.headers["Authorization"] = $"{_tokenType} {_authToken}";
            }
            return snapshot;
        }

        internal static string GenerateRequestKey(string method, string url, string body, RequestConfig snapshot)
        {
            var identity = new StringBuilder();
            void Append(string value)
            {
                value = value ?? string.Empty;
                identity.Append(value.Length).Append(':').Append(value);
            }
            Append(method.ToUpperInvariant());
            Append(url);
            Append(body);
            Append(snapshot.requestScope);
            foreach (KeyValuePair<string, string> header in snapshot.headers.OrderBy(
                         pair => pair.Key, StringComparer.OrdinalIgnoreCase))
            {
                Append(header.Key.ToLowerInvariant());
                Append(header.Value);
            }
            return ComputeStableBodyHash(identity.ToString());
        }

        #endregion

        #region 取消控制

        /// <summary>
        /// 取消当前作用域中，与指定 Method + URL + Body + 有效请求头匹配的活动请求。
        /// 使用自定义请求配置时，应传入与发送时一致的 config。
        /// </summary>
        public void CancelRequest(string url, string method = "GET", string body = null)
        {
            CancelRequest(url, new RequestConfig(), method, body);
        }

        public void CancelRequest(string url, RequestConfig config, string method = "GET", string body = null)
        {
            string resolvedUrl = ResolveUrl(url);
            string key = GenerateRequestKey(method, resolvedUrl, body, CaptureConfig(config ?? new RequestConfig()));

            CancellationTokenSource[] ctsList;
            lock (_requestLock)
            {
                if (!_activeCTS.TryGetValue(key, out HashSet<CancellationTokenSource> group) || group.Count == 0)
                {
                    return;
                }

                ctsList = group.ToArray();
            }

            CancelSources(ctsList);

            LogKit.Log($"[HttpKit] 触发取消 | Method={method} | URL={url} | Count={ctsList.Length}");
        }

        /// <summary>取消当前实例跟踪的全部活动请求。</summary>
        public void CancelAllRequests()
        {
            CancellationTokenSource[] ctsList;
            lock (_requestLock)
            {
                var snapshot = new List<CancellationTokenSource>(_activeCTS.Count * 2);
                foreach (HashSet<CancellationTokenSource> group in _activeCTS.Values)
                {
                    snapshot.AddRange(group);
                }

                _activeCTS.Clear();
                ctsList = snapshot.ToArray();
            }

            CancelSources(ctsList);
        }

        #endregion

        #region Public API - Async

        /// <summary>使用完整配置发送文本/JSON 请求，包括账号作用域、去重、拦截器、重试、认证头和取消匹配。</summary>
        public static UniTask<HttpResponse> SendAsync(string method, string url, string body = null,
            RequestConfig config = null)
        {
            if (string.IsNullOrWhiteSpace(method)) throw new ArgumentException("HTTP method is required", nameof(method));
            return TryGetInstance(out HttpKit instance)
                ? instance.SendRequestAsync(method, url, body, config ?? new RequestConfig())
                : UniTask.FromResult(CreateUnavailableResponse());
        }

        /// <summary>
        /// 发送二进制载荷请求（适用于 Protobuf 等二进制协议），返回包含 <see cref="HttpResponse.responseBytes"/> 的响应。
        /// </summary>
        public static UniTask<HttpResponse> SendBytesAsync(string method, string url, byte[] bodyBytes,
            RequestConfig config = null)
        {
            if (string.IsNullOrWhiteSpace(method)) throw new ArgumentException("HTTP method is required", nameof(method));
            RequestConfig effective = config ?? new RequestConfig();
            if (effective.headers == null)
            {
                effective.headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            if (!effective.headers.ContainsKey("Content-Type"))
            {
                effective.headers["Content-Type"] = "application/octet-stream";
            }

            return TryGetInstance(out HttpKit instance)
                ? instance.SendRequestInternalAsync(method, url, null, bodyBytes, effective, includeJsonHeaders: false)
                : UniTask.FromResult(CreateUnavailableResponse());
        }

        /// <summary>发送 GET 请求。</summary>
        public static async UniTask<HttpResponse> GetAsync(string url, Dictionary<string, string> headers = null,
            int timeout = 30)
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return CreateUnavailableResponse();
            }

            RequestConfig config = new RequestConfig
            {
                headers = headers,
                timeout = timeout
            };

            return await instance.SendRequestAsync("GET", url, null, config);
        }

        /// <summary>
        /// 发送 GET 请求并尝试将成功响应反序列化为 T。
        /// 原始 HttpResponse 始终随结果返回。
        /// </summary>
        public static async UniTask<(T data, HttpResponse response)> GetJsonAsync<T>(string url,
            Dictionary<string, string> headers = null, int timeout = 30)
        {
            HttpResponse response = await GetAsync(url, headers, timeout);
            T data = default;
            if (response.isSuccess)
            {
                response.TryDeserialize(out data);
            }

            return (data, response);
        }

        /// <summary>发送 JSON POST 请求。</summary>
        public static async UniTask<HttpResponse> PostAsync(string url, string jsonBody,
            Dictionary<string, string> headers = null, int timeout = 30)
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return CreateUnavailableResponse();
            }

            RequestConfig config = new RequestConfig
            {
                headers = headers,
                timeout = timeout
            };

            return await instance.SendRequestAsync("POST", url, jsonBody, config);
        }

        /// <summary>将 dataObject 序列化为 JSON 后发送 POST。</summary>
        public static async UniTask<HttpResponse> PostAsync<T>(string url, T dataObject,
            Dictionary<string, string> headers = null, int timeout = 30)
        {
            string json = JsonConvert.SerializeObject(dataObject);
            return await PostAsync(url, json, headers, timeout);
        }

        /// <summary>
        /// 序列化请求对象发送 POST，并尝试反序列化成功响应。
        /// </summary>
        public static async UniTask<(TResponse data, HttpResponse response)> PostJsonAsync<TRequest, TResponse>(
            string url,
            TRequest requestData,
            Dictionary<string, string> headers = null,
            int timeout = 30)
        {
            HttpResponse response = await PostAsync(url, requestData, headers, timeout);
            TResponse data = default;
            if (response.isSuccess)
            {
                response.TryDeserialize(out data);
            }

            return (data, response);
        }

        /// <summary>发送 JSON PUT 请求。</summary>
        public static async UniTask<HttpResponse> PutAsync(string url, string jsonBody,
            Dictionary<string, string> headers = null, int timeout = 30)
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return CreateUnavailableResponse();
            }

            RequestConfig config = new RequestConfig
            {
                headers = headers,
                timeout = timeout
            };

            return await instance.SendRequestAsync("PUT", url, jsonBody, config);
        }

        /// <summary>发送 DELETE 请求。</summary>
        public static async UniTask<HttpResponse> DeleteAsync(string url, Dictionary<string, string> headers = null,
            int timeout = 30)
        {
            if (!TryGetInstance(out HttpKit instance))
            {
                return CreateUnavailableResponse();
            }

            RequestConfig config = new RequestConfig
            {
                headers = headers,
                timeout = timeout
            };

            return await instance.SendRequestAsync("DELETE", url, null, config);
        }

        #endregion

        #region Public API - Fire & Forget

        /// <summary>GET 的回调式兼容入口，内部仍使用 UniTask。</summary>
        public static void Get(string url, Action<HttpResponse> onComplete, Dictionary<string, string> headers = null)
        {
            GetAsync(url, headers).ContinueWith(response => onComplete?.Invoke(response)).Forget();
        }

        /// <summary>POST 的回调式兼容入口。</summary>
        public static void Post(string url, string jsonBody, Action<HttpResponse> onComplete,
            Dictionary<string, string> headers = null)
        {
            PostAsync(url, jsonBody, headers).ContinueWith(response => onComplete?.Invoke(response)).Forget();
        }

        /// <summary>GET + JSON 反序列化的回调式兼容入口。</summary>
        public static void GetJson<T>(string url, Action<T, HttpResponse> onComplete)
        {
            GetJsonAsync<T>(url).ContinueWith(result => onComplete?.Invoke(result.data, result.response)).Forget();
        }

        /// <summary>POST + JSON 请求/响应的回调式兼容入口。</summary>
        public static void PostJson<TRequest, TResponse>(string url, TRequest requestData,
            Action<TResponse, HttpResponse> onComplete)
        {
            PostJsonAsync<TRequest, TResponse>(url, requestData)
                .ContinueWith(result => onComplete?.Invoke(result.data, result.response))
                .Forget();
        }

        #endregion

        private bool TryAddPendingRequest(string requestKey, CancellationTokenSource cts, bool preventDuplicate)
        {
            lock (_requestLock)
            {
                if (preventDuplicate && _activeCTS.TryGetValue(requestKey, out var pending) && pending.Count > 0)
                    return false;
                if (!_activeCTS.TryGetValue(requestKey, out HashSet<CancellationTokenSource> group))
                {
                    group = new HashSet<CancellationTokenSource>();
                    _activeCTS[requestKey] = group;
                }

                group.Add(cts);
                return true;
            }
        }

        private static void CancelSources(IEnumerable<CancellationTokenSource> sources)
        {
            foreach (CancellationTokenSource source in sources)
            {
                try { source.Cancel(); }
                catch (ObjectDisposedException) { /* The completed request already removed itself. */ }
            }
        }

        private void RemovePendingRequest(string requestKey, CancellationTokenSource cts)
        {
            lock (_requestLock)
            {
                if (!_activeCTS.TryGetValue(requestKey, out HashSet<CancellationTokenSource> group))
                {
                    return;
                }

                group.Remove(cts);
                if (group.Count == 0)
                {
                    _activeCTS.Remove(requestKey);
                }
            }
        }

        private static string ComputeStableBodyHash(string body)
        {
            if (string.IsNullOrEmpty(body))
            {
                return "0";
            }

            return ComputeStableBytesHash(Encoding.UTF8.GetBytes(body));
        }

        private static string ComputeStableBytesHash(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
            {
                return "0";
            }

            using SHA256 sha256 = SHA256.Create();
            byte[] hash = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", string.Empty);
        }

        private static HttpResponse CreateUnavailableResponse()
        {
            return new HttpResponse
            {
                isSuccess = false,
                errorKind = HttpErrorKind.Unavailable,
                error = "HttpKit is unavailable during shutdown or disposal"
            };
        }
    }
}
