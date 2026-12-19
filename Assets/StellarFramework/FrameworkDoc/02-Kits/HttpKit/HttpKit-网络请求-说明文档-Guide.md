# HttpKit 网络请求说明文档 / HttpKit Guide

## 中文

### 定位与分包边界

`HttpKit`（命名空间 `StellarFramework`）是基于 `UnityWebRequest` + `UniTask` 的 HTTP 客户端门面，提供文本/JSON/二进制请求、流式文件下载、图片缓存下载、指数退避重试、请求拦截器、账号作用域隔离与重复请求拦截。

- `HttpKit`：核心请求、文件下载、`HttpImageDownload`（`Texture2D` / `Sprite` 缓存下载），JSON 便捷方法依赖 `Newtonsoft.Json`。
- `HttpKit.UnityUGUIAdapter`：启用 `STELLARFRAMEWORK_UGUI` 编译宏后，解锁 `HttpImageDownload.DownloadToImageAsync` / `DownloadToRawImageAsync`。

### 核心 API 速查

#### 1. 全局配置（BaseUrl / 默认头 / 重试 / 拦截器）

| API | 说明 |
| --- | --- |
| `HttpKit.SetBaseUrl(string baseUrl)` / `GetBaseUrl()` / `ClearBaseUrl()` | 配置全局根地址（自动裁剪尾部 `/`）。相对路径如 `"v1/user"` 会自动拼接；含 `://` 的绝对 URL 保持原样。 |
| `HttpKit.ResolveUrl(string url)` | 按当前 `BaseUrl` 解析最终 URL。 |
| `HttpKit.SetDefaultHeader(string name, string value)` / `RemoveDefaultHeader` / `ClearDefaultHeaders` | 全局默认请求头（仅附带在 JSON/文本请求上，单次 `RequestConfig.headers` 可覆盖）。 |
| `HttpKit.SetDefaultRetryPolicy(HttpRetryPolicy policy)` / `GetDefaultRetryPolicy()` | 配置全局默认重试策略；传 `null` 等价于 `HttpRetryPolicy.None`。 |
| `HttpKit.AddInterceptor(IHttpInterceptor)` / `RemoveInterceptor` / `ClearInterceptors` | 注册或移除全局拦截器。 |

#### 2. 发送请求与下载

```csharp
// 通用完整配置入口
UniTask<HttpResponse> HttpKit.SendAsync(string method, string url, string body = null, RequestConfig config = null)
UniTask<HttpResponse> HttpKit.SendBytesAsync(string method, string url, byte[] bodyBytes, RequestConfig config = null)

// 常用便捷方法
UniTask<HttpResponse> HttpKit.GetAsync(string url, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<(T data, HttpResponse response)> HttpKit.GetJsonAsync<T>(string url, Dictionary<string, string> headers = null, int timeout = 30)

UniTask<HttpResponse> HttpKit.PostAsync(string url, string jsonBody, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<HttpResponse> HttpKit.PostAsync<T>(string url, T dataObject, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<(TResponse data, HttpResponse response)> HttpKit.PostJsonAsync<TRequest, TResponse>(string url, TRequest requestData, Dictionary<string, string> headers = null, int timeout = 30)

UniTask<HttpResponse> HttpKit.PutAsync(string url, string jsonBody, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<HttpResponse> HttpKit.DeleteAsync(string url, Dictionary<string, string> headers = null, int timeout = 30)

// 流式文件下载（写 .tmp 成功后替换目标文件；resumeIfPartial=true 支持 Range 206 续传）
UniTask<bool> HttpKit.DownloadFileAsync(string url, string savePath, Action<float> onProgress = null, int timeout = 60, CancellationToken cancellationToken = default, bool resumeIfPartial = false)
```

> 回调兼容入口：`HttpKit.Get` / `Post` / `GetJson<T>` / `PostJson<TRequest, TResponse>`。取消控制通过实例方法调用：`HttpKit.Instance.CancelRequest(...)`、`HttpKit.Instance.CancelAllRequests()`。

#### 3. 响应与错误分类（`HttpResponse` / `HttpErrorKind`）

`HttpResponse` 包含 `isSuccess`、`responseCode`、`responseText`、`responseBytes`、`error`、`errorKind`、`attemptCount`、`headers`，以及反序列化方法 `Deserialize<T>()` 与 `TryDeserialize<T>(out T result)`。

业务分支应判断 `response.errorKind` 而非解析错误字符串：

| `HttpErrorKind` | 含义 |
| --- | --- |
| `None` | 请求成功 |
| `NetworkError` | 断网、DNS、TLS 或连接失败 |
| `ProtocolError` | 服务端返回非 2xx 状态码 |
| `DataError` | UnityWebRequest 数据处理失败 |
| `Timeout` | 请求超时 |
| `Cancelled` | 调用方取消、对象销毁或切换账号/登出取消 |
| `DuplicateRejected` | 开启 `RequestConfig.preventDuplicate` 后被同签名在途请求拦截 |
| `Unavailable` | 应用正在退出或 `HttpKit` 实例不可用 |
| `Unknown` | 参数非法或管线/拦截器未捕获异常 |

#### 4. 重试策略（`HttpRetryPolicy`）

默认策略为 `HttpRetryPolicy.None`（不重试）。可通过 `HttpRetryPolicy.CreateDefault(maxRetries: 2, initialDelaySeconds: 0.5f)` 启用指数退避，默认仅重试瞬态错误：`NetworkError`（`RetryOnConnectionError`）、`Timeout`（`RetryOnTimeout`）以及状态码 `408 / 429 / 500 / 502 / 503 / 504`（`RetryStatusCodes`）。

- `Cancelled`、`DuplicateRejected`、`Unavailable` 永不重试。
- 可通过 `CustomShouldRetry`（`Func<HttpResponse, int, bool>`）接管判定逻辑；重试等待使用 `UnscaledDeltaTime`，不受 `Time.timeScale` 影响。
- 单次请求可在 `RequestConfig.retryPolicy` 中覆盖全局策略（例如对非幂等支付 POST 传入 `HttpRetryPolicy.None`）。

#### 5. 拦截器与请求上下文（`IHttpInterceptor` / `HttpRequestContext`）

`IHttpInterceptor` 定义两个异步钩子：

- `OnBeforeSendAsync(HttpRequestContext context, CancellationToken ct)`：按注册顺序**正序**执行，可改写 `context.Url`、`context.Body`、`context.BodyBytes` 或 `context.Config.headers`，并通过 `context.Items` 向响应阶段传递数据。
- `OnAfterReceiveAsync(HttpRequestContext context, HttpResponse response, CancellationToken ct)`：按注册顺序**逆序**执行，可记录耗时、统一解包错误，或调用 `await context.ResendAsync(ct)` 在刷新 Token 后重放请求。

`HttpRequestContext` 关键成员：`Method`、`Url`、`Body`、`BodyBytes`、`Config`、`Attempt`、`ReplayCount`、`SessionEpoch`、`RequestScope`、`Items`、`ResendAsync(CancellationToken = default)`。

- `ResendAsync` 单次请求最多允许重放 **2 次**（超出抛 `InvalidOperationException`），并在重放前仅当 `SessionEpoch` 与 `RequestScope` 未变化时自动注入最新 `Authorization`。
- 拦截器内部发出的辅助请求（如刷新 Token）**必须**设置 `RequestConfig.skipInterceptors = true`，避免递归重入。

#### 6. 认证 Token、账号作用域与登出

| API | 用途 |
| --- | --- |
| `HttpKit.IsValidAuthToken(string token)` | 校验 Token 非空白且不含 `\r` / `\n`（防止请求头注入）。 |
| `HttpKit.SetAuthContext(string scope, string token, string tokenType = "Bearer", bool cancelPendingRequests = true)` | 登录或切换账号时**原子切换**作用域与 Token，推进会话代次并默认取消旧会话请求与图片缓存。 |
| `HttpKit.SetAuthToken(string token, string tokenType = "Bearer")` | 同账号更新 Token（不推进代次、不取消旧请求）。 |
| `HttpKit.TryRefreshAuthToken(string expectedScope, string newToken, string tokenType = "Bearer")` | 仅当当前作用域与 `expectedScope` 一致且 Token 合法时原子更新；401 异步刷新必须使用此方法，防止切号后旧刷新结果污染新账号。 |
| `HttpKit.SetRequestScope(string scope, bool cancelPendingRequests = true)` | Cookie 或无 Token 场景切换账号作用域。 |
| `HttpKit.ClearAuthToken()` | 仅清空 Token，不切换作用域。 |
| `HttpKit.Logout(bool cancelPendingRequests = true)` | 原子登出：清空作用域与 Token、强制推进 `SessionEpoch`、取消全部在途请求并清空 `HttpImageDownload` 缓存。 |

### 最小可运行示例

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;

public sealed class AuthRefreshInterceptor : IHttpInterceptor
{
    public UniTask OnBeforeSendAsync(HttpRequestContext context, CancellationToken ct)
    {
        context.Config.headers["X-Client-Ver"] = "2.1.1";
        return UniTask.CompletedTask;
    }

    public async UniTask<HttpResponse> OnAfterReceiveAsync(
        HttpRequestContext context, HttpResponse response, CancellationToken ct)
    {
        if (response.responseCode != 401 || context.ReplayCount > 0)
            return response;

        // 刷新请求必须跳过拦截器，且携带外部取消令牌
        HttpResponse refreshResp = await HttpKit.SendAsync(
            "POST",
            "auth/refresh",
            body: "{\"refreshToken\":\"...\"}",
            config: new RequestConfig
            {
                autoInjectToken = false,
                skipInterceptors = true,
                retryPolicy = HttpRetryPolicy.None,
                cancellationToken = ct
            });

        if (!refreshResp.TryDeserialize(out RefreshDto dto) || !HttpKit.IsValidAuthToken(dto.AccessToken))
            return response;

        // 仅当未切号/未登出时写入新 Token，再重放原请求
        if (!HttpKit.TryRefreshAuthToken(context.RequestScope, dto.AccessToken))
            return response;

        return await context.ResendAsync(ct);
    }

    private sealed class RefreshDto { public string AccessToken; }
}

public sealed class AccountApi
{
    public void InitNetwork()
    {
        HttpKit.SetBaseUrl("https://api.example.com/v1");
        HttpKit.SetDefaultRetryPolicy(HttpRetryPolicy.CreateDefault(maxRetries: 2, initialDelaySeconds: 0.5f));
        HttpKit.AddInterceptor(new AuthRefreshInterceptor());
    }

    public async UniTask<UserDto> LoginAndFetchProfileAsync(string userId, string token)
    {
        HttpKit.SetAuthContext($"account:{userId}", token);

        var (profile, resp) = await HttpKit.GetJsonAsync<UserDto>("user/profile");
        if (!resp.isSuccess)
        {
            LogKit.LogWarning($"Fetch profile failed: {resp.errorKind} ({resp.responseCode})");
            return null;
        }
        return profile;
    }

    public async UniTask<bool> ClaimDailyRewardAsync(CancellationToken ct)
    {
        // 非幂等写接口建议关闭重试并开启防连点去重
        HttpResponse resp = await HttpKit.SendAsync(
            "POST",
            "reward/claim",
            body: "{}",
            config: new RequestConfig
            {
                preventDuplicate = true,
                retryPolicy = HttpRetryPolicy.None,
                cancellationToken = ct
            });
        return resp.isSuccess;
    }

    public void OnLogout() => HttpKit.Logout(cancelPendingRequests: true);

    public sealed class UserDto { public string Id; public string Name; }
}
```

### 安全与常见坑提醒

- **强制 HTTPS/TLS**：生产环境 `BaseUrl` 与所有接口必须使用 `https://`，严禁在正式包中绕过证书校验（自定义 `CertificateHandler` 返回 `true` 会直接引入中间人攻击）。
- **禁止日志输出 Token**：不要打印 `Authorization` 请求头或 `HttpKit.GetAuthToken()` 的原文；`HttpKit` 内部对请求头做 SHA-256 哈希参与去重键，不暴露凭据明文。
- **校验外部 Token**：写入持久化恢复或 SDK 回调来的 Token 前，先用 `HttpKit.IsValidAuthToken` 校验，过滤非法空白或 CR/LF 控制字符。
- **非幂等写请求禁用重试**：全局开启 `SetDefaultRetryPolicy` 时，充值、下单、扣道具等非幂等 POST 应显式传入 `retryPolicy = HttpRetryPolicy.None` 或由服务端保证幂等键。
- **切号必须用 `SetAuthContext` / `Logout`**：单独调用 `ClearAuthToken()` 不会推进会话代次也不会取消旧请求；登出或切号必须调用 `Logout()` 或 `SetAuthContext(...)`。
- **不要手动销毁缓存图片**：`HttpImageDownload` 返回的 `Texture2D` / `Sprite` 由内部 LRU 缓存（默认上限 128，可通过 `MaxTextureCacheCount` / `MaxSpriteCacheCount` 调整）统一管理，业务层禁止直接 `Object.Destroy`，需要清理请调用 `HttpImageDownload.ClearCache(...)`。

---

## English

### Overview & Package Boundaries

`HttpKit` (namespace `StellarFramework`) wraps `UnityWebRequest` and `UniTask` to provide text/JSON/binary requests, resumable file downloads, cached image downloads, exponential-backoff retries, request/response interceptors, account-scope isolation, and duplicate-request suppression.

- `HttpKit`: Core HTTP methods, file downloads, and `HttpImageDownload` (`Texture2D` / `Sprite` LRU cache). JSON helpers depend on `Newtonsoft.Json`.
- `HttpKit.UnityUGUIAdapter`: Enables `STELLARFRAMEWORK_UGUI` to add `HttpImageDownload.DownloadToImageAsync` and `DownloadToRawImageAsync`.

### Core API Reference

#### 1. Global Configuration (BaseUrl / Default Headers / Retry / Interceptors)

| API | Description |
| --- | --- |
| `HttpKit.SetBaseUrl(string baseUrl)` / `GetBaseUrl()` / `ClearBaseUrl()` | Sets the global base URL (trims trailing `/`). Relative paths like `"v1/user"` resolve against it; absolute URLs containing `://` remain untouched. |
| `HttpKit.ResolveUrl(string url)` | Resolves a relative or absolute URL against the current `BaseUrl`. |
| `HttpKit.SetDefaultHeader(string name, string value)` / `RemoveDefaultHeader` / `ClearDefaultHeaders` | Global headers attached to text/JSON requests (overridden by per-request `RequestConfig.headers`). |
| `HttpKit.SetDefaultRetryPolicy(HttpRetryPolicy policy)` / `GetDefaultRetryPolicy()` | Sets the default retry policy; `null` resets to `HttpRetryPolicy.None`. |
| `HttpKit.AddInterceptor(IHttpInterceptor)` / `RemoveInterceptor` / `ClearInterceptors` | Registers or removes global interceptors. |

#### 2. Request & Download Signatures

```csharp
// Full-control entry points
UniTask<HttpResponse> HttpKit.SendAsync(string method, string url, string body = null, RequestConfig config = null)
UniTask<HttpResponse> HttpKit.SendBytesAsync(string method, string url, byte[] bodyBytes, RequestConfig config = null)

// Convenience methods
UniTask<HttpResponse> HttpKit.GetAsync(string url, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<(T data, HttpResponse response)> HttpKit.GetJsonAsync<T>(string url, Dictionary<string, string> headers = null, int timeout = 30)

UniTask<HttpResponse> HttpKit.PostAsync(string url, string jsonBody, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<HttpResponse> HttpKit.PostAsync<T>(string url, T dataObject, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<(TResponse data, HttpResponse response)> HttpKit.PostJsonAsync<TRequest, TResponse>(string url, TRequest requestData, Dictionary<string, string> headers = null, int timeout = 30)

UniTask<HttpResponse> HttpKit.PutAsync(string url, string jsonBody, Dictionary<string, string> headers = null, int timeout = 30)
UniTask<HttpResponse> HttpKit.DeleteAsync(string url, Dictionary<string, string> headers = null, int timeout = 30)

// Streaming download (writes to .tmp then moves to savePath; resumeIfPartial=true sends Range header)
UniTask<bool> HttpKit.DownloadFileAsync(string url, string savePath, Action<float> onProgress = null, int timeout = 60, CancellationToken cancellationToken = default, bool resumeIfPartial = false)
```

> Callback wrappers (`Get`, `Post`, `GetJson<T>`, `PostJson<TRequest, TResponse>`) are also available. Cancellation uses instance methods: `HttpKit.Instance.CancelRequest(...)` and `HttpKit.Instance.CancelAllRequests()`.

#### 3. Response & Structured Errors (`HttpResponse` / `HttpErrorKind`)

`HttpResponse` exposes `isSuccess`, `responseCode`, `responseText`, `responseBytes`, `error`, `errorKind`, `attemptCount`, `headers`, plus `Deserialize<T>()` and `TryDeserialize<T>(out T result)`.

Branch on `response.errorKind` instead of string-matching `response.error`:

| `HttpErrorKind` | Meaning |
| --- | --- |
| `None` | Request succeeded |
| `NetworkError` | Offline, DNS, TLS, or connection failure |
| `ProtocolError` | Non-2xx HTTP status code |
| `DataError` | `UnityWebRequest` data processing failure |
| `Timeout` | Request exceeded configured timeout |
| `Cancelled` | Cancelled by caller token, object destruction, or session switch/logout |
| `DuplicateRejected` | Blocked by an identical in-flight request when `RequestConfig.preventDuplicate = true` |
| `Unavailable` | Application is quitting or `HttpKit` instance is unavailable |
| `Unknown` | Invalid arguments or unhandled interceptor/pipeline exception |

#### 4. Retry Policy (`HttpRetryPolicy`)

Retries are disabled by default (`HttpRetryPolicy.None`). Call `HttpRetryPolicy.CreateDefault(maxRetries: 2, initialDelaySeconds: 0.5f)` for exponential backoff on transient failures: `NetworkError` (`RetryOnConnectionError`), `Timeout` (`RetryOnTimeout`), and status codes `408 / 429 / 500 / 502 / 503 / 504` (`RetryStatusCodes`).

- `Cancelled`, `DuplicateRejected`, and `Unavailable` are never retried.
- Override retry eligibility with `CustomShouldRetry` (`Func<HttpResponse, int, bool>`). Backoff delays use `UnscaledDeltaTime`.
- Override globally via `HttpKit.SetDefaultRetryPolicy(...)` or per request via `RequestConfig.retryPolicy`.

#### 5. Interceptors & Request Context (`IHttpInterceptor` / `HttpRequestContext`)

`IHttpInterceptor` hooks:

- `OnBeforeSendAsync(HttpRequestContext context, CancellationToken ct)`: Runs in registration order. Mutate `context.Url`, `context.Body`, `context.BodyBytes`, or `context.Config.headers`, and pass per-request state via `context.Items`.
- `OnAfterReceiveAsync(HttpRequestContext context, HttpResponse response, CancellationToken ct)`: Runs in reverse registration order. Inspect responses, map errors, or replay via `await context.ResendAsync(ct)`.

`HttpRequestContext` members: `Method`, `Url`, `Body`, `BodyBytes`, `Config`, `Attempt`, `ReplayCount`, `SessionEpoch`, `RequestScope`, `Items`, `ResendAsync(CancellationToken = default)`.

- `ResendAsync` allows at most **2 replays** per request (throws `InvalidOperationException` past the cap) and refreshes the `Authorization` header only if `SessionEpoch` and `RequestScope` still match.
- Any auxiliary HTTP call sent from inside an interceptor (such as token refresh) **must** set `RequestConfig.skipInterceptors = true` to avoid recursion.

#### 6. Auth Token, Account Scope & Logout

| API | Purpose |
| --- | --- |
| `HttpKit.IsValidAuthToken(string token)` | Verifies non-whitespace token with no `\r` or `\n` (prevents header injection). |
| `HttpKit.SetAuthContext(string scope, string token, string tokenType = "Bearer", bool cancelPendingRequests = true)` | Atomically switches account scope and token, advances `SessionEpoch`, and cancels pending requests + clears image cache by default. |
| `HttpKit.SetAuthToken(string token, string tokenType = "Bearer")` | Updates token within the same account without cancelling pending requests. |
| `HttpKit.TryRefreshAuthToken(string expectedScope, string newToken, string tokenType = "Bearer")` | Atomically refreshes token only if the active scope still equals `expectedScope`. Required for 401 refresh flows to prevent cross-account token leakage. |
| `HttpKit.SetRequestScope(string scope, bool cancelPendingRequests = true)` | Switches account scope for cookie or tokenless auth. |
| `HttpKit.ClearAuthToken()` | Clears the token only (does not change scope). |
| `HttpKit.Logout(bool cancelPendingRequests = true)` | Atomic sign-out: clears scope & token, forces `SessionEpoch` increment, cancels in-flight requests, and clears `HttpImageDownload` cache. |

### Minimal Runnable Example

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using StellarFramework;

public sealed class AuthRefreshInterceptor : IHttpInterceptor
{
    public UniTask OnBeforeSendAsync(HttpRequestContext context, CancellationToken ct)
    {
        context.Config.headers["X-Client-Ver"] = "2.1.1";
        return UniTask.CompletedTask;
    }

    public async UniTask<HttpResponse> OnAfterReceiveAsync(
        HttpRequestContext context, HttpResponse response, CancellationToken ct)
    {
        if (response.responseCode != 401 || context.ReplayCount > 0)
            return response;

        HttpResponse refreshResp = await HttpKit.SendAsync(
            "POST",
            "auth/refresh",
            body: "{\"refreshToken\":\"...\"}",
            config: new RequestConfig
            {
                autoInjectToken = false,
                skipInterceptors = true,
                retryPolicy = HttpRetryPolicy.None,
                cancellationToken = ct
            });

        if (!refreshResp.TryDeserialize(out RefreshDto dto) || !HttpKit.IsValidAuthToken(dto.AccessToken))
            return response;

        if (!HttpKit.TryRefreshAuthToken(context.RequestScope, dto.AccessToken))
            return response;

        return await context.ResendAsync(ct);
    }

    private sealed class RefreshDto { public string AccessToken; }
}

public sealed class AccountApi
{
    public void InitNetwork()
    {
        HttpKit.SetBaseUrl("https://api.example.com/v1");
        HttpKit.SetDefaultRetryPolicy(HttpRetryPolicy.CreateDefault(maxRetries: 2, initialDelaySeconds: 0.5f));
        HttpKit.AddInterceptor(new AuthRefreshInterceptor());
    }

    public async UniTask<UserDto> LoginAndFetchProfileAsync(string userId, string token)
    {
        HttpKit.SetAuthContext($"account:{userId}", token);

        var (profile, resp) = await HttpKit.GetJsonAsync<UserDto>("user/profile");
        if (!resp.isSuccess)
        {
            LogKit.LogWarning($"Fetch profile failed: {resp.errorKind} ({resp.responseCode})");
            return null;
        }
        return profile;
    }

    public async UniTask<bool> ClaimDailyRewardAsync(CancellationToken ct)
    {
        HttpResponse resp = await HttpKit.SendAsync(
            "POST",
            "reward/claim",
            body: "{}",
            config: new RequestConfig
            {
                preventDuplicate = true,
                retryPolicy = HttpRetryPolicy.None,
                cancellationToken = ct
            });
        return resp.isSuccess;
    }

    public void OnLogout() => HttpKit.Logout(cancelPendingRequests: true);

    public sealed class UserDto { public string Id; public string Name; }
}
```

### Security & Common Pitfalls

- **Enforce HTTPS/TLS**: Always use `https://` for production endpoints. Never ship a custom `CertificateHandler` that unconditionally returns `true`.
- **Never log credentials**: Do not log `Authorization` headers or `HttpKit.GetAuthToken()`. `HttpKit` hashes header values with SHA-256 internally for dedup keys so raw tokens stay out of diagnostics.
- **Validate restored/external tokens**: Check tokens with `HttpKit.IsValidAuthToken` before applying them to reject whitespace or CR/LF header injection.
- **Disable retries on non-idempotent writes**: When a global `HttpRetryPolicy` is active, pass `retryPolicy = HttpRetryPolicy.None` on purchase/consume/order POSTs unless the backend enforces idempotency keys.
- **Use `SetAuthContext` / `Logout` on account switches**: `ClearAuthToken()` neither increments `SessionEpoch` nor cancels in-flight requests.
- **Do not destroy cached images manually**: `Texture2D` / `Sprite` instances returned by `HttpImageDownload` belong to its internal LRU cache (default 128 entries, configurable via `MaxTextureCacheCount` / `MaxSpriteCacheCount`). Evict via `HttpImageDownload.ClearCache(...)` instead of `Object.Destroy`.
