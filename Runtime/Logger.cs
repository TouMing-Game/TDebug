using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TDebug
{
    /// <summary>一条待提交日志的池化对象。</summary>
    public sealed class Logger
    {
        /// <summary>日志正文。</summary>
        public string Message { get; internal set; }
        /// <summary>Unity 日志类型。</summary>
        public LogType LogType { get; internal set; }
        /// <summary>提交前暂存的原始异常，用于向 Unity Console 转发。</summary>
        internal Exception Exception { get; set; }
        /// <summary>业务日志级别。</summary>
        public int Level { get; private set; }
        /// <summary>日志标签。</summary>
        public string Tag { get; private set; }
        /// <summary>Unity 上下文对象。</summary>
        public Object Context { get; private set; }
        /// <summary>是否转发到 Unity Console。</summary>
        public bool ForwardToUnity { get; private set; }
        /// <summary>生成帧号。</summary>
        public int CreatedFrame { get; internal set; }
        /// <summary>生成时间。</summary>
        public double CreatedTime { get; internal set; }
        /// <summary>来源信息。</summary>
        public LoggerSourceInfo Source { get; private set; }
        /// <summary>是否已提交。</summary>
        internal bool IsCommitted { get; private set; }
        /// <summary>空对象标记。</summary>
        private readonly bool _isNull;
        /// <summary>空闲链表节点。</summary>
        internal Logger NextFree;
        /// <summary>待释放链表节点。</summary>
        internal Logger NextDispose;

        /// <summary>创建池化日志对象。</summary>
        internal Logger() { }

        /// <summary>创建共享空日志对象。</summary>
        internal Logger(bool isNull)
        {
            _isNull = isNull;
            Message = string.Empty;
            LogType = LogType.Log;
        }

        /// <summary>设置日志级别。</summary>
        public Logger SetLevel(int level) { if (_isNull || IsCommitted) return this; Level = level; return this; }
        /// <summary>设置日志标签。</summary>
        public Logger SetTag(string tag) { if (_isNull || IsCommitted) return this; Tag = tag ?? string.Empty; return this; }
        /// <summary>设置上下文对象。</summary>
        public Logger SetContext(Object context) { if (_isNull || IsCommitted) return this; Context = context; return this; }
        /// <summary>设置是否转发。</summary>
        public Logger SetForwardToUnity(bool enabled) { if (_isNull || IsCommitted) return this; ForwardToUnity = enabled; return this; }
        /// <summary>设置代码块名称。</summary>
        public Logger SetBlock(string blockId) { if (_isNull || IsCommitted) return this; Source = new LoggerSourceInfo(Source.NamespaceName, Source.TypeName, Source.MethodName, Source.FilePath, Source.LineNumber, blockId); return this; }
        /// <summary>设置完整来源信息。</summary>
        public Logger SetSource(LoggerSourceInfo source) { if (_isNull || IsCommitted) return this; Source = source; return this; }
        /// <summary>标记提交。</summary>
        internal void MarkCommitted() { IsCommitted = true; }

        /// <summary>初始化借出的对象。</summary>
        internal void Initialize(string message, LogType logType, LoggerSourceInfo source, int frame, double time, bool forward, int level, string tag)
        {
            Message = message ?? "null"; LogType = logType; Source = source; CreatedFrame = frame; CreatedTime = time;
            ForwardToUnity = forward; Level = level; Tag = tag ?? string.Empty; Context = null; IsCommitted = false; NextFree = null; NextDispose = null;
        }

        /// <summary>清理归还对象。</summary>
        internal void Reset()
        {
            Exception = null;
            Message = null; LogType = LogType.Log; Level = 0; Tag = null; Context = null; ForwardToUnity = true;
            CreatedFrame = 0; CreatedTime = 0d; Source = default; IsCommitted = false; NextFree = null; NextDispose = null;
        }
    }
}
