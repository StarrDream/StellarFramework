using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StellarFramework.Editor
{
    public sealed class StellarMcpCallRecord
    {
        public string Timestamp;
        public string Method;
        public string ToolName;
        public bool Success;
        public long ElapsedMs;
        public string Summary;
    }

    /// <summary>
    /// StellarFramework 专属本地 MCP 服务（Streamable HTTP JSON-RPC 2.0 + /health）。
    /// 后台 HttpListener 收包 + 主线程 EditorApplication.update 安全调度，Domain Reload 自动优雅释放与恢复。
    /// </summary>
    [InitializeOnLoad]
    public static class StellarMcpServer
    {
        public const string ProtocolVersion = "2025-03-26";
        public const string ServerName = "stellarframework-mcp";

        private const string SessionWasRunningKey = "StellarFramework.MCP.WasRunningBeforeReload";
        private const int MaxCallHistory = 25;
        private const int MaxPortProbeAttempts = 10;

        private sealed class PendingRequest
        {
            public HttpListenerContext Context;
            public string Method;
            public string Path;
            public string Body;
        }

        private static HttpListener _listener;
        private static Thread _listenerThread;
        private static volatile bool _running;
        private static int _activePort;
        private static string _sessionId = Guid.NewGuid().ToString("N");
        private static string _lastError = string.Empty;
        private static int _totalProcessed;

        private static readonly ConcurrentQueue<PendingRequest> RequestQueue = new ConcurrentQueue<PendingRequest>();
        private static readonly List<StellarMcpCallRecord> CallHistory = new List<StellarMcpCallRecord>(MaxCallHistory);

        public static event Action OnStateChanged;

        public static bool IsRunning => _running;
        public static int ActivePort => _activePort;
        public static string BaseUrl => _running ? $"http://127.0.0.1:{_activePort}/" : string.Empty;
        public static string McpUrl => _running ? $"http://127.0.0.1:{_activePort}/mcp" : $"http://127.0.0.1:{StellarMcpSettings.PreferredPort}/mcp";
        public static string HealthUrl => _running ? $"http://127.0.0.1:{_activePort}/health" : $"http://127.0.0.1:{StellarMcpSettings.PreferredPort}/health";
        public static string LastError => _lastError ?? string.Empty;
        public static int TotalProcessed => _totalProcessed;
        public static IReadOnlyList<StellarMcpCallRecord> RecentCalls => CallHistory;

        static StellarMcpServer()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting -= OnEditorQuitting;
            EditorApplication.quitting += OnEditorQuitting;

            if (Application.isBatchMode)
            {
                return;
            }

            bool wasRunning = SessionState.GetBool(SessionWasRunningKey, false);
            if (wasRunning || StellarMcpSettings.AutoStart)
            {
                Start(StellarMcpSettings.PreferredPort);
            }
        }

        private static void OnBeforeAssemblyReload()
        {
            SessionState.SetBool(SessionWasRunningKey, _running);
            StopInternal(clearSessionFlag: false);
        }

        private static void OnEditorQuitting()
        {
            SessionState.SetBool(SessionWasRunningKey, false);
            StopInternal(clearSessionFlag: true);
        }

        public static bool Start(int preferredPort = 0)
        {
            if (_running)
            {
                return true;
            }

            int startPort = preferredPort >= StellarMcpSettings.MinPort && preferredPort <= StellarMcpSettings.MaxPort
                ? preferredPort
                : StellarMcpSettings.PreferredPort;

            _lastError = string.Empty;
            int totalSlots = StellarMcpSettings.MaxPort - StellarMcpSettings.MinPort + 1;

            for (int i = 0; i < totalSlots; i++)
            {
                int candidate = StellarMcpSettings.MinPort + ((startPort - StellarMcpSettings.MinPort + i) % totalSlots);
                HttpListener listener = new HttpListener();
                try
                {
                    listener.Prefixes.Add($"http://127.0.0.1:{candidate}/");
                    listener.Prefixes.Add($"http://localhost:{candidate}/");
                    listener.Start();

                    _listener = listener;
                    _activePort = candidate;
                    _sessionId = Guid.NewGuid().ToString("N");
                    _running = true;

                    _listenerThread = new Thread(ListenLoop)
                    {
                        IsBackground = true,
                        Name = "StellarFramework.MCP.HttpListener"
                    };
                    _listenerThread.Start();

                    EditorApplication.update -= PumpMainThreadQueue;
                    EditorApplication.update += PumpMainThreadQueue;
                    SessionState.SetBool(SessionWasRunningKey, true);
                    OnStateChanged?.Invoke();
                    return true;
                }
                catch (Exception ex)
                {
                    _lastError = ex.Message;
                    try { listener.Close(); } catch { /* ignore */ }
                }
            }

            _lastError = ToolsHubLocalization.T(
                "端口 {0}-{1} 均已被占用，Stellar MCP 启动失败。",
                "All ports {0}-{1} are occupied. Failed to start Stellar MCP server.",
                StellarMcpSettings.MinPort,
                StellarMcpSettings.MaxPort);
            Debug.LogError($"[StellarFramework MCP] {_lastError}");
            OnStateChanged?.Invoke();
            return false;
        }

        public static void Stop()
        {
            StopInternal(clearSessionFlag: true);
        }

        public static bool Restart(int newPort = 0)
        {
            StopInternal(clearSessionFlag: false);
            return Start(newPort > 0 ? newPort : StellarMcpSettings.PreferredPort);
        }

        public static void ClearHistory()
        {
            CallHistory.Clear();
            OnStateChanged?.Invoke();
        }

        public static string BuildClientConfigJson(string clientKind = "standard")
        {
            string url = McpUrl;
            switch (clientKind)
            {
                case "antigravity":
                case "cursor":
                case "standard":
                default:
                    return StellarMcpJson.Serialize(new Dictionary<string, object>
                    {
                        {
                            "mcpServers", new Dictionary<string, object>
                            {
                                {
                                    "stellarframework", new Dictionary<string, object>
                                    {
                                        { "url", url }
                                    }
                                }
                            }
                        }
                    }, pretty: true);
                case "claude_cli":
                    return $"claude mcp add --transport http stellarframework {url}";
                case "codex_cli":
                    return $"codex mcp add stellarframework --url {url}";
            }
        }

        private static void StopInternal(bool clearSessionFlag)
        {
            bool wasRunning = _running;
            _running = false;
            EditorApplication.update -= PumpMainThreadQueue;

            if (clearSessionFlag)
            {
                SessionState.SetBool(SessionWasRunningKey, false);
            }

            HttpListener listener = _listener;
            _listener = null;
            if (listener != null)
            {
                try { listener.Stop(); } catch { /* ignore */ }
                try { listener.Close(); } catch { /* ignore */ }
            }

            while (RequestQueue.TryDequeue(out PendingRequest pending))
            {
                try { pending.Context?.Response?.Abort(); } catch { /* ignore */ }
            }

            if (wasRunning)
            {
                OnStateChanged?.Invoke();
            }
        }

        private static void ListenLoop()
        {
            while (_running)
            {
                HttpListener listener = _listener;
                if (listener == null || !listener.IsListening)
                {
                    break;
                }

                try
                {
                    HttpListenerContext ctx = listener.GetContext();
                    string method = ctx.Request.HttpMethod ?? "GET";
                    string path = ctx.Request.Url?.AbsolutePath ?? "/";

                    if (string.Equals(method, "OPTIONS", StringComparison.OrdinalIgnoreCase))
                    {
                        WriteCorsHeaders(ctx.Response);
                        ctx.Response.StatusCode = 204;
                        ctx.Response.Close();
                        continue;
                    }

                    string body = string.Empty;
                    if (ctx.Request.HasEntityBody)
                    {
                        using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8))
                        {
                            body = reader.ReadToEnd();
                        }
                    }

                    RequestQueue.Enqueue(new PendingRequest
                    {
                        Context = ctx,
                        Method = method,
                        Path = path,
                        Body = body
                    });
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _lastError = ex.Message;
                }
            }
        }

        private static void PumpMainThreadQueue()
        {
            int processedThisTick = 0;
            while (processedThisTick < 8 && RequestQueue.TryDequeue(out PendingRequest req))
            {
                processedThisTick++;
                HandleRequestOnMainThread(req);
            }
        }

        private static void HandleRequestOnMainThread(PendingRequest req)
        {
            Stopwatch sw = Stopwatch.StartNew();
            try
            {
                string path = (req.Path ?? "/").TrimEnd('/');
                if (string.IsNullOrEmpty(path)) path = "/";

                if (string.Equals(req.Method, "GET", StringComparison.OrdinalIgnoreCase) &&
                    (path == "/" || string.Equals(path, "/health", StringComparison.OrdinalIgnoreCase)))
                {
                    var health = BuildHealthPayload();
                    WriteJsonResponse(req.Context.Response, 200, StellarMcpJson.Serialize(health, pretty: true));
                    return;
                }

                if (string.Equals(req.Method, "POST", StringComparison.OrdinalIgnoreCase) &&
                    (path == "/" || string.Equals(path, "/mcp", StringComparison.OrdinalIgnoreCase)))
                {
                    HandleMcpJsonRpc(req.Context.Response, req.Body, sw);
                    return;
                }

                WriteJsonResponse(req.Context.Response, 404, StellarMcpJson.Serialize(new Dictionary<string, object>
                {
                    { "error", "Not Found" },
                    { "endpoints", new[] { "GET /health", "POST /mcp" } }
                }));
            }
            catch (Exception ex)
            {
                try
                {
                    WriteJsonResponse(req.Context.Response, 500, StellarMcpJson.Serialize(new Dictionary<string, object>
                    {
                        { "error", ex.Message }
                    }));
                }
                catch
                {
                    // Ignore closed socket errors.
                }
            }
        }

        private static void HandleMcpJsonRpc(HttpListenerResponse response, string body, Stopwatch sw)
        {
            object parsed = StellarMcpJson.Deserialize(body);
            if (!(parsed is Dictionary<string, object> rpc))
            {
                WriteJsonRpcError(response, null, -32700, "Parse error: invalid JSON payload.");
                return;
            }

            rpc.TryGetValue("id", out object id);
            string method = rpc.TryGetValue("method", out object mObj) && mObj != null ? mObj.ToString() : string.Empty;
            Dictionary<string, object> @params = rpc.TryGetValue("params", out object pObj)
                ? pObj as Dictionary<string, object>
                : null;

            _totalProcessed++;

            if (string.Equals(method, "notifications/initialized", StringComparison.Ordinal))
            {
                WriteCorsHeaders(response);
                response.StatusCode = 202;
                response.Close();
                OnStateChanged?.Invoke();
                return;
            }

            if (string.Equals(method, "initialize", StringComparison.Ordinal))
            {
                var result = new Dictionary<string, object>
                {
                    { "protocolVersion", ProtocolVersion },
                    {
                        "capabilities", new Dictionary<string, object>
                        {
                            { "tools", new Dictionary<string, object> { { "listChanged", false } } }
                        }
                    },
                    {
                        "serverInfo", new Dictionary<string, object>
                        {
                            { "name", ServerName },
                            { "version", StellarUpdateService.CurrentVersion }
                        }
                    }
                };
                RecordCall("initialize", string.Empty, true, sw.ElapsedMilliseconds, "Session initialized");
                WriteJsonRpcResult(response, id, result);
                return;
            }

            if (string.Equals(method, "ping", StringComparison.Ordinal))
            {
                WriteJsonRpcResult(response, id, new Dictionary<string, object>());
                return;
            }

            if (string.Equals(method, "tools/list", StringComparison.Ordinal))
            {
                List<StellarMcpToolDescriptor> enabled = StellarMcpTools.GetEnabledTools();
                var toolsPayload = new List<object>(enabled.Count);
                for (int i = 0; i < enabled.Count; i++)
                {
                    StellarMcpToolDescriptor t = enabled[i];
                    toolsPayload.Add(new Dictionary<string, object>
                    {
                        { "name", t.Name },
                        { "description", t.Description },
                        { "inputSchema", t.InputSchema }
                    });
                }

                RecordCall("tools/list", string.Empty, true, sw.ElapsedMilliseconds, $"{toolsPayload.Count} tools");
                WriteJsonRpcResult(response, id, new Dictionary<string, object> { { "tools", toolsPayload } });
                return;
            }

            if (string.Equals(method, "tools/call", StringComparison.Ordinal))
            {
                string toolName = @params != null && @params.TryGetValue("name", out object nObj) && nObj != null
                    ? nObj.ToString()
                    : string.Empty;
                Dictionary<string, object> arguments = @params != null && @params.TryGetValue("arguments", out object aObj)
                    ? aObj as Dictionary<string, object>
                    : new Dictionary<string, object>();

                StellarMcpToolDescriptor tool = StellarMcpTools.FindTool(toolName);
                if (tool == null)
                {
                    RecordCall("tools/call", toolName, false, sw.ElapsedMilliseconds, "Unknown tool");
                    WriteJsonRpcError(response, id, -32602, $"Unknown tool: {toolName}");
                    return;
                }

                if (!StellarMcpTools.CanExecute(tool, out string denial))
                {
                    RecordCall("tools/call", toolName, false, sw.ElapsedMilliseconds, denial);
                    WriteToolCallResult(response, id, new Dictionary<string, object> { { "error", denial } }, isError: true);
                    return;
                }

                try
                {
                    object toolOutput = tool.Handler(arguments ?? new Dictionary<string, object>());
                    Dictionary<string, object> outputDict = toolOutput as Dictionary<string, object>;
                    bool hasError = outputDict != null && outputDict.ContainsKey("error");
                    RecordCall("tools/call", toolName, !hasError, sw.ElapsedMilliseconds, hasError ? outputDict["error"]?.ToString() : "OK");
                    WriteToolCallResult(response, id, toolOutput, isError: hasError);
                }
                catch (Exception ex)
                {
                    RecordCall("tools/call", toolName, false, sw.ElapsedMilliseconds, ex.Message);
                    WriteToolCallResult(response, id, new Dictionary<string, object> { { "error", ex.Message } }, isError: true);
                }

                return;
            }

            RecordCall(method, string.Empty, false, sw.ElapsedMilliseconds, "Method not found");
            WriteJsonRpcError(response, id, -32601, $"Method not found: {method}");
        }

        private static Dictionary<string, object> BuildHealthPayload()
        {
            FrameworkReleaseInfo latest = StellarUpdateService.LatestRelease;
            return new Dictionary<string, object>
            {
                { "status", "ok" },
                { "service", "StellarFramework.MCP" },
                { "protocolVersion", ProtocolVersion },
                { "frameworkVersion", StellarUpdateService.CurrentVersion },
                { "installKind", StellarUpdateService.InstallKind.ToString() },
                { "projectName", Path.GetFileName(StellarFrameworkPathUtility.GetProjectRoot()) },
                { "unityVersion", Application.unityVersion },
                { "port", _activePort },
                { "mcpUrl", McpUrl },
                { "readOnlyMode", StellarMcpSettings.ReadOnlyMode },
                { "enabledTools", StellarMcpTools.GetEnabledTools().Count },
                { "totalTools", StellarMcpTools.GetAllTools().Count },
                { "totalProcessed", _totalProcessed },
                { "isCompiling", EditorApplication.isCompiling },
                { "isPlaying", EditorApplication.isPlaying },
                { "hasUpdate", StellarUpdateService.HasUpdate },
                { "latestVersion", latest?.Version ?? string.Empty }
            };
        }

        private static void WriteToolCallResult(HttpListenerResponse response, object id, object payload, bool isError)
        {
            string text = StellarMcpJson.Serialize(payload, pretty: true);
            var result = new Dictionary<string, object>
            {
                {
                    "content", new List<object>
                    {
                        new Dictionary<string, object>
                        {
                            { "type", "text" },
                            { "text", text }
                        }
                    }
                },
                { "isError", isError }
            };
            WriteJsonRpcResult(response, id, result);
        }

        private static void WriteJsonRpcResult(HttpListenerResponse response, object id, object result)
        {
            var envelope = new Dictionary<string, object>
            {
                { "jsonrpc", "2.0" },
                { "id", id },
                { "result", result }
            };
            WriteJsonResponse(response, 200, StellarMcpJson.Serialize(envelope));
        }

        private static void WriteJsonRpcError(HttpListenerResponse response, object id, int code, string message)
        {
            var envelope = new Dictionary<string, object>
            {
                { "jsonrpc", "2.0" },
                { "id", id },
                {
                    "error", new Dictionary<string, object>
                    {
                        { "code", code },
                        { "message", message }
                    }
                }
            };
            WriteJsonResponse(response, 200, StellarMcpJson.Serialize(envelope));
        }

        private static void WriteJsonResponse(HttpListenerResponse response, int statusCode, string json)
        {
            WriteCorsHeaders(response);
            response.Headers["Mcp-Session-Id"] = _sessionId;
            response.ContentType = "application/json; charset=utf-8";
            response.StatusCode = statusCode;
            byte[] buffer = Encoding.UTF8.GetBytes(json ?? "{}");
            response.ContentLength64 = buffer.Length;
            using (Stream stream = response.OutputStream)
            {
                stream.Write(buffer, 0, buffer.Length);
            }
        }

        private static void WriteCorsHeaders(HttpListenerResponse response)
        {
            response.Headers["Access-Control-Allow-Origin"] = "*";
            response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
            response.Headers["Access-Control-Allow-Headers"] = "Content-Type, Accept, Mcp-Session-Id";
            response.Headers["Access-Control-Expose-Headers"] = "Mcp-Session-Id";
        }

        private static void RecordCall(string method, string toolName, bool success, long elapsedMs, string summary)
        {
            if (CallHistory.Count >= MaxCallHistory)
            {
                CallHistory.RemoveAt(0);
            }

            CallHistory.Add(new StellarMcpCallRecord
            {
                Timestamp = DateTime.Now.ToString("HH:mm:ss"),
                Method = method,
                ToolName = toolName,
                Success = success,
                ElapsedMs = elapsedMs,
                Summary = summary ?? string.Empty
            });
            OnStateChanged?.Invoke();
        }
    }
}
