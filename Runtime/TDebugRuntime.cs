using System;
using UnityEngine;

namespace TDebug
{
    /// <summary>运行时核心，拥有队列、对象池和历史缓存。</summary>
    internal sealed class TDebugRuntime
    {
        /// <summary>池化日志对象。</summary>
        private readonly LoggerPool _pool = new LoggerPool(4096, 64);
        /// <summary>待处理日志队列。</summary>
        private readonly PendingLoggerQueue _pending = new PendingLoggerQueue(8192, PendingOverflowMode.DropNewest);
        /// <summary>历史快照缓存。</summary>
        private readonly HistoryRingBuffer _history = new HistoryRingBuffer(5000);
        /// <summary>空日志共享对象。</summary>
        private readonly Logger _discardedLogger = new Logger(true);
        /// <summary>Flush 重入保护。</summary>
        private bool _isFlushing;

        /// <summary>借出日志对象。</summary>
        internal Logger RentLogger(string message, LogType logType, LoggerSourceInfo source)
        {
            return _pool.Rent(message, logType, source, Time.frameCount, Time.realtimeSinceStartupAsDouble,
                TDebug.ForwardToUnity, TDebug.DefaultLevel, TDebug.DefaultTag);
        }

        /// <summary>返回共享空对象。</summary>
        internal Logger CreateDiscardedLogger() { return _discardedLogger; }
        /// <summary>归还日志对象。</summary>
        internal void ReturnLogger(Logger logger) { _pool.Return(logger); }
        /// <summary>加入待处理队列。</summary>
        internal bool Enqueue(Logger logger)
        {
            bool accepted = _pending.Enqueue(logger, out Logger droppedLogger);
            if (droppedLogger != null) _pool.Return(droppedLogger);
            if (!accepted) TDebug.DroppedLogCount++;
            return accepted;
        }

        /// <summary>在 PlayerLoop 尾部批量提交日志。</summary>
        internal void Flush()
        {
            if (_isFlushing) return;
            _isFlushing = true;
            try
            {
                while (_pending.TryDequeue(out Logger logger))
                {
                    logger.MarkCommitted();
                    LoggerSnapshot snapshot = new LoggerSnapshot(logger);
                    if (snapshot.Level >= TDebug.CaptureMinLevel) _history.Add(snapshot);
                    TDebug.RaiseLogReceived(snapshot);
                    if (ShouldForwardToUnity(logger)) ForwardToUnity(logger);
                    _pool.Return(logger);
                }
            }
            finally
            {
                _pool.ReleaseExcessPerFrame();
                _isFlushing = false;
            }
        }

        /// <summary>判断日志是否需要转发。</summary>
        private static bool ShouldForwardToUnity(Logger logger)
        {
            return TDebug.ForwardToUnity && logger.ForwardToUnity && logger.Level >= TDebug.ForwardMinLevel;
        }

        /// <summary>根据日志类型转发到 Unity Console。</summary>
        private static void ForwardToUnity(Logger logger)
        {
            switch (logger.LogType)
            {
                case LogType.Warning: Debug.LogWarning(logger.Message, logger.Context); break;
                case LogType.Error: Debug.LogError(logger.Message, logger.Context); break;
                case LogType.Assert: Debug.LogAssertion(logger.Message, logger.Context); break;
                case LogType.Exception:
                    if (logger.Exception != null)
                    {
                        Debug.LogException(logger.Exception, logger.Context);
                        break;
                    }

                    Debug.LogError(logger.Message, logger.Context);
                    break;
                default: Debug.Log(logger.Message, logger.Context); break;
            }
        }

        /// <summary>读取历史数量。</summary>
        internal int HistoryCount => _history.Count;
        /// <summary>本代已收录的最后一条序号。</summary>
        internal long HistoryWritten => _history.Written;
        /// <summary>历史缓存容量。</summary>
        internal int HistoryCapacity => _history.Capacity;
        /// <summary>当前等待 Flush 的日志数量。</summary>
        internal int PendingCount => _pending.Count;
        /// <summary>清空历史缓存。</summary>
        internal void ClearHistory() { _history.Clear(); }
        /// <summary>按时间顺序读取历史快照。</summary>
        internal LoggerSnapshot GetHistory(int index) { return _history.GetOldestToNewest(index); }
    }
}
