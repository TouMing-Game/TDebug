namespace TDebug
{
    /// <summary>固定容量日志历史环形缓存。</summary>
    internal sealed class HistoryRingBuffer
    {
        /// <summary>快照数组。</summary>
        private readonly LoggerSnapshot[] _items;
        /// <summary>下次写入位置。</summary>
        private int _writeIndex;
        /// <summary>有效数量。</summary>
        private int _count;
        /// <summary>本代实际写入历史的总数，环形覆盖不重置。</summary>
        internal long Written { get; private set; }

        /// <summary>创建历史缓存。</summary>
        internal HistoryRingBuffer(int capacity) { _items = new LoggerSnapshot[System.Math.Max(1, capacity)]; }
        /// <summary>当前有效数量。</summary>
        internal int Count => _count;
        /// <summary>缓存容量。</summary>
        internal int Capacity => _items.Length;
        /// <summary>加入快照。</summary>
        internal void Add(LoggerSnapshot snapshot)
        {
            _items[_writeIndex] = snapshot;
            _writeIndex = (_writeIndex + 1) % _items.Length;
            Written++;
            if (_count < _items.Length)
                _count++;
        }
        /// <summary>清空缓存。</summary>
        internal void Clear()
        {
            System.Array.Clear(_items, 0, _items.Length);
            _writeIndex = 0;
            _count = 0;
            Written = 0;
        }
        /// <summary>从旧到新读取快照。</summary>
        internal LoggerSnapshot GetOldestToNewest(int index)
        {
            if (index < 0 || index >= _count) throw new System.ArgumentOutOfRangeException(nameof(index));
            int first = _count == _items.Length ? _writeIndex : 0;
            return _items[(first + index) % _items.Length];
        }
    }
}
