using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace TDebug
{
    /// <summary>TDebug 对外静态日志 API。</summary>
    public static class TDebug
    {
        /// <summary>是否创建日志。</summary>
        public static bool Enabled { get; set; } = true;
        /// <summary>是否允许转发到 Unity Console。</summary>
        public static bool ForwardToUnity { get; set; } = true;
        /// <summary>转发最低级别。</summary>
        public static int ForwardMinLevel { get; set; }
        /// <summary>历史记录最低级别。</summary>
        public static int CaptureMinLevel { get; set; }
        /// <summary>默认日志级别。</summary>
        public static int DefaultLevel { get; set; }
        /// <summary>默认日志标签。</summary>
        public static string DefaultTag { get; set; } = string.Empty;
        /// <summary>收到稳定快照事件。</summary>
        public static event Action<LoggerSnapshot> LogReceived;
        /// <summary>Pending 队列丢弃数量。</summary>
        public static int DroppedLogCount { get; internal set; }
        /// <summary>运行时核心。</summary>
        private static TDebugRuntime _runtime;

        /// <summary>创建普通日志。</summary>
        public static Logger Log(object message, UnityEngine.Object context = null, [CallerFilePath] string filePath = null, [CallerLineNumber] int lineNumber = 0, [CallerMemberName] string memberName = null)
        { return Create(message?.ToString() ?? "null", LogType.Log, context, filePath, lineNumber, memberName); }
        /// <summary>创建警告日志。</summary>
        public static Logger LogWarning(object message, UnityEngine.Object context = null, [CallerFilePath] string filePath = null, [CallerLineNumber] int lineNumber = 0, [CallerMemberName] string memberName = null)
        { return Create(message?.ToString() ?? "null", LogType.Warning, context, filePath, lineNumber, memberName); }
        /// <summary>创建错误日志。</summary>
        public static Logger LogError(object message, UnityEngine.Object context = null, [CallerFilePath] string filePath = null, [CallerLineNumber] int lineNumber = 0, [CallerMemberName] string memberName = null)
        { return Create(message?.ToString() ?? "null", LogType.Error, context, filePath, lineNumber, memberName); }
        /// <summary>创建异常日志。</summary>
        public static Logger LogException(
            Exception exception,
            UnityEngine.Object context = null,
            [CallerFilePath] string filePath = null,
            [CallerLineNumber] int lineNumber = 0,
            [CallerMemberName] string memberName = null)
        {
            var source = new LoggerSourceInfo(string.Empty, string.Empty, memberName, filePath, lineNumber);
            return Create(exception?.ToString() ?? "null", LogType.Exception, context, source, exception);
        }
        /// <summary>创建单参数格式化日志。</summary>
        public static Logger LogFormat(string format, object arg0, UnityEngine.Object context = null, [CallerFilePath] string filePath = null, [CallerLineNumber] int lineNumber = 0, [CallerMemberName] string memberName = null)
        { return Log(string.Format(format, arg0), context, filePath, lineNumber, memberName); }
        /// <summary>使用显式来源创建普通日志。</summary>
        public static Logger Log(object message, LoggerSourceInfo source, UnityEngine.Object context = null)
        { return Create(message?.ToString() ?? "null", LogType.Log, context, source); }

        /// <summary>创建并加入 Pending 队列。</summary>
        private static Logger Create(string message, LogType type, UnityEngine.Object context, string filePath, int lineNumber, string memberName)
        { return Create(message, type, context, new LoggerSourceInfo(string.Empty, string.Empty, memberName, filePath, lineNumber)); }

        /// <summary>使用来源信息创建并入队。</summary>
        private static Logger Create(
            string message,
            LogType type,
            UnityEngine.Object context,
            LoggerSourceInfo source,
            Exception exception = null)
        {
            EnsureRuntime();
            if (!Enabled)
                return _runtime.CreateDiscardedLogger();

            Logger logger = _runtime.RentLogger(message, type, source);
            logger.SetContext(context);
            logger.Exception = exception;
            if (!_runtime.Enqueue(logger))
            {
                _runtime.ReturnLogger(logger);
                return _runtime.CreateDiscardedLogger();
            }

            return logger;
        }

        /// <summary>确保运行时已初始化。</summary>
        private static void EnsureRuntime()
        { if (_runtime == null) { _runtime = new TDebugRuntime(); TDebugPlayerLoop.Install(); } }
        /// <summary>PlayerLoop 调用 Flush。</summary>
        internal static void FlushRuntime() { _runtime?.Flush(); }
        /// <summary>发布稳定快照。</summary>
        internal static void RaiseLogReceived(LoggerSnapshot snapshot) { LogReceived?.Invoke(snapshot); }
        /// <summary>重置播放会话状态。</summary>
        internal static void ResetRuntime()
        {
            _runtime = null;
            DroppedLogCount = 0;
            HistoryGeneration = $"{Guid.NewGuid():N}";
        }

        /// <summary>清空或重建时更新的历史标识，首次创建运行时前也可定位起点。</summary>
        public static string HistoryGeneration { get; private set; } = $"{Guid.NewGuid():N}";
        /// <summary>本代累计写入数，不含未达到采集级别的日志。</summary>
        public static long HistoryWritten => _runtime?.HistoryWritten ?? 0;
        /// <summary>读取历史数量。</summary>
        /// <summary>当前历史快照数量。</summary>
        public static int HistoryCount => _runtime?.HistoryCount ?? 0;
        /// <summary>读取历史快照。</summary>
        public static LoggerSnapshot GetHistory(int index) { return _runtime != null ? _runtime.GetHistory(index) : default; }
        /// <summary>历史缓存容量。</summary>
        public static int HistoryCapacity => _runtime?.HistoryCapacity ?? 0;
        /// <summary>当前等待 Flush 的日志数量。</summary>
        public static int PendingCount => _runtime?.PendingCount ?? 0;
        /// <summary>清空运行时历史缓存。</summary>
        public static void ClearHistory()
        {
            _runtime?.ClearHistory();
            HistoryGeneration = $"{Guid.NewGuid():N}";
        }
        /// <summary>立即提交待处理日志，供编辑器工具和测试调用。</summary>
        public static void FlushNow() { _runtime?.Flush(); }
    }
}
