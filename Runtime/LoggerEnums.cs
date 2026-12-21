using UnityEngine;

namespace TDebug
{
    /// <summary>窗口显示模式。</summary>
    public enum TDebugDisplayMode { Unity, Hierarchy }

    /// <summary>树节点类型。</summary>
    public enum LoggerNodeType { Root, Namespace, Type, Method, CodeBlock, Log }

    /// <summary>平面日志堆叠键策略。</summary>
    public enum StackKeyMode { MessageOnly, MessageAndType, MessageAndSource }

    /// <summary>Pending 队列溢出策略。</summary>
    public enum PendingOverflowMode { DropNewest, DropOldest }
}
