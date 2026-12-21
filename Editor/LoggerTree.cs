using System;
using System.Collections.Generic;
using UnityEngine;

namespace TDebug.Editor
{
    /// <summary>平面模式和树状模式共用的堆叠键。</summary>
    internal readonly struct LoggerStackKey : IEquatable<LoggerStackKey>
    {
        /// <summary>参与堆叠的日志类型。</summary>
        internal readonly LogType LogType;
        /// <summary>参与堆叠的日志级别。</summary>
        internal readonly int Level;
        /// <summary>参与堆叠的标签。</summary>
        internal readonly string Tag;
        /// <summary>参与堆叠的日志正文。</summary>
        internal readonly string Message;
        /// <summary>参与堆叠的源文件路径。</summary>
        internal readonly string FilePath;
        /// <summary>参与堆叠的源代码行号。</summary>
        internal readonly int LineNumber;

        /// <summary>按堆叠键策略创建堆叠键，未参与堆叠的字段写入默认值。</summary>
        internal LoggerStackKey(LoggerSnapshot snapshot, StackKeyMode mode)
        {
            bool useType = mode != StackKeyMode.MessageOnly;
            bool useSource = mode == StackKeyMode.MessageAndSource;
            LogType = useType ? snapshot.LogType : UnityEngine.LogType.Log;
            Level = useType ? snapshot.Level : 0;
            Tag = useType ? snapshot.Tag ?? string.Empty : string.Empty;
            Message = snapshot.Message ?? string.Empty;
            FilePath = useSource ? snapshot.Source.FilePath ?? string.Empty : string.Empty;
            LineNumber = useSource ? snapshot.Source.LineNumber : 0;
        }

        /// <summary>判断两个堆叠键是否相同。</summary>
        public bool Equals(LoggerStackKey other)
        {
            if (LogType != other.LogType)
                return false;

            if (Level != other.Level)
                return false;

            if (LineNumber != other.LineNumber)
                return false;

            if (!string.Equals(Tag, other.Tag, StringComparison.Ordinal))
                return false;

            if (!string.Equals(Message, other.Message, StringComparison.Ordinal))
                return false;

            return string.Equals(FilePath, other.FilePath, StringComparison.Ordinal);
        }

        /// <summary>判断对象是否是相同堆叠键。</summary>
        public override bool Equals(object obj)
        {
            return obj is LoggerStackKey other && Equals(other);
        }

        /// <summary>计算堆叠键哈希值。</summary>
        public override int GetHashCode()
        {
            int hash = (int)LogType;
            hash = (hash * 397) ^ Level;
            hash = (hash * 397) ^ LineNumber;
            hash = (hash * 397) ^ (Tag == null ? 0 : Tag.GetHashCode());
            hash = (hash * 397) ^ (Message == null ? 0 : Message.GetHashCode());
            hash = (hash * 397) ^ (FilePath == null ? 0 : FilePath.GetHashCode());
            return hash;
        }
    }

    /// <summary>相同堆叠键日志的聚合项。</summary>
    internal sealed class LoggerStackEntry
    {
        /// <summary>聚合数量。</summary>
        internal int Count;
        /// <summary>第一次出现的可见列表下标。</summary>
        internal int FirstIndex;
        /// <summary>最近一次出现的可见列表下标。</summary>
        internal int LastIndex;
        /// <summary>第一次出现的帧号。</summary>
        internal int FirstFrame;
        /// <summary>最近一次出现的帧号。</summary>
        internal int LastFrame;
        /// <summary>第一次出现的时间。</summary>
        internal double FirstTime;
        /// <summary>最近一次出现的时间。</summary>
        internal double LastTime;
        /// <summary>最近一次日志的快照。</summary>
        internal LoggerSnapshot Latest;

        /// <summary>使用快照初始化聚合项。</summary>
        internal LoggerStackEntry(LoggerSnapshot snapshot, int index)
        {
            Count = 1;
            FirstIndex = index;
            LastIndex = index;
            FirstFrame = snapshot.Frame;
            LastFrame = snapshot.Frame;
            FirstTime = snapshot.Time;
            LastTime = snapshot.Time;
            Latest = snapshot;
        }

        /// <summary>合并一条相同堆叠键的日志。</summary>
        internal void Append(LoggerSnapshot snapshot, int index)
        {
            Count++;
            LastIndex = index;
            LastFrame = snapshot.Frame;
            LastTime = snapshot.Time;
            Latest = snapshot;
        }
    }

    /// <summary>根据日志快照构建 Namespace 到日志叶子的树。</summary>
    internal sealed class LoggerTree
    {
        /// <summary>命名空间缺失时使用的显示名。</summary>
        private const string MissingNamespaceLabel = "（无来源）";
        /// <summary>类型缺失时使用的显示名。</summary>
        private const string MissingTypeLabel = "（未知类型）";
        /// <summary>方法缺失时使用的显示名。</summary>
        private const string MissingMethodLabel = "（未知方法）";
        /// <summary>代码块缺失时使用的显示名。</summary>
        private const string MissingBlockLabel = "（未知位置）";
        /// <summary>树根节点。</summary>
        internal LoggerTreeNode Root = new LoggerTreeNode(LoggerNodeType.Root, "Root", "Root", null);

        /// <summary>按当前可见快照重建整棵树，并沿用已记录的展开状态。</summary>
        internal void Build(IReadOnlyList<LoggerSnapshot> snapshots, Dictionary<string, bool> expansion)
        {
            Root = new LoggerTreeNode(LoggerNodeType.Root, "Root", "Root", null);
            int snapshotCount = snapshots.Count;

            for (int index = 0; index < snapshotCount; index++)
            {
                Add(snapshots[index], index, expansion);
            }

            SortChildren(Root);
        }

        /// <summary>把展开的节点和日志叶子按显示顺序写入行列表。</summary>
        internal void CollectRows(List<TDebugTreeRow> rows)
        {
            CollectNodeRows(Root, rows);
        }

        /// <summary>把全部节点的展开状态写成同一个值。</summary>
        internal void SetAllExpanded(Dictionary<string, bool> expansion, bool expanded)
        {
            ApplyExpanded(Root, expansion, expanded);
        }

        /// <summary>加入一条日志并按来源路径堆叠。</summary>
        private void Add(LoggerSnapshot snapshot, int index, Dictionary<string, bool> expansion)
        {
            LoggerSourceInfo source = snapshot.Source;
            LoggerTreeNode namespaceNode = GetOrCreate(Root, LoggerNodeType.Namespace, ResolveNamespaceLabel(source), expansion);
            LoggerTreeNode typeNode = GetOrCreate(namespaceNode, LoggerNodeType.Type, ResolveTypeLabel(source), expansion);
            LoggerTreeNode methodNode = GetOrCreate(typeNode, LoggerNodeType.Method, ResolveMethodLabel(source), expansion);
            LoggerTreeNode blockNode = GetOrCreate(methodNode, LoggerNodeType.CodeBlock, ResolveBlockLabel(source), expansion);
            LoggerStackKey stackKey = new LoggerStackKey(snapshot, StackKeyMode.MessageAndType);

            if (blockNode.EntriesMap.TryGetValue(stackKey, out LoggerStackEntry entry))
            {
                entry.Append(snapshot, index);
            }
            else
            {
                LoggerStackEntry created = new LoggerStackEntry(snapshot, index);
                blockNode.EntriesMap.Add(stackKey, created);
                blockNode.Entries.Add(created);
            }

            IncrementAncestors(blockNode, 1);
        }

        /// <summary>获取或创建子节点。</summary>
        private static LoggerTreeNode GetOrCreate(
            LoggerTreeNode parent,
            LoggerNodeType nodeType,
            string displayName,
            Dictionary<string, bool> expansion)
        {
            string key = parent.Key + "/" + displayName;

            if (parent.ChildrenMap.TryGetValue(key, out LoggerTreeNode existing))
            {
                return existing;
            }

            LoggerTreeNode created = new LoggerTreeNode(nodeType, displayName, key, parent);
            created.IsExpanded = ResolveExpanded(nodeType, key, expansion);
            parent.ChildrenMap.Add(key, created);
            parent.Children.Add(created);
            return created;
        }

        /// <summary>读取节点展开状态，未记录时默认展开全部层级以直接显示日志叶子。</summary>
        private static bool ResolveExpanded(LoggerNodeType nodeType, string key, Dictionary<string, bool> expansion)
        {
            if (expansion.TryGetValue(key, out bool expanded))
            {
                return expanded;
            }

            return true;
        }

        /// <summary>增加当前节点和全部父节点的日志计数。</summary>
        private static void IncrementAncestors(LoggerTreeNode node, int amount)
        {
            LoggerTreeNode current = node;

            while (current != null)
            {
                current.TotalCount += amount;
                current = current.Parent;
            }
        }

        /// <summary>按日志数量从多到少排序子节点，数量相同时按名称排序。</summary>
        private static void SortChildren(LoggerTreeNode node)
        {
            node.Children.Sort(CompareNodes);
            int childCount = node.Children.Count;

            for (int index = 0; index < childCount; index++)
            {
                SortChildren(node.Children[index]);
            }
        }

        /// <summary>比较两个节点的显示顺序。</summary>
        private static int CompareNodes(LoggerTreeNode left, LoggerTreeNode right)
        {
            int countCompare = right.TotalCount.CompareTo(left.TotalCount);

            if (countCompare != 0)
            {
                return countCompare;
            }

            return string.Compare(left.DisplayName, right.DisplayName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>递归收集展开的节点行和日志叶子行。</summary>
        private static void CollectNodeRows(LoggerTreeNode node, List<TDebugTreeRow> rows)
        {
            int childCount = node.Children.Count;

            for (int index = 0; index < childCount; index++)
            {
                LoggerTreeNode child = node.Children[index];
                rows.Add(TDebugTreeRow.CreateNodeRow(child));

                if (!child.IsExpanded)
                {
                    continue;
                }

                CollectNodeRows(child, rows);
            }

            if (node.NodeType != LoggerNodeType.CodeBlock)
            {
                return;
            }

            if (!node.IsExpanded)
            {
                return;
            }

            int entryCount = node.Entries.Count;

            for (int index = 0; index < entryCount; index++)
            {
                rows.Add(TDebugTreeRow.CreateLeafRow(node, node.Entries[index]));
            }
        }

        /// <summary>递归写入全部节点的展开状态。</summary>
        private static void ApplyExpanded(LoggerTreeNode node, Dictionary<string, bool> expansion, bool expanded)
        {
            int childCount = node.Children.Count;

            for (int index = 0; index < childCount; index++)
            {
                LoggerTreeNode child = node.Children[index];
                child.IsExpanded = expanded;
                expansion[child.Key] = expanded;
                ApplyExpanded(child, expansion, expanded);
            }
        }

        /// <summary>解析命名空间显示名，缺失时使用源文件所在目录。</summary>
        private static string ResolveNamespaceLabel(LoggerSourceInfo source)
        {
            if (!string.IsNullOrEmpty(source.NamespaceName))
            {
                return source.NamespaceName;
            }

            string folder = ExtractFolderLabel(source.FilePath);

            if (!string.IsNullOrEmpty(folder))
            {
                return folder;
            }

            return MissingNamespaceLabel;
        }

        /// <summary>解析类型显示名，缺失时使用源文件名。</summary>
        private static string ResolveTypeLabel(LoggerSourceInfo source)
        {
            if (!string.IsNullOrEmpty(source.TypeName))
            {
                return source.TypeName;
            }

            if (!string.IsNullOrEmpty(source.FileName))
            {
                return source.FileName;
            }

            return MissingTypeLabel;
        }

        /// <summary>解析方法显示名。</summary>
        private static string ResolveMethodLabel(LoggerSourceInfo source)
        {
            if (!string.IsNullOrEmpty(source.MethodName))
            {
                return source.MethodName;
            }

            return MissingMethodLabel;
        }

        /// <summary>解析代码块显示名。</summary>
        private static string ResolveBlockLabel(LoggerSourceInfo source)
        {
            if (!string.IsNullOrEmpty(source.BlockId))
            {
                return source.BlockId;
            }

            return MissingBlockLabel;
        }

        /// <summary>从源文件路径提取 Assets 或 Packages 之后的目录名。</summary>
        private static string ExtractFolderLabel(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return string.Empty;
            }

            string normalized = filePath.Replace('\\', '/');
            int lastSlash = normalized.LastIndexOf('/');

            if (lastSlash <= 0)
            {
                return string.Empty;
            }

            string directory = normalized.Substring(0, lastSlash);
            int assetsIndex = directory.IndexOf("/Assets/", StringComparison.OrdinalIgnoreCase);

            if (assetsIndex >= 0)
            {
                return directory.Substring(assetsIndex + "/Assets/".Length);
            }

            int packagesIndex = directory.IndexOf("/Packages/", StringComparison.OrdinalIgnoreCase);

            if (packagesIndex >= 0)
            {
                return directory.Substring(packagesIndex + "/Packages/".Length);
            }

            int previousSlash = directory.LastIndexOf('/');
            return previousSlash >= 0 ? directory.Substring(previousSlash + 1) : directory;
        }
    }
}
