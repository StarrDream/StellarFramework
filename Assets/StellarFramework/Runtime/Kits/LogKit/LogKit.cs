using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace StellarFramework
{
    /// <summary>
    /// 框架统一日志门面。
    /// 支持自定义 <see cref="ILogger"/>、按模块 Channel 分级过滤与真机滚动文件落盘（<see cref="RollingFileLogSink"/>）。
    /// </summary>
    /// <remarks>
    /// 普通 Log/Warning 受 ENABLE_LOG 条件编译控制；<see cref="LogChannel"/> 与 <see cref="LogError"/> 受运行时 <see cref="MinimumLevel"/> / Channel 级别控制，
    /// 便于真机按模块动态开启诊断并落盘。
    /// </remarks>
    public static class LogKit
    {
        private static readonly object _sinkLock = new object();
        private static readonly List<ILogSink> _sinks = new List<ILogSink>();
        private static readonly Dictionary<string, LogLevel> _channelLevels =
            new Dictionary<string, LogLevel>(StringComparer.OrdinalIgnoreCase);

        private static ILogger _logger = new UnityLogger();
        private static RollingFileLogSink _defaultFileSink;
        private static bool _logErrorEnabled = true;
        private static LogLevel _minimumLevel = LogLevel.Verbose;

        /// <summary>全局最低日志输出级别（默认 <see cref="LogLevel.Verbose"/>）。</summary>
        public static LogLevel MinimumLevel
        {
            get => _minimumLevel;
            set => _minimumLevel = value;
        }

        /// <summary>
        /// 错误日志总开关。
        /// LogError 不随 ENABLE_LOG 宏裁剪（框架内部大量用于"非致命错误返回路径"），
        /// 需要关闭时（如正式发布包）显式置为 false。
        /// </summary>
        public static bool LogErrorEnabled
        {
            get => _logErrorEnabled;
            set => _logErrorEnabled = value;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void InitRuntimeState()
        {
            Application.quitting -= OnApplicationQuitting;
            Application.quitting += OnApplicationQuitting;
        }

        private static void OnApplicationQuitting()
        {
            DisableFileLogging();
        }

        /// <summary>
        /// 注入自定义日志处理器。传入 null 时保持当前 Logger 不变。
        /// </summary>
        public static void SetLogger(ILogger logger)
        {
            if (logger == null)
            {
                return;
            }

            _logger = logger;
        }

        /// <summary>为指定模块 Channel 设置独立最低输出级别（优先于全局 <see cref="MinimumLevel"/>）。</summary>
        public static void SetChannelLevel(string channel, LogLevel minLevel)
        {
            if (string.IsNullOrWhiteSpace(channel)) return;
            lock (_sinkLock)
            {
                _channelLevels[channel.Trim()] = minLevel;
            }
        }

        /// <summary>清除全部模块 Channel 独立级别配置。</summary>
        public static void ClearChannelLevels()
        {
            lock (_sinkLock)
            {
                _channelLevels.Clear();
            }
        }

        /// <summary>判断指定 Channel 在给定级别下是否允许输出。</summary>
        public static bool IsEnabled(string channel, LogLevel level)
        {
            if (level == LogLevel.None) return false;
            lock (_sinkLock)
            {
                if (!string.IsNullOrWhiteSpace(channel) &&
                    _channelLevels.TryGetValue(channel.Trim(), out LogLevel channelMin))
                {
                    return level >= channelMin;
                }
            }

            return level >= _minimumLevel;
        }

        /// <summary>注册附加日志输出槽（如文件落盘或远端收集器）。</summary>
        public static void AddSink(ILogSink sink)
        {
            if (sink == null) return;
            lock (_sinkLock)
            {
                if (!_sinks.Contains(sink))
                {
                    _sinks.Add(sink);
                }
            }
        }

        /// <summary>移除指定日志输出槽（不自动 Dispose，调用方按所有权决定）。</summary>
        public static void RemoveSink(ILogSink sink)
        {
            if (sink == null) return;
            lock (_sinkLock)
            {
                _sinks.Remove(sink);
            }
        }

        /// <summary>移除全部附加日志输出槽。</summary>
        public static void ClearSinks()
        {
            lock (_sinkLock)
            {
                _sinks.Clear();
            }
        }

        /// <summary>
        /// 一键启用真机滚动文件日志落盘（默认目录 <c>Application.persistentDataPath/Logs</c>）。
        /// </summary>
        public static RollingFileLogSink EnableFileLogging(
            string directory = null,
            string baseFileName = "stellar-runtime.log",
            long maxFileBytes = 2 * 1024 * 1024,
            int maxRetainedFiles = 5,
            bool autoFlushAll = false)
        {
            DisableFileLogging();
            string targetDir = string.IsNullOrWhiteSpace(directory)
                ? Path.Combine(Application.persistentDataPath, "Logs")
                : directory;
            var sink = new RollingFileLogSink(targetDir, baseFileName, maxFileBytes, maxRetainedFiles, autoFlushAll);
            lock (_sinkLock)
            {
                _defaultFileSink = sink;
                _sinks.Add(sink);
            }

            return sink;
        }

        /// <summary>关闭并释放由 <see cref="EnableFileLogging"/> 启动的默认文件日志槽。</summary>
        public static void DisableFileLogging()
        {
            RollingFileLogSink toDispose;
            lock (_sinkLock)
            {
                toDispose = _defaultFileSink;
                _defaultFileSink = null;
                if (toDispose != null)
                {
                    _sinks.Remove(toDispose);
                }
            }

            toDispose?.Dispose();
        }

        /// <summary>
        /// 输出带模块 Channel 与运行期分级过滤的结构化日志（不受 ENABLE_LOG 宏限制，由 <see cref="MinimumLevel"/> 与 Channel 级别控制）。
        /// </summary>
        public static void LogChannel(LogLevel level, string channel, object msg)
        {
            if (!IsEnabled(channel, level))
            {
                return;
            }

            if (level == LogLevel.Error && !_logErrorEnabled)
            {
                return;
            }

            string channelName = string.IsNullOrWhiteSpace(channel) ? "Default" : channel.Trim();
            string text = msg?.ToString() ?? string.Empty;
            string formatted = $"[{channelName}] {text}";

            switch (level)
            {
                case LogLevel.Verbose:
                case LogLevel.Info:
                    _logger.Log(formatted);
                    break;
                case LogLevel.Warning:
                    _logger.LogWarning(formatted);
                    break;
                case LogLevel.Error:
                    _logger.LogError(formatted);
                    break;
            }

            DispatchSinks(level, channelName, text, null);
        }

        /// <summary>
        /// 输出普通日志。未定义 ENABLE_LOG 时该调用会被编译器移除。
        /// </summary>
        [Conditional("ENABLE_LOG")]
        public static void Log(object msg)
        {
            if (!IsEnabled(null, LogLevel.Info)) return;
            string text = msg?.ToString();
            _logger.Log(text);
            DispatchSinks(LogLevel.Info, null, text, null);
        }

        /// <summary>
        /// 输出带调用对象类型前缀的普通日志。
        /// </summary>
        [Conditional("ENABLE_LOG")]
        public static void Log(object script, object msg)
        {
            string channel = script == null ? "NullScript" : script.GetType().Name;
            if (!IsEnabled(channel, LogLevel.Info)) return;
            string text = msg?.ToString();
            _logger.Log($"[{channel}] {text}");
            DispatchSinks(LogLevel.Info, channel, text, null);
        }

        /// <summary>
        /// 输出警告日志。未定义 ENABLE_LOG 时该调用会被编译器移除。
        /// </summary>
        [Conditional("ENABLE_LOG")]
        public static void LogWarning(object msg)
        {
            if (!IsEnabled(null, LogLevel.Warning)) return;
            string text = msg?.ToString();
            _logger.LogWarning(text);
            DispatchSinks(LogLevel.Warning, null, text, null);
        }

        /// <summary>
        /// 输出带调用对象类型前缀的警告日志。
        /// </summary>
        [Conditional("ENABLE_LOG")]
        public static void LogWarning(object script, object msg)
        {
            string channel = script == null ? "NullScript" : script.GetType().Name;
            if (!IsEnabled(channel, LogLevel.Warning)) return;
            string text = msg?.ToString();
            _logger.LogWarning($"[{channel}] {text}");
            DispatchSinks(LogLevel.Warning, channel, text, null);
        }

        /// <summary>
        /// 输出错误日志。
        /// </summary>
        /// <remarks>
        /// 本方法只负责记录，不会自动抛异常或中断流程。
        /// 若错误意味着当前操作不可继续，调用方仍应显式 return/throw。
        /// </remarks>
        public static void LogError(object msg)
        {
            if (!_logErrorEnabled || !IsEnabled(null, LogLevel.Error))
            {
                return;
            }

            string text = msg?.ToString();
            _logger.LogError(text);
            DispatchSinks(LogLevel.Error, null, text, null);
        }

        /// <summary>
        /// 输出带调用对象类型前缀的错误日志。
        /// </summary>
        public static void LogError(object script, object msg)
        {
            string channel = script == null ? "NullScript" : script.GetType().Name;
            if (!_logErrorEnabled || !IsEnabled(channel, LogLevel.Error))
            {
                return;
            }

            string text = msg?.ToString();
            _logger.LogError($"[{channel}] {text}");
            DispatchSinks(LogLevel.Error, channel, text, null);
        }

        /// <summary>
        /// 记录异常及其堆栈。
        /// </summary>
        public static void LogException(Exception e)
        {
            _logger.LogException(e);
            DispatchSinks(LogLevel.Error, "Exception", e?.Message ?? string.Empty, e);
        }

        private static void DispatchSinks(LogLevel level, string channel, string message, Exception exception)
        {
            ILogSink[] snapshot;
            lock (_sinkLock)
            {
                if (_sinks.Count == 0)
                {
                    return;
                }

                snapshot = _sinks.ToArray();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                try
                {
                    snapshot[i]?.Write(level, channel, message, exception);
                }
                catch (Exception)
                {
                    // 禁止单个日志输出槽异常反向击穿业务主流程。
                }
            }
        }

        #region 断言层 (Assertions)

        /// <summary>
        /// 状态断言
        /// 注意：这是开发期诊断工具，不应被当作 Release 环境下的真实阻断机制。
        /// 运行时真正的安全阻断，请显式使用 if + LogError + return。
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Assert(bool condition, string errorMsg)
        {
            if (condition)
            {
                return;
            }

            _logger.LogError($"[Assert Failed] {errorMsg}");
#if UNITY_EDITOR
            throw new InvalidOperationException($"[Assert Failed] {errorMsg}");
#endif
        }

        /// <summary>
        /// 断言对象不为 null。
        /// 仅 Editor / Development Build 生效，Release 中该调用会被条件编译移除。
        /// </summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void AssertNotNull(object obj, string errorMsg)
        {
            Assert(obj != null, errorMsg);
        }

        #endregion

        #region 轻量辅助工具

        /// <summary>
        /// 执行运行时校验并返回结果。
        /// 失败时始终记录 LogError；开发构建额外触发 Assert。
        /// </summary>
        public static bool AssertAndLog(bool condition, string errorMsg)
        {
            if (condition)
            {
                return true;
            }

            LogError(errorMsg);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Assert(false, errorMsg);
#endif
            return false;
        }

        /// <summary>
        /// 记录错误并返回 false，用于简化 Try/Validate 风格的错误分支。
        /// </summary>
        public static bool ErrorAndReturnFalse(string errorMsg)
        {
            LogError(errorMsg);
            return false;
        }

        #endregion
    }
}
