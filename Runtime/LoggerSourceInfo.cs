using System.IO;

namespace TDebug
{
    /// <summary>记录日志调用点的源码分类信息。</summary>
    public readonly struct LoggerSourceInfo
    {
        /// <summary>Namespace 名称。</summary>
        public readonly string NamespaceName;
        /// <summary>类型名称。</summary>
        public readonly string TypeName;
        /// <summary>方法名称。</summary>
        public readonly string MethodName;
        /// <summary>源文件完整路径。</summary>
        public readonly string FilePath;
        /// <summary>源文件名。</summary>
        public readonly string FileName;
        /// <summary>源代码行号。</summary>
        public readonly int LineNumber;
        /// <summary>代码块标识。</summary>
        public readonly string BlockId;

        /// <summary>创建来源信息。</summary>
        public LoggerSourceInfo(string namespaceName, string typeName, string methodName, string filePath, int lineNumber, string blockId = null)
        {
            NamespaceName = namespaceName ?? string.Empty;
            TypeName = typeName ?? string.Empty;
            MethodName = methodName ?? string.Empty;
            FilePath = filePath ?? string.Empty;
            FileName = Path.GetFileName(FilePath);
            LineNumber = lineNumber;
            BlockId = string.IsNullOrEmpty(blockId) ? $"{FileName}:{LineNumber}" : blockId;
        }
    }
}
