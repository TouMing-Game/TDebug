using UnityEngine;

namespace TDebug
{
    /// <summary>已提交日志的稳定快照。</summary>
    public readonly struct LoggerSnapshot
    {
        /// <summary>日志正文。</summary>
        public readonly string Message;
        /// <summary>日志类型。</summary>
        public readonly LogType LogType;
        /// <summary>日志级别。</summary>
        public readonly int Level;
        /// <summary>日志标签。</summary>
        public readonly string Tag;
        /// <summary>上下文对象。</summary>
        public readonly UnityEngine.Object Context;
        /// <summary>生成帧号。</summary>
        public readonly int Frame;
        /// <summary>生成时间。</summary>
        public readonly double Time;
        /// <summary>来源信息。</summary>
        public readonly LoggerSourceInfo Source;

        /// <summary>从池化对象复制稳定数据。</summary>
        public LoggerSnapshot(Logger logger)
        {
            Message = logger.Message;
            LogType = logger.LogType;
            Level = logger.Level;
            Tag = logger.Tag;
            Context = logger.Context;
            Frame = logger.CreatedFrame;
            Time = logger.CreatedTime;
            Source = logger.Source;
        }

        /// <summary>从结构化字段创建稳定快照，供日志文件导入使用。</summary>
        public LoggerSnapshot(
            string message,
            LogType logType,
            int level,
            string tag,
            UnityEngine.Object context,
            int frame,
            double time,
            LoggerSourceInfo source)
        {
            Message = message ?? string.Empty;
            LogType = logType;
            Level = level;
            Tag = tag ?? string.Empty;
            Context = context;
            Frame = frame;
            Time = time;
            Source = source;
        }
    }
}
