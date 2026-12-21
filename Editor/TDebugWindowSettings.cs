using UnityEditor;
using UnityEngine;

namespace TDebug.Editor
{
    /// <summary>TDebug 窗口的持久化设置，保存在 ProjectSettings 目录。</summary>
    [FilePath("ProjectSettings/TDebugWindowSettings.asset", FilePathAttribute.Location.ProjectFolder)]
    public sealed class TDebugWindowSettings : ScriptableSingleton<TDebugWindowSettings>
    {
        /// <summary>当前显示模式。</summary>
        [SerializeField] private TDebugDisplayMode _displayMode = TDebugDisplayMode.Unity;
        /// <summary>平面模式是否堆叠相同日志。</summary>
        [SerializeField] private bool _stacking = true;
        /// <summary>平面模式使用的堆叠键策略。</summary>
        [SerializeField] private StackKeyMode _stackKeyMode = StackKeyMode.MessageAndType;
        /// <summary>平面模式是否按新到旧排序。</summary>
        [SerializeField] private bool _newestFirst;
        /// <summary>显示的最低日志级别。</summary>
        [SerializeField] private int _minLevel;
        /// <summary>Tag 过滤词。</summary>
        [SerializeField] private string _tagFilter = string.Empty;
        /// <summary>消息和来源搜索词。</summary>
        [SerializeField] private string _textFilter = string.Empty;
        /// <summary>日志类型过滤选项文本。</summary>
        [SerializeField] private string _logTypeFilter = "全部类型";
        /// <summary>收到新日志时是否自动滚动到最新位置。</summary>
        [SerializeField] private bool _autoScroll = true;

        /// <summary>当前显示模式。</summary>
        public TDebugDisplayMode DisplayMode
        {
            get => _displayMode;
            set => _displayMode = value;
        }

        /// <summary>平面模式是否堆叠相同日志。</summary>
        public bool Stacking
        {
            get => _stacking;
            set => _stacking = value;
        }

        /// <summary>平面模式使用的堆叠键策略。</summary>
        public StackKeyMode StackKeyMode
        {
            get => _stackKeyMode;
            set => _stackKeyMode = value;
        }

        /// <summary>平面模式是否按新到旧排序。</summary>
        public bool NewestFirst
        {
            get => _newestFirst;
            set => _newestFirst = value;
        }

        /// <summary>显示的最低日志级别。</summary>
        public int MinLevel
        {
            get => _minLevel;
            set => _minLevel = value;
        }

        /// <summary>Tag 过滤词。</summary>
        public string TagFilter
        {
            get => _tagFilter ?? string.Empty;
            set => _tagFilter = value ?? string.Empty;
        }

        /// <summary>消息和来源搜索词。</summary>
        public string TextFilter
        {
            get => _textFilter ?? string.Empty;
            set => _textFilter = value ?? string.Empty;
        }

        /// <summary>日志类型过滤选项文本。</summary>
        public string LogTypeFilter
        {
            get => string.IsNullOrEmpty(_logTypeFilter) ? "全部类型" : _logTypeFilter;
            set => _logTypeFilter = string.IsNullOrEmpty(value) ? "全部类型" : value;
        }

        /// <summary>收到新日志时是否自动滚动到最新位置。</summary>
        public bool AutoScroll
        {
            get => _autoScroll;
            set => _autoScroll = value;
        }

        /// <summary>把当前设置写入 ProjectSettings 下的设置文件。</summary>
        public void Save()
        {
            Save(true);
        }
    }
}
