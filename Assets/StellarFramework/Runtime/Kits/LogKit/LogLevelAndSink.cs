using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StellarFramework
{
    /// <summary>
    /// 日志级别，用于全局或按模块 Channel 进行运行时过滤。
    /// </summary>
    public enum LogLevel
    {
        Verbose = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        None = 4
    }

    /// <summary>
    /// 可插拔日志输出槽接口（如真机文件落盘、远端上报、内存环形缓冲）。
    /// </summary>
    public interface ILogSink : IDisposable
    {
        /// <summary>写入一条已通过级别过滤的日志。</summary>
        void Write(LogLevel level, string channel, string message, Exception exception);
    }

    /// <summary>
    /// 线程安全的滚动文件日志槽，适用于真机排错与崩溃前日志留存。
    /// </summary>
    /// <remarks>
    /// 单文件达到 <see cref="MaxFileBytes"/> 时自动按 <c>.1</c>、<c>.2</c> 滚动，超出 <see cref="MaxRetainedFiles"/> 的旧文件自动删除。
    /// Warning/Error/Exception 默认立即 Flush 到磁盘，降低崩溃丢最后几条日志的概率。
    /// </remarks>
    public sealed class RollingFileLogSink : ILogSink
    {
        private readonly object _sync = new object();
        private readonly string _directory;
        private readonly string _baseFileName;
        private readonly long _maxFileBytes;
        private readonly int _maxRetainedFiles;
        private readonly bool _autoFlushAll;
        private StreamWriter _writer;
        private long _currentBytes;
        private bool _disposed;

        /// <summary>当前正在写入的主日志文件路径。</summary>
        public string CurrentFilePath { get; }

        /// <summary>单个日志文件字节上限。</summary>
        public long MaxFileBytes => _maxFileBytes;

        /// <summary>最多保留的历史滚动文件数量（含当前主文件）。</summary>
        public int MaxRetainedFiles => _maxRetainedFiles;

        public RollingFileLogSink(
            string directory,
            string baseFileName = "stellar-runtime.log",
            long maxFileBytes = 2 * 1024 * 1024,
            int maxRetainedFiles = 5,
            bool autoFlushAll = false)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Log directory cannot be empty.", nameof(directory));
            }

            _directory = directory;
            _baseFileName = string.IsNullOrWhiteSpace(baseFileName) ? "stellar-runtime.log" : baseFileName.Trim();
            _maxFileBytes = Math.Max(1024, maxFileBytes);
            _maxRetainedFiles = Math.Max(1, maxRetainedFiles);
            _autoFlushAll = autoFlushAll;

            Directory.CreateDirectory(_directory);
            CurrentFilePath = Path.Combine(_directory, _baseFileName);
            OpenWriter();
        }

        /// <inheritdoc />
        public void Write(LogLevel level, string channel, string message, Exception exception)
        {
            lock (_sync)
            {
                if (_disposed || _writer == null)
                {
                    return;
                }

                string timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff");
                string levelTag = level.ToString().ToUpperInvariant();
                string channelTag = string.IsNullOrEmpty(channel) ? "Default" : channel;
                string line = exception == null
                    ? $"[{timestamp}] [{levelTag}] [{channelTag}] {message}"
                    : $"[{timestamp}] [{levelTag}] [{channelTag}] {message}{Environment.NewLine}{exception}";

                long estimatedBytes = Encoding.UTF8.GetByteCount(line) + 2;
                if (_currentBytes > 0 && _currentBytes + estimatedBytes > _maxFileBytes)
                {
                    RotateFiles();
                }

                _writer.WriteLine(line);
                _currentBytes += estimatedBytes;

                if (_autoFlushAll || level >= LogLevel.Warning || exception != null)
                {
                    _writer.Flush();
                }
            }
        }

        /// <summary>立即将缓冲区刷盘。</summary>
        public void Flush()
        {
            lock (_sync)
            {
                if (!_disposed)
                {
                    _writer?.Flush();
                }
            }
        }

        /// <summary>安全读取正在写入中的日志文件内容（使用 FileShare.ReadWrite，避免 Windows 共享冲突）。</summary>
        public string ReadLogFile(string path = null)
        {
            string target = string.IsNullOrWhiteSpace(path) ? CurrentFilePath : path;
            lock (_sync)
            {
                if (!_disposed)
                {
                    _writer?.Flush();
                }

                if (!File.Exists(target))
                {
                    return string.Empty;
                }

                using (var stream = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        /// <summary>返回当前日志目录下属于本槽的全部日志文件（按最新优先排序）。</summary>
        public string[] GetLogFiles()
        {
            lock (_sync)
            {
                var files = new List<string>();
                if (File.Exists(CurrentFilePath))
                {
                    files.Add(CurrentFilePath);
                }

                for (int i = 1; i < _maxRetainedFiles; i++)
                {
                    string rotated = GetRotatedPath(i);
                    if (File.Exists(rotated))
                    {
                        files.Add(rotated);
                    }
                }

                return files.ToArray();
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                CloseWriter();
            }
        }

        private void OpenWriter()
        {
            var stream = new FileStream(CurrentFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            _currentBytes = stream.Length;
            _writer = new StreamWriter(stream, new UTF8Encoding(false));
        }

        private void CloseWriter()
        {
            if (_writer == null) return;
            try
            {
                _writer.Flush();
                _writer.Dispose();
            }
            finally
            {
                _writer = null;
            }
        }

        private void RotateFiles()
        {
            CloseWriter();

            int maxBackupIndex = _maxRetainedFiles - 1;
            if (maxBackupIndex <= 0)
            {
                if (File.Exists(CurrentFilePath))
                {
                    File.Delete(CurrentFilePath);
                }
            }
            else
            {
                string oldest = GetRotatedPath(maxBackupIndex);
                if (File.Exists(oldest))
                {
                    File.Delete(oldest);
                }

                for (int i = maxBackupIndex - 1; i >= 1; i--)
                {
                    string src = GetRotatedPath(i);
                    string dst = GetRotatedPath(i + 1);
                    if (File.Exists(src))
                    {
                        File.Move(src, dst);
                    }
                }

                if (File.Exists(CurrentFilePath))
                {
                    File.Move(CurrentFilePath, GetRotatedPath(1));
                }
            }

            OpenWriter();
        }

        private string GetRotatedPath(int index)
        {
            return $"{CurrentFilePath}.{index}";
        }
    }
}
