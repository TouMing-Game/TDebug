namespace TDebug
{
    /// <summary>固定容量 Logger 环形队列。</summary>
    internal sealed class PendingLoggerQueue
    {
        /// <summary>环形存储数组。</summary>
        private readonly Logger[] _items;
        /// <summary>溢出策略。</summary>
        private readonly PendingOverflowMode _overflowMode;
        /// <summary>读取位置。</summary>
        private int _head;
        /// <summary>写入位置。</summary>
        private int _tail;
        /// <summary>元素数量。</summary>
        private int _count;

        /// <summary>创建固定容量队列。</summary>
        internal PendingLoggerQueue(int capacity, PendingOverflowMode overflowMode)
        {
            _items = new Logger[System.Math.Max(1, capacity)]; _overflowMode = overflowMode;
        }

        /// <summary>当前队列元素数量。</summary>
        internal int Count => _count;

        /// <summary>入队并返回被丢弃对象。</summary>
        internal bool Enqueue(Logger logger, out Logger droppedLogger)
        {
            droppedLogger = null;
            if (_count < _items.Length)
            {
                _items[_tail] = logger; _tail = (_tail + 1) % _items.Length; _count++; return true;
            }
            if (_overflowMode == PendingOverflowMode.DropNewest) return false;
            droppedLogger = _items[_head]; _items[_head] = logger; _head = (_head + 1) % _items.Length; _tail = (_tail + 1) % _items.Length; return true;
        }

        /// <summary>取出最早日志。</summary>
        internal bool TryDequeue(out Logger logger)
        {
            if (_count == 0) { logger = null; return false; }
            logger = _items[_head]; _items[_head] = null; _head = (_head + 1) % _items.Length; _count--; return true;
        }
    }
}
