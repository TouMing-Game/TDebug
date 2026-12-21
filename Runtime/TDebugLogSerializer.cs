using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace TDebug
{
    /// <summary>负责 TDebug 结构化日志文件的导入和导出。</summary>
    public static class TDebugLogSerializer
    {
        /// <summary>当前日志文件格式版本。</summary>
        public const int CurrentVersion = 1;

        /// <summary>日志文件的版本头。</summary>
        public const string Header = "# TDebugLog v1";

        /// <summary>将快照序列化为 UTF-8 文本内容。</summary>
        public static string Export(IList<LoggerSnapshot> snapshots)
        {
            if (snapshots == null)
            {
                throw new ArgumentNullException(nameof(snapshots));
            }

            StringBuilder builder = new StringBuilder();
            builder.AppendLine(Header);
            int snapshotCount = snapshots.Count;

            for (int index = 0; index < snapshotCount; index++)
            {
                builder.AppendLine(JsonUtility.ToJson(CreateRecord(snapshots[index])));
            }

            return builder.ToString();
        }

        /// <summary>从版本化 JSON Lines 文本恢复日志快照。</summary>
        public static bool TryImport(
            string content,
            out List<LoggerSnapshot> snapshots,
            out string message)
        {
            snapshots = new List<LoggerSnapshot>();
            message = string.Empty;

            if (string.IsNullOrEmpty(content))
            {
                message = "日志文件为空。";
                return false;
            }

            string normalizedContent = content.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] lines = normalizedContent.Split('\n');
            bool hasHeader = false;
            int invalidLineCount = 0;

            for (int index = 0; index < lines.Length; index++)
            {
                string line = lines[index].Trim();

                if (string.IsNullOrEmpty(line))
                {
                    continue;
                }

                if (string.Equals(line, Header, StringComparison.Ordinal))
                {
                    hasHeader = true;
                    continue;
                }

                if (!TryParseRecord(line, out LoggerSnapshot snapshot))
                {
                    invalidLineCount++;
                    continue;
                }

                snapshots.Add(snapshot);
            }

            if (!hasHeader)
            {
                snapshots.Clear();
                message = $"缺少日志文件版本头 {Header}。";
                return false;
            }

            if (snapshots.Count == 0)
            {
                message = "日志文件中没有可导入的记录。";
                return false;
            }

            if (invalidLineCount > 0)
            {
                message = string.Format(
                    CultureInfo.InvariantCulture,
                    "已导入 {0} 条日志，忽略 {1} 条无效记录。",
                    snapshots.Count,
                    invalidLineCount);
            }
            else
            {
                message = string.Format(
                    CultureInfo.InvariantCulture,
                    "已导入 {0} 条日志。",
                    snapshots.Count);
            }

            return true;
        }

        /// <summary>将快照转换为可序列化记录。</summary>
        private static TDebugLogRecord CreateRecord(LoggerSnapshot snapshot)
        {
            return new TDebugLogRecord
            {
                version = CurrentVersion,
                message = snapshot.Message ?? string.Empty,
                logType = snapshot.LogType.ToString(),
                level = snapshot.Level,
                tag = snapshot.Tag ?? string.Empty,
                frame = snapshot.Frame,
                time = snapshot.Time,
                namespaceName = snapshot.Source.NamespaceName ?? string.Empty,
                typeName = snapshot.Source.TypeName ?? string.Empty,
                methodName = snapshot.Source.MethodName ?? string.Empty,
                filePath = snapshot.Source.FilePath ?? string.Empty,
                lineNumber = snapshot.Source.LineNumber,
                blockId = snapshot.Source.BlockId ?? string.Empty
            };
        }

        /// <summary>解析单行 JSON 记录并创建快照。</summary>
        private static bool TryParseRecord(string line, out LoggerSnapshot snapshot)
        {
            snapshot = default;
            TDebugLogRecord record;

            try
            {
                record = JsonUtility.FromJson<TDebugLogRecord>(line);
            }
            catch (Exception)
            {
                return false;
            }

            if (record == null || record.version != CurrentVersion)
            {
                return false;
            }

            if (!Enum.TryParse(record.logType, true, out LogType logType))
            {
                return false;
            }

            LoggerSourceInfo source = new LoggerSourceInfo(
                record.namespaceName,
                record.typeName,
                record.methodName,
                record.filePath,
                record.lineNumber,
                record.blockId);
            snapshot = new LoggerSnapshot(
                record.message,
                logType,
                record.level,
                record.tag,
                null,
                record.frame,
                record.time,
                source);
            return true;
        }

        /// <summary>日志文件中的一条可序列化记录。</summary>
        [Serializable]
        private sealed class TDebugLogRecord
        {
            /// <summary>记录格式版本。</summary>
            public int version;
            /// <summary>日志消息。</summary>
            public string message;
            /// <summary>Unity 日志类型。</summary>
            public string logType;
            /// <summary>业务日志级别。</summary>
            public int level;
            /// <summary>日志标签。</summary>
            public string tag;
            /// <summary>生成帧号。</summary>
            public int frame;
            /// <summary>生成时间。</summary>
            public double time;
            /// <summary>来源命名空间。</summary>
            public string namespaceName;
            /// <summary>来源类型。</summary>
            public string typeName;
            /// <summary>来源方法。</summary>
            public string methodName;
            /// <summary>来源文件路径。</summary>
            public string filePath;
            /// <summary>来源代码行号。</summary>
            public int lineNumber;
            /// <summary>来源代码块。</summary>
            public string blockId;
        }
    }
}
