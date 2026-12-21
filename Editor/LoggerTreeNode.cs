using System.Collections.Generic;

namespace TDebug.Editor
{
    /// <summary>TDebugWindow 树状模式使用的节点。</summary>
    internal sealed class LoggerTreeNode
    {
        /// <summary>节点类型。</summary>
        internal LoggerNodeType NodeType;
        /// <summary>窗口显示名称。</summary>
        internal string DisplayName;
        /// <summary>节点唯一键。</summary>
        internal string Key;
        /// <summary>父节点，根节点为空。</summary>
        internal LoggerTreeNode Parent;
        /// <summary>节点深度，根节点为 0。</summary>
        internal int Depth;
        /// <summary>当前节点包含的日志总数。</summary>
        internal int TotalCount;
        /// <summary>当前节点是否展开。</summary>
        internal bool IsExpanded;
        /// <summary>子节点映射，按节点键查找。</summary>
        internal readonly Dictionary<string, LoggerTreeNode> ChildrenMap = new Dictionary<string, LoggerTreeNode>();
        /// <summary>子节点列表，用于排序和遍历。</summary>
        internal readonly List<LoggerTreeNode> Children = new List<LoggerTreeNode>();
        /// <summary>代码块节点内的日志聚合项映射。</summary>
        internal readonly Dictionary<LoggerStackKey, LoggerStackEntry> EntriesMap = new Dictionary<LoggerStackKey, LoggerStackEntry>();
        /// <summary>代码块节点内的日志聚合项，按首次出现顺序排列。</summary>
        internal readonly List<LoggerStackEntry> Entries = new List<LoggerStackEntry>();

        /// <summary>创建树节点。</summary>
        internal LoggerTreeNode(LoggerNodeType nodeType, string displayName, string key, LoggerTreeNode parent)
        {
            NodeType = nodeType;
            DisplayName = displayName;
            Key = key;
            Parent = parent;
            Depth = parent == null ? 0 : parent.Depth + 1;
            IsExpanded = true;
        }
    }

    /// <summary>树状模式列表中的一条可见行，节点行或日志叶子行。</summary>
    internal sealed class TDebugTreeRow
    {
        /// <summary>所属节点，叶子行同样记录所属代码块节点。</summary>
        internal LoggerTreeNode Node;
        /// <summary>日志聚合项，节点行为空。</summary>
        internal LoggerStackEntry Entry;
        /// <summary>行缩进深度。</summary>
        internal int Depth;

        /// <summary>创建节点行。</summary>
        internal static TDebugTreeRow CreateNodeRow(LoggerTreeNode node)
        {
            TDebugTreeRow row = new TDebugTreeRow();
            row.Node = node;
            row.Depth = node.Depth;
            return row;
        }

        /// <summary>创建日志叶子行。</summary>
        internal static TDebugTreeRow CreateLeafRow(LoggerTreeNode node, LoggerStackEntry entry)
        {
            TDebugTreeRow row = new TDebugTreeRow();
            row.Node = node;
            row.Entry = entry;
            row.Depth = node.Depth + 1;
            return row;
        }
    }
}
