using System;
using UnityEngine;

namespace TDebug
{
    /// <summary>管理 Logger 复用和分帧释放。</summary>
    internal sealed class LoggerPool
    {
        /// <summary>最大保留数量。</summary>
        private readonly int _maxRetainedCount;
        /// <summary>每帧释放预算。</summary>
        private readonly int _releaseBudgetPerFrame;
        /// <summary>空闲链表头。</summary>
        private Logger _freeHead;
        /// <summary>待释放链表头。</summary>
        private Logger _disposeHead;
        /// <summary>待释放链表尾。</summary>
        private Logger _disposeTail;
        /// <summary>空闲数量。</summary>
        private int _retainedCount;
        /// <summary>待释放数量。</summary>
        private int _disposeCount;

        /// <summary>创建对象池。</summary>
        internal LoggerPool(int maxRetainedCount, int releaseBudgetPerFrame)
        {
            _maxRetainedCount = Math.Max(1, maxRetainedCount);
            _releaseBudgetPerFrame = Math.Max(1, releaseBudgetPerFrame);
        }

        /// <summary>借出并初始化对象。</summary>
        internal Logger Rent(string message, LogType type, LoggerSourceInfo source, int frame, double time, bool forward, int level, string tag)
        {
            Logger logger = _freeHead;
            if (logger == null) logger = new Logger();
            else { _freeHead = logger.NextFree; logger.NextFree = null; _retainedCount--; }
            logger.Initialize(message, type, source, frame, time, forward, level, tag);
            return logger;
        }

        /// <summary>归还对象并按上限保留。</summary>
        internal void Return(Logger logger)
        {
            if (logger == null) return;
            logger.Reset();
            if (_retainedCount < _maxRetainedCount)
            {
                logger.NextFree = _freeHead; _freeHead = logger; _retainedCount++; return;
            }
            if (_disposeTail == null) _disposeHead = _disposeTail = logger;
            else { _disposeTail.NextDispose = logger; _disposeTail = logger; }
            _disposeCount++;
        }

        /// <summary>按预算断开待释放对象。</summary>
        internal void ReleaseExcessPerFrame()
        {
            int count = Math.Min(_releaseBudgetPerFrame, _disposeCount);
            for (int index = 0; index < count; index++)
            {
                Logger logger = _disposeHead;
                if (logger == null) break;
                _disposeHead = logger.NextDispose; logger.NextDispose = null; _disposeCount--;
                if (_disposeHead == null) _disposeTail = null;
            }
        }
    }
}
