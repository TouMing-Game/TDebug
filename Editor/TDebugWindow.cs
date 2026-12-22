using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UIElements;

[assembly: InternalsVisibleTo("TDebug.Tests.Editor")]
[assembly: InternalsVisibleTo("TQA.Editor")]

namespace TDebug.Editor
{
    /// <summary>使用 UI Toolkit 展示 TDebug 日志、统计和过滤控制的编辑器窗口。</summary>
    public sealed class TDebugWindow : EditorWindow
    {
        /// <summary>已打开的窗口，不为读取状态而创建窗口。</summary>
        internal static TDebugWindow Current { get; private set; }
        /// <summary>暂停只影响窗口显示。</summary>
        internal bool Paused => _paused;

        /// <summary>刷新开关，不触发二次写入。</summary>
        internal void SyncSwitches()
        {
            _enabledSwitch?.SetValueWithoutNotify(TDebug.Enabled);
            _forwardSwitch?.SetValueWithoutNotify(TDebug.ForwardToUnity);
            _pauseSwitch?.SetValueWithoutNotify(_paused);
        }

        /// <summary>统一处理窗口暂停并同步开关。</summary>
        internal void ChangePause(bool paused)
        {
            if (_paused != paused)
                SetPaused(paused);
            SyncSwitches();
        }

        /// <summary>窗口布局的 GUID，用于定位 Assets 或 Packages 中的资源。</summary>
        private const string WindowUxmlGuid = "6d928bd4328f16f42a259ba698c3fa17";
        // 窗口页签与标题栏共用本插件的图标，按 GUID 兼容不同安装位置。
        private const string WindowIconGuid = "98d2bd09b99d4457aceff274d71aa234";
        /// <summary>平面日志行模板的 GUID。</summary>
        private const string LogRowUxmlGuid = "a80a847d1397eca4f9e783d91694eddd";
        /// <summary>树节点行模板的 GUID。</summary>
        private const string TreeRowUxmlGuid = "e832cb581df98a140a9237a341c7512c";
        /// <summary>窗口最多保留的日志快照数量。</summary>
        private const int MaxSnapshotCount = 5000;
        /// <summary>实时刷新的最小间隔，单位秒。</summary>
        private const double RefreshInterval = 0.15d;
        /// <summary>树行缩进样式支持的最大深度。</summary>
        private const int MaxIndentDepth = 6;
        /// <summary>Unity 模式选项文本。</summary>
        private const string UnityModeChoice = "Unity";
        /// <summary>树状模式选项文本。</summary>
        private const string HierarchyModeChoice = "Hierarchy";
        /// <summary>按消息堆叠的选项文本。</summary>
        private const string StackKeyMessageChoice = "消息";
        /// <summary>按消息和类型堆叠的选项文本。</summary>
        private const string StackKeyTypeChoice = "消息 + 类型";
        /// <summary>按消息和来源堆叠的选项文本。</summary>
        private const string StackKeySourceChoice = "消息 + 来源";
        /// <summary>旧到新排序的选项文本。</summary>
        private const string OldestFirstChoice = "旧 → 新";
        /// <summary>新到旧排序的选项文本。</summary>
        private const string NewestFirstChoice = "新 → 旧";
        /// <summary>自检日志使用的标签。</summary>
        private const string SelfTestTag = "SelfTest";
        /// <summary>未选中日志时的提示文本。</summary>
        private const string NoSelectionText = "选择一条日志查看完整信息";

        /// <summary>窗口持久化设置。</summary>
        private TDebugWindowSettings _settings;
        /// <summary>窗口收到的全部快照。</summary>
        private readonly List<LoggerSnapshot> _snapshots = new List<LoggerSnapshot>();
        /// <summary>暂停期间缓存的快照。</summary>
        private readonly List<LoggerSnapshot> _pausedSnapshots = new List<LoggerSnapshot>();
        /// <summary>通过过滤条件的快照。</summary>
        private readonly List<LoggerSnapshot> _visibleSnapshots = new List<LoggerSnapshot>();
        /// <summary>平面模式行数据。</summary>
        private readonly List<LoggerStackEntry> _flatItems = new List<LoggerStackEntry>();
        /// <summary>树状模式行数据。</summary>
        private readonly List<TDebugTreeRow> _treeRows = new List<TDebugTreeRow>();
        /// <summary>树状模式模型。</summary>
        private readonly LoggerTree _tree = new LoggerTree();
        /// <summary>节点展开状态，按节点键记录。</summary>
        private readonly Dictionary<string, bool> _expansion = new Dictionary<string, bool>();
        /// <summary>平面模式堆叠查找表。</summary>
        private readonly Dictionary<LoggerStackKey, LoggerStackEntry> _stackMap = new Dictionary<LoggerStackKey, LoggerStackEntry>();
        /// <summary>恢复列表选中项时复用的下标缓冲。</summary>
        private readonly List<int> _selectionBuffer = new List<int>();
        /// <summary>绑定控件时缺失的控件名。</summary>
        private readonly List<string> _missingControlNames = new List<string>();

        /// <summary>窗口布局资源。</summary>
        private VisualTreeAsset _windowAsset;
        /// <summary>平面日志行模板。</summary>
        private VisualTreeAsset _logRowAsset;
        /// <summary>树节点行模板。</summary>
        private VisualTreeAsset _treeRowAsset;

        /// <summary>视图模式菜单。</summary>
        private DropdownField _modeMenu;
        /// <summary>堆叠开关。</summary>
        private TDebugSwitch _stackSwitch;
        /// <summary>堆叠键菜单。</summary>
        private DropdownField _stackKeyMenu;
        /// <summary>排序菜单。</summary>
        private DropdownField _sortMenu;
        /// <summary>级别过滤字段。</summary>
        private IntegerField _levelField;
        /// <summary>标签过滤字段。</summary>
        private TextField _tagFilterField;
        /// <summary>文本过滤字段。</summary>
        private TextField _textFilterField;
        /// <summary>当前启用的日志类型，按位组合。</summary>
        private LogTypeMask _selectedTypes;
        /// <summary>自动滚动开关。</summary>
        private TDebugSwitch _autoScrollSwitch;
        /// <summary>启用开关。</summary>
        private TDebugSwitch _enabledSwitch;
        /// <summary>Unity 转发开关。</summary>
        private TDebugSwitch _forwardSwitch;
        /// <summary>暂停开关。</summary>
        private TDebugSwitch _pauseSwitch;
        /// <summary>自检日志按钮。</summary>
        private Button _testButton;
        /// <summary>清除按钮。</summary>
        private Button _clearButton;
        /// <summary>导入日志按钮。</summary>
        private Button _importButton;
        /// <summary>导出日志按钮。</summary>
        private Button _exportButton;
        /// <summary>平面日志列表。</summary>
        private ListView _flatList;
        /// <summary>树状模式列表。</summary>
        private ListView _treeList;
        /// <summary>Unity 模式容器。</summary>
        private VisualElement _unityContainer;
        /// <summary>树状模式容器。</summary>
        private VisualElement _hierarchyContainer;
        /// <summary>空状态控件。</summary>
        private VisualElement _emptyState;
        /// <summary>空状态标题。</summary>
        private Label _emptyTitle;
        /// <summary>空状态说明。</summary>
        private Label _emptyDescription;
        /// <summary>全部展开按钮。</summary>
        private Button _treeExpandAllButton;
        /// <summary>全部折叠按钮。</summary>
        private Button _treeCollapseAllButton;
        /// <summary>详情消息。</summary>
        private Label _detailMessage;
        /// <summary>详情卡片，用于切换无选中项时的紧凑样式。</summary>
        private VisualElement _detailPanel;
        /// <summary>展示当前日志级别的图标。</summary>
        private VisualElement _detailIcon;
        /// <summary>容纳长消息和完整源码信息的滚动区。</summary>
        private ScrollView _detailScroll;
        /// <summary>详情元信息。</summary>
        private Label _detailMeta;
        /// <summary>详情来源。</summary>
        private Label _detailSource;
        /// <summary>详情堆叠信息。</summary>
        private Label _detailCount;
        /// <summary>复制按钮。</summary>
        private Button _copyButton;
        /// <summary>打开源码按钮。</summary>
        private Button _openSourceButton;
        /// <summary>定位对象按钮。</summary>
        private Button _pingButton;
        /// <summary>运行状态标签。</summary>
        private Label _stateLabel;
        /// <summary>全部日志数量。</summary>
        private Label _countAll;
        /// <summary>普通日志数量。</summary>
        private Label _countLog;
        /// <summary>警告数量。</summary>
        private Label _countWarning;
        /// <summary>错误数量。</summary>
        private Label _countError;
        /// <summary>异常数量。</summary>
        private Label _countException;
        /// <summary>断言数量，仅存在断言日志时显示。</summary>
        private Label _countAssert;
        /// <summary>依据是否有断言日志切换统计条的列间距。</summary>
        private VisualElement _summary;
        /// <summary>可见和总计标签。</summary>
        private Label _summaryVisible;
        /// <summary>运行时历史状态。</summary>
        private Label _statusHistory;
        /// <summary>丢弃数量状态。</summary>
        private Label _statusDropped;
        /// <summary>待处理数量状态。</summary>
        private Label _statusPending;
        /// <summary>暂停状态。</summary>
        private Label _statusPaused;
        /// <summary>当前模式状态。</summary>
        private Label _statusMode;

        /// <summary>当前是否暂停刷新。</summary>
        private bool _paused;
        /// <summary>是否有待刷新的数据。</summary>
        private bool _dirty;
        /// <summary>上次刷新时间，单位秒。</summary>
        private double _lastRefreshTime;
        /// <summary>上次刷新使用的显示模式是否为树状。</summary>
        private bool _lastHierarchyMode;
        /// <summary>是否有选中项。</summary>
        private bool _hasSelection;
        /// <summary>当前选中聚合项。</summary>
        private LoggerStackEntry _selectedEntry;
        /// <summary>当前选中日志快照。</summary>
        private LoggerSnapshot _selectedSnapshot;
        /// <summary>复制按钮使用的文本。</summary>
        private string _copyText = string.Empty;
        /// <summary>状态栏显示的一次性提示。</summary>
        private string _statusNotice = string.Empty;

        /// <summary>打开 TDebug 窗口。</summary>
        [MenuItem("Window/TDebug")]
        internal static void Open()
        {
            TDebugWindow window = GetWindow<TDebugWindow>();
            window.minSize = new Vector2(820f, 460f);
        }

        /// <summary>订阅运行时日志和播放模式事件。</summary>
        private void OnEnable()
        {
            string iconPath = AssetDatabase.GUIDToAssetPath(WindowIconGuid);
            var icon = string.IsNullOrEmpty(iconPath) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            titleContent = new GUIContent("TDebug", icon);
            Current = this;
            _settings = TDebugWindowSettings.instance;
            TDebug.LogReceived += OnLogReceived;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>退订事件并保存窗口设置。</summary>
        private void OnDisable()
        {
            if (Current == this)
                Current = null;
            TDebug.LogReceived -= OnLogReceived;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;

            if (_settings != null)
            {
                _settings.Save();
            }
        }

        /// <summary>窗口较窄时收紧工具栏间距。</summary>
        private static void OnWindowResized(GeometryChangedEvent evt)
        {
            VisualElement root = (VisualElement)evt.target;
            root.EnableInClassList("compact", evt.newRect.width < 960f);
        }

        /// <summary>创建 UI Toolkit 界面并连接事件。</summary>
        private void CreateGUI()
        {
            if (!LoadAssets())
            {
                return;
            }

            rootVisualElement.Clear();
            _windowAsset.CloneTree(rootVisualElement);
            if (titleContent.image is Texture2D icon)
            {
                rootVisualElement
                    .Q("suite-icon")
                    .style.backgroundImage = icon;
            }

            if (!BindControls())
            {
                return;
            }

            VisualElement root = rootVisualElement.Q("tdebug-root");
            root.RegisterCallback<GeometryChangedEvent>(OnWindowResized);
            ConfigureLists();
            BindEvents();
            AttachDropdownMenus();
            ApplySettingsToControls();
            ClearDetail();
            LoadHistory();
            RebuildView();
        }

        /// <summary>在窗口根部拦截下拉字段的指针事件，用可由 USS 控制的 UI Toolkit 菜单替换默认的 IMGUI 菜单。</summary>
        private void AttachDropdownMenus()
        {
            rootVisualElement.RegisterCallback<PointerDownEvent>(OnRootPointerDown, TrickleDown.TrickleDown);
            rootVisualElement.RegisterCallback<MouseDownEvent>(OnRootMouseDown, TrickleDown.TrickleDown);
            rootVisualElement.RegisterCallback<PointerUpEvent>(OnRootPointerUp, TrickleDown.TrickleDown);
            rootVisualElement.RegisterCallback<MouseUpEvent>(OnRootMouseUp, TrickleDown.TrickleDown);
            rootVisualElement.RegisterCallback<ClickEvent>(OnRootClick, TrickleDown.TrickleDown);
        }

        /// <summary>处理按下事件，命中下拉字段时弹出窗口自己的菜单。</summary>
        private void OnRootPointerDown(PointerDownEvent evt)
        {
            DropdownField field = FindDropdownField(evt.target as VisualElement);

            if (field == null)
            {
                return;
            }

            if (evt.button == 0 && field.enabledInHierarchy)
            {
                OpenDropdownMenu(field);
            }

            evt.StopImmediatePropagation();
        }

        /// <summary>阻止下拉字段默认的鼠标按下菜单。</summary>
        private void OnRootMouseDown(MouseDownEvent evt)
        {
            StopDropdownEvent(evt.target as VisualElement, evt);
        }

        /// <summary>阻止下拉字段默认的指针抬起菜单。</summary>
        private void OnRootPointerUp(PointerUpEvent evt)
        {
            StopDropdownEvent(evt.target as VisualElement, evt);
        }

        /// <summary>阻止下拉字段默认的鼠标抬起菜单。</summary>
        private void OnRootMouseUp(MouseUpEvent evt)
        {
            StopDropdownEvent(evt.target as VisualElement, evt);
        }

        /// <summary>阻止下拉字段默认的点击菜单。</summary>
        private void OnRootClick(ClickEvent evt)
        {
            StopDropdownEvent(evt.target as VisualElement, evt);
        }

        /// <summary>命中下拉字段时停止事件传播。</summary>
        private void StopDropdownEvent(VisualElement target, EventBase evt)
        {
            if (FindDropdownField(target) == null)
            {
                return;
            }

            evt.StopImmediatePropagation();
        }

        /// <summary>向上查找事件目标所属的窗口下拉字段。</summary>
        private DropdownField FindDropdownField(VisualElement element)
        {
            VisualElement current = element;

            while (current != null)
            {
                if (current is DropdownField field && IsWindowDropdown(field))
                {
                    return field;
                }

                current = current.parent;
            }

            return null;
        }

        /// <summary>判断字段是否是窗口管理的三个下拉之一。</summary>
        private bool IsWindowDropdown(DropdownField field)
        {
            if (ReferenceEquals(field, _modeMenu))
                return true;

            if (ReferenceEquals(field, _stackKeyMenu))
                return true;

            return ReferenceEquals(field, _sortMenu);
        }

        /// <summary>按字段选项弹出 UI Toolkit 菜单，选中后写回字段值。</summary>
        private static void OpenDropdownMenu(DropdownField field)
        {
            List<string> choices = field.choices;

            if (choices == null || choices.Count == 0)
            {
                return;
            }

            IPanel panel = field.panel;

            if (panel == null)
            {
                return;
            }

            VisualElement opened = panel.visualTree.Q<VisualElement>(className: "unity-base-dropdown");

            if (opened != null)
            {
                opened.RemoveFromHierarchy();
            }

            GenericDropdownMenu menu = new GenericDropdownMenu();
            string current = field.value;
            int choiceCount = choices.Count;

            for (int index = 0; index < choiceCount; index++)
            {
                string choice = choices[index];
                bool isChecked = string.Equals(choice, current, StringComparison.Ordinal);
                menu.AddItem(choice, isChecked, () => field.value = choice);
            }

            menu.DropDown(field.worldBound, field, DropdownMenuSizeMode.Content);
        }

        /// <summary>按间隔刷新实时日志，避免每条日志都重建列表。</summary>
        private void Update()
        {
            if (!_dirty)
            {
                return;
            }

            double now = EditorApplication.timeSinceStartup;

            if (now - _lastRefreshTime < RefreshInterval)
            {
                return;
            }

            RebuildView();
        }

        /// <summary>加载窗口和行模板资源。</summary>
        private bool LoadAssets()
        {
            _windowAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath(WindowUxmlGuid));
            _logRowAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath(LogRowUxmlGuid));
            _treeRowAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath(TreeRowUxmlGuid));

            // 窗口布局和两种行模板均可用时继续初始化，否则提示资源缺失。
            if (_windowAsset != null && _logRowAsset != null && _treeRowAsset != null)
            {
                return true;
            }

            rootVisualElement.Add(new HelpBox(
                "TDebug UI 资源缺失，请检查 Editor/UI 下的三个 UXML 文件及其 .meta 文件。",
                HelpBoxMessageType.Error));
            TDebug.LogError("TDebug UI 资源加载失败，窗口停止初始化。");
            return false;
        }

        /// <summary>查询 UXML 中已经存在的全部命名控件。</summary>
        private bool BindControls()
        {
            _missingControlNames.Clear();
            _modeMenu = QueryControl<DropdownField>("mode-menu");
            _stackSwitch = QueryControl<TDebugSwitch>("stack-switch");
            _stackKeyMenu = QueryControl<DropdownField>("stack-key-menu");
            _sortMenu = QueryControl<DropdownField>("sort-menu");
            _levelField = QueryControl<IntegerField>("level-field");
            _tagFilterField = QueryControl<TextField>("tag-filter-field");
            _textFilterField = QueryControl<TextField>("text-filter-field");
            _autoScrollSwitch = QueryControl<TDebugSwitch>("auto-scroll-switch");
            _enabledSwitch = QueryControl<TDebugSwitch>("enabled-switch");
            _forwardSwitch = QueryControl<TDebugSwitch>("forward-switch");
            _pauseSwitch = QueryControl<TDebugSwitch>("pause-switch");
            _testButton = QueryControl<Button>("test-button");
            _clearButton = QueryControl<Button>("clear-button");
            _importButton = QueryControl<Button>("import-button");
            _exportButton = QueryControl<Button>("export-button");
            _flatList = QueryControl<ListView>("flat-log-list");
            _treeList = QueryControl<ListView>("hierarchy-tree");
            _unityContainer = QueryControl<VisualElement>("mode-unity-container");
            _hierarchyContainer = QueryControl<VisualElement>("mode-hierarchy-container");
            _emptyState = QueryControl<VisualElement>("empty-state");
            _emptyTitle = QueryControl<Label>("empty-title");
            _emptyDescription = QueryControl<Label>("empty-description");
            _treeExpandAllButton = QueryControl<Button>("tree-expand-all-button");
            _treeCollapseAllButton = QueryControl<Button>("tree-collapse-all-button");
            _detailPanel = QueryControl<VisualElement>("detail-panel");
            _detailIcon = QueryControl<VisualElement>("detail-icon");
            _detailScroll = QueryControl<ScrollView>("detail-scroll");
            _detailMessage = QueryControl<Label>("detail-message");
            _detailMeta = QueryControl<Label>("detail-meta");
            _detailSource = QueryControl<Label>("detail-source");
            _detailCount = QueryControl<Label>("detail-count");
            _copyButton = QueryControl<Button>("copy-button");
            _openSourceButton = QueryControl<Button>("open-source-button");
            _pingButton = QueryControl<Button>("ping-button");
            _stateLabel = QueryControl<Label>("state-label");
            _countAll = QueryControl<Label>("count-all");
            _countLog = QueryControl<Label>("count-log");
            _countWarning = QueryControl<Label>("count-warning");
            _countError = QueryControl<Label>("count-error");
            _countException = QueryControl<Label>("count-exception");
            _countAssert = QueryControl<Label>("count-assert");
            _summary = QueryControl<VisualElement>("summary");
            _summaryVisible = QueryControl<Label>("summary-visible");
            _statusHistory = QueryControl<Label>("status-history");
            _statusDropped = QueryControl<Label>("status-dropped");
            _statusPending = QueryControl<Label>("status-pending");
            _statusPaused = QueryControl<Label>("status-paused");
            _statusMode = QueryControl<Label>("status-mode");

            if (_missingControlNames.Count == 0)
            {
                return true;
            }

            TDebug.LogError($"TDebugWindow.uxml 缺少命名控件：{string.Join("、", _missingControlNames)}，窗口停止绑定。");
            return false;
        }

        /// <summary>查询单个命名控件，缺失时记录控件名。</summary>
        private T QueryControl<T>(string name) where T : VisualElement
        {
            T control = rootVisualElement.Q<T>(name);

            if (control == null)
            {
                _missingControlNames.Add(name);
            }

            return control;
        }

        /// <summary>使用行模板配置两个虚拟化列表，行高和虚拟化方式来自 UXML。</summary>
        private void ConfigureLists()
        {
            _flatList.makeItem = MakeLogRow;
            _flatList.bindItem = BindFlatRow;
            _flatList.selectionChanged += OnFlatSelectionChanged;
            _treeList.makeItem = MakeTreeRow;
            _treeList.bindItem = BindTreeRow;
            _treeList.selectionChanged += OnTreeSelectionChanged;
        }

        /// <summary>绑定全部控件事件。</summary>
        private void BindEvents()
        {
            _modeMenu.RegisterValueChangedCallback(change =>
            {
                _settings.DisplayMode = ParseDisplayMode(change.newValue);
                _settings.Save();
                RebuildView();
            });
            _stackSwitch.valueChanged += value =>
            {
                _settings.Stacking = value;
                _settings.Save();
                RebuildView();
            };
            _stackKeyMenu.RegisterValueChangedCallback(change =>
            {
                _settings.StackKeyMode = ParseStackKeyMode(change.newValue);
                _settings.Save();
                RebuildView();
            });
            _sortMenu.RegisterValueChangedCallback(change =>
            {
                _settings.NewestFirst = change.newValue == NewestFirstChoice;
                _settings.Save();
                RebuildView();
            });
            _levelField.RegisterValueChangedCallback(change =>
            {
                _settings.MinLevel = change.newValue;
                RebuildView();
            });
            _tagFilterField.RegisterValueChangedCallback(change =>
            {
                _settings.TagFilter = change.newValue;
                RebuildView();
            });
            _textFilterField.RegisterValueChangedCallback(change =>
            {
                _settings.TextFilter = change.newValue;
                RebuildView();
            });
            _selectedTypes = ParseTypes(_settings.LogTypeFilter);
            BindType("all", LogTypeMask.All);
            BindType("log", LogTypeMask.Log);
            BindType("warning", LogTypeMask.Warning);
            BindType("error", LogTypeMask.Error);
            BindType("exception", LogTypeMask.Exception);
            BindType("assert", LogTypeMask.Assert);
            RefreshTypes();
            _autoScrollSwitch.valueChanged += value =>
            {
                _settings.AutoScroll = value;
                _settings.Save();
                RebuildView();
            };
            _enabledSwitch.valueChanged += value => TDebug.Enabled = value;
            _forwardSwitch.valueChanged += value => TDebug.ForwardToUnity = value;
            _pauseSwitch.valueChanged += value => SetPaused(value);
            _testButton.clicked += SendSelfTestLogs;
            _clearButton.clicked += ClearLogs;
            _importButton.clicked += ImportLogs;
            _exportButton.clicked += ExportLogs;
            _treeExpandAllButton.clicked += () => SetAllExpanded(true);
            _treeCollapseAllButton.clicked += () => SetAllExpanded(false);
            _copyButton.clicked += CopyDetail;
            _openSourceButton.clicked += OpenSelectedSource;
            _pingButton.clicked += PingSelectedContext;
        }

        /// <summary>把持久化设置和运行时开关写入控件初始值。</summary>
        private void ApplySettingsToControls()
        {
            _modeMenu.choices = new List<string> { UnityModeChoice, HierarchyModeChoice };
            _modeMenu.SetValueWithoutNotify(_settings.DisplayMode == TDebugDisplayMode.Hierarchy ? HierarchyModeChoice : UnityModeChoice);
            _stackKeyMenu.choices = new List<string> { StackKeyMessageChoice, StackKeyTypeChoice, StackKeySourceChoice };
            _stackKeyMenu.SetValueWithoutNotify(FormatStackKeyMode(_settings.StackKeyMode));
            _sortMenu.choices = new List<string> { OldestFirstChoice, NewestFirstChoice };
            _sortMenu.SetValueWithoutNotify(_settings.NewestFirst ? NewestFirstChoice : OldestFirstChoice);
            _stackSwitch.SetValueWithoutNotify(_settings.Stacking);
            _levelField.SetValueWithoutNotify(_settings.MinLevel);
            _tagFilterField.SetValueWithoutNotify(_settings.TagFilter);
            _textFilterField.SetValueWithoutNotify(_settings.TextFilter);
            _autoScrollSwitch.SetValueWithoutNotify(_settings.AutoScroll);
            _enabledSwitch.SetValueWithoutNotify(TDebug.Enabled);
            _forwardSwitch.SetValueWithoutNotify(TDebug.ForwardToUnity);
            _pauseSwitch.SetValueWithoutNotify(_paused);
        }

        /// <summary>读取运行时历史快照。</summary>
        private void LoadHistory()
        {
            int historyCount = TDebug.HistoryCount;

            for (int index = 0; index < historyCount; index++)
            {
                AppendSnapshot(TDebug.GetHistory(index));
            }
        }

        /// <summary>接收实时日志快照。</summary>
        private void OnLogReceived(LoggerSnapshot snapshot)
        {
            if (_paused)
            {
                _pausedSnapshots.Add(snapshot);
                _dirty = true;
                return;
            }

            AppendSnapshot(snapshot);
            _dirty = true;
        }

        /// <summary>播放模式切换时同步窗口状态，进入播放时重新读取历史。</summary>
        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                _snapshots.Clear();
                _pausedSnapshots.Clear();
                _expansion.Clear();
                LoadHistory();
            }

            RebuildView();
        }

        /// <summary>追加快照并限制窗口保留数量。</summary>
        private void AppendSnapshot(LoggerSnapshot snapshot)
        {
            _snapshots.Add(snapshot);

            if (_snapshots.Count <= MaxSnapshotCount)
            {
                return;
            }

            _snapshots.RemoveRange(0, _snapshots.Count - MaxSnapshotCount);
        }

        /// <summary>切换暂停状态，恢复时补入暂停期间缓存的日志。</summary>
        private void SetPaused(bool paused)
        {
            _paused = paused;

            if (_paused)
            {
                return;
            }

            int bufferedCount = _pausedSnapshots.Count;

            for (int index = 0; index < bufferedCount; index++)
            {
                AppendSnapshot(_pausedSnapshots[index]);
            }

            _pausedSnapshots.Clear();
            RebuildView();
        }

        /// <summary>清空窗口列表和运行时历史。</summary>
        private void ClearLogs()
        {
            _snapshots.Clear();
            _pausedSnapshots.Clear();
            _visibleSnapshots.Clear();
            _flatItems.Clear();
            _treeRows.Clear();
            _expansion.Clear();
            _statusNotice = string.Empty;
            TDebug.ClearHistory();
            ClearDetail();
            RebuildView();
        }

        /// <summary>从版本化 TDebug 日志文件导入快照并替换当前窗口列表。</summary>
        private void ImportLogs()
        {
            string filePath = EditorUtility.OpenFilePanel("导入 TDebug 日志", string.Empty, "tlog");

            if (string.IsNullOrEmpty(filePath))
            {
                return;
            }

            string content;

            try
            {
                content = File.ReadAllText(filePath, Encoding.UTF8);
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("导入失败", $"读取日志文件失败：{exception.Message}", "确定");
                return;
            }

            if (!TDebugLogSerializer.TryImport(content, out List<LoggerSnapshot> snapshots, out string message))
            {
                EditorUtility.DisplayDialog("导入失败", message, "确定");
                return;
            }

            _snapshots.Clear();
            _pausedSnapshots.Clear();
            _visibleSnapshots.Clear();
            _flatItems.Clear();
            _treeRows.Clear();
            _expansion.Clear();
            _snapshots.AddRange(snapshots);
            _statusNotice = message;
            ClearDetail();
            RebuildView();
        }

        /// <summary>将当前窗口中的日志快照导出为版本化 TDebug 日志文件。</summary>
        private void ExportLogs()
        {
            string filePath = EditorUtility.SaveFilePanel(
                "导出 TDebug 日志",
                string.Empty,
                "TDebugLogs.tlog",
                "tlog");

            if (string.IsNullOrEmpty(filePath))
            {
                return;
            }

            List<LoggerSnapshot> exportSnapshots = ListPool<LoggerSnapshot>.Get();

            try
            {
                exportSnapshots.AddRange(_snapshots);
                exportSnapshots.AddRange(_pausedSnapshots);
                string content = TDebugLogSerializer.Export(exportSnapshots);
                File.WriteAllText(filePath, content, new UTF8Encoding(false));
                _statusNotice = $"已导出 {exportSnapshots.Count:n0} 条日志";
                UpdateStatus(IsHierarchyMode());
            }
            catch (Exception exception)
            {
                EditorUtility.DisplayDialog("导出失败", $"写入日志文件失败：{exception.Message}", "确定");
            }
            finally
            {
                ListPool<LoggerSnapshot>.Release(exportSnapshots);
            }
        }

        /// <summary>发送一组自检日志，用于确认窗口各项功能。</summary>
        private void SendSelfTestLogs()
        {
            _statusNotice = string.Empty;

            if (!TDebug.Enabled)
            {
                _statusNotice = "TDebug 已停用，自检日志未创建";
                UpdateStatus(IsHierarchyMode());
                return;
            }

            TDebug.Log("TDebug 自检：普通日志")
                .SetTag(SelfTestTag)
                .SetLevel(1);
            TDebug.Log("TDebug 自检：普通日志")
                .SetTag(SelfTestTag)
                .SetLevel(1);
            TDebug.Log("TDebug 自检：堆叠日志")
                .SetTag(SelfTestTag)
                .SetLevel(1);
            TDebug.LogWarning("TDebug 自检：警告日志")
                .SetTag(SelfTestTag)
                .SetLevel(2)
                .SetBlock("SelfTest");
            TDebug.LogError("TDebug 自检：错误日志")
                .SetTag(SelfTestTag)
                .SetLevel(3);
            TDebug.LogException(new InvalidOperationException("TDebug 自检：异常日志"))
                .SetTag(SelfTestTag)
                .SetLevel(4);
            TDebug.FlushNow();
            RebuildView();
        }

        /// <summary>按当前设置刷新列表、统计和状态栏。</summary>
        private void RebuildView()
        {
            if (_flatList == null || _treeList == null)
            {
                return;
            }

            _dirty = false;
            _lastRefreshTime = EditorApplication.timeSinceStartup;
            bool hierarchyMode = IsHierarchyMode();
            bool modeChanged = hierarchyMode != _lastHierarchyMode;
            _lastHierarchyMode = hierarchyMode;
            BuildVisibleSnapshots();
            UpdateModeVisibility(hierarchyMode);

            if (hierarchyMode)
            {
                BuildTreeRows();
            }
            else
            {
                BuildFlatItems();
            }

            _flatList.itemsSource = _flatItems;
            _treeList.itemsSource = _treeRows;

            if (modeChanged)
            {
                _flatList.Rebuild();
                _treeList.Rebuild();
            }
            else
            {
                _flatList.RefreshItems();
                _treeList.RefreshItems();
            }

            UpdateSummary();
            UpdateStatus(hierarchyMode);
            UpdateEmptyState();
            RestoreSelection(hierarchyMode);
            ScrollToLatest(hierarchyMode);
        }

        /// <summary>当前是否为树状模式。</summary>
        private bool IsHierarchyMode()
        {
            return _settings.DisplayMode == TDebugDisplayMode.Hierarchy;
        }

        /// <summary>切换模式容器的显示类，并禁用当前模式不适用的控件。</summary>
        private void UpdateModeVisibility(bool hierarchyMode)
        {
            _unityContainer.EnableInClassList("hidden", hierarchyMode);
            _hierarchyContainer.EnableInClassList("hidden", !hierarchyMode);
            _stackSwitch.SetValueWithoutNotify(hierarchyMode || _settings.Stacking);
            _stackSwitch.SetEnabled(!hierarchyMode);
            _sortMenu.SetEnabled(!hierarchyMode);
            _stackKeyMenu.SetEnabled(!hierarchyMode);
            _autoScrollSwitch.SetEnabled(!hierarchyMode);
        }

        /// <summary>按 Unity 的日志类型编号映射，每位独立启用。</summary>
        [Flags]
        internal enum LogTypeMask
        {
            None = 0,
            Log = 1 << (int)LogType.Log,
            Warning = 1 << (int)LogType.Warning,
            Error = 1 << (int)LogType.Error,
            Exception = 1 << (int)LogType.Exception,
            Assert = 1 << (int)LogType.Assert,
            All = Log | Warning | Error | Exception | Assert
        }

        /// <summary>兼容旧单选名称和“全部类型”，组合值仍沿用原设置字段。</summary>
        internal static LogTypeMask ParseTypes(string value)
        {
            if (Enum.TryParse(value, true, out LogTypeMask mask) && (mask & ~LogTypeMask.All) == 0)
                return mask;
            return LogTypeMask.All;
        }

        /// <summary>绑定单项切换与全部恢复，筛选不会清空其他条件。</summary>
        private void BindType(string name, LogTypeMask type)
        {
            var button = _summary.Q<Button>("filter-" + name);
            button.clicked += () =>
            {
                _selectedTypes = type == LogTypeMask.All ? LogTypeMask.All : _selectedTypes ^ type;
                _settings.LogTypeFilter = _selectedTypes == LogTypeMask.All ? "全部类型" : _selectedTypes.ToString();
                _settings.Save();
                if (_hasSelection && !MatchesFilter(_selectedSnapshot))
                    ClearDetail();
                RefreshTypes();
                RebuildView();
            };
        }

        /// <summary>同步类型按钮状态，保留各类型未过滤的数量。</summary>
        private void RefreshTypes()
        {
            SetTypeState("all", LogTypeMask.All);
            SetTypeState("log", LogTypeMask.Log);
            SetTypeState("warning", LogTypeMask.Warning);
            SetTypeState("error", LogTypeMask.Error);
            SetTypeState("exception", LogTypeMask.Exception);
            SetTypeState("assert", LogTypeMask.Assert);
        }

        /// <summary>更新单个按钮的选中样式。</summary>
        private void SetTypeState(string name, LogTypeMask type)
        {
            var button = _summary.Q<Button>("filter-" + name);
            button.EnableInClassList("selected", (_selectedTypes & type) == type);
        }

        /// <summary>按过滤条件重建可见快照列表。</summary>
        private void BuildVisibleSnapshots()
        {
            _visibleSnapshots.Clear();
            int snapshotCount = _snapshots.Count;

            for (int index = 0; index < snapshotCount; index++)
            {
                LoggerSnapshot snapshot = _snapshots[index];

                if (!MatchesFilter(snapshot))
                {
                    continue;
                }

                _visibleSnapshots.Add(snapshot);
            }
        }

        /// <summary>判断日志是否满足全部过滤条件。</summary>
        private bool MatchesFilter(LoggerSnapshot snapshot)
        {
            if (snapshot.Level < _settings.MinLevel)
                return false;

            if ((_selectedTypes & (LogTypeMask)(1 << (int)snapshot.LogType)) == 0)
                return false;

            if (!string.IsNullOrEmpty(_settings.TagFilter) && !Contains(snapshot.Tag, _settings.TagFilter))
                return false;

            if (string.IsNullOrEmpty(_settings.TextFilter))
                return true;

            if (Contains(snapshot.Message, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Tag, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Source.FileName, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Source.MethodName, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Source.NamespaceName, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Source.TypeName, _settings.TextFilter))
                return true;

            if (Contains(snapshot.Source.BlockId, _settings.TextFilter))
                return true;

            return false;
        }

        /// <summary>判断文本是否包含过滤词。</summary>
        private static bool Contains(string value, string filter)
        {
            return (value ?? string.Empty).IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>按堆叠和排序设置重建平面模式行数据。</summary>
        private void BuildFlatItems()
        {
            _flatItems.Clear();
            _stackMap.Clear();
            int visibleCount = _visibleSnapshots.Count;

            for (int index = 0; index < visibleCount; index++)
            {
                LoggerSnapshot snapshot = _visibleSnapshots[index];

                if (!_settings.Stacking)
                {
                    _flatItems.Add(new LoggerStackEntry(snapshot, index));
                    continue;
                }

                LoggerStackKey key = new LoggerStackKey(snapshot, _settings.StackKeyMode);

                if (_stackMap.TryGetValue(key, out LoggerStackEntry entry))
                {
                    entry.Append(snapshot, index);
                    continue;
                }

                LoggerStackEntry created = new LoggerStackEntry(snapshot, index);
                _stackMap.Add(key, created);
                _flatItems.Add(created);
            }

            if (_settings.Stacking)
            {
                _flatItems.Sort(CompareEntriesByLastIndex);
            }

            if (_settings.NewestFirst)
            {
                _flatItems.Reverse();
            }
        }

        /// <summary>按最近出现位置比较聚合项。</summary>
        private static int CompareEntriesByLastIndex(LoggerStackEntry left, LoggerStackEntry right)
        {
            return left.LastIndex.CompareTo(right.LastIndex);
        }

        /// <summary>重建树模型和可见树行。</summary>
        private void BuildTreeRows()
        {
            _tree.Build(_visibleSnapshots, _expansion);
            _treeRows.Clear();
            _tree.CollectRows(_treeRows);
        }

        /// <summary>全部展开或全部折叠树节点。</summary>
        private void SetAllExpanded(bool expanded)
        {
            _tree.SetAllExpanded(_expansion, expanded);
            _treeRows.Clear();
            _tree.CollectRows(_treeRows);
            _treeList.RefreshItems();
        }

        /// <summary>切换单个树节点的展开状态。</summary>
        private void ToggleNode(LoggerTreeNode node)
        {
            node.IsExpanded = !node.IsExpanded;
            _expansion[node.Key] = node.IsExpanded;
            _treeRows.Clear();
            _tree.CollectRows(_treeRows);
            _treeList.RefreshItems();
        }

        /// <summary>刷新统计条上的类型数量和可见数量。</summary>
        private void UpdateSummary()
        {
            int logCount = 0;
            int warningCount = 0;
            int errorCount = 0;
            int exceptionCount = 0;
            int assertCount = 0;
            int snapshotCount = _snapshots.Count;

            for (int index = 0; index < snapshotCount; index++)
            {
                LoggerSnapshot snapshot = _snapshots[index];

                switch (snapshot.LogType)
                {
                    case LogType.Warning:
                        warningCount++;
                        break;
                    case LogType.Error:
                        errorCount++;
                        break;
                    case LogType.Exception:
                        exceptionCount++;
                        break;
                    case LogType.Assert:
                        assertCount++;
                        break;
                    default:
                        logCount++;
                        break;
                }
            }

            _countAll.text = snapshotCount.ToString("n0");
            _countLog.text = logCount.ToString("n0");
            _countWarning.text = warningCount.ToString("n0");
            _countError.text = errorCount.ToString("n0");
            _countException.text = exceptionCount.ToString("n0");
            _countAssert.text = assertCount.ToString("n0");
            _summary.EnableInClassList("with-assert", assertCount > 0);
            _summaryVisible.text = $"可见 {_visibleSnapshots.Count:n0} / 总计 {snapshotCount:n0}";
        }

        /// <summary>刷新运行状态标签和状态栏。</summary>
        private void UpdateStatus(bool hierarchyMode)
        {
            bool playing = EditorApplication.isPlaying;
            _stateLabel.text = _paused ? "●  已暂停" : playing ? "●  播放中" : "●  编辑模式";
            _stateLabel.EnableInClassList("state-paused", _paused);
            _stateLabel.EnableInClassList("state-playing", !_paused && playing);
            _statusHistory.text = $"运行时历史 {TDebug.HistoryCount:n0} / {TDebug.HistoryCapacity:n0}";
            _statusDropped.text = $"丢弃 {TDebug.DroppedLogCount:n0}";
            _statusPending.text = $"待处理 {TDebug.PendingCount:n0}";
            _statusPaused.text = _paused ? $"已暂停，缓存 {_pausedSnapshots.Count:n0} 条" : _statusNotice;

            string modeText = hierarchyMode ? "树状模式" : "Unity 模式";
            string stackText = hierarchyMode || _settings.Stacking ? "堆叠开" : "堆叠关";
            string sortText = hierarchyMode ? "按来源分组" : _settings.NewestFirst ? NewestFirstChoice : OldestFirstChoice;
            _statusMode.text = $"{modeText} · {stackText} · {sortText}";
        }

        /// <summary>刷新空状态提示。</summary>
        private void UpdateEmptyState()
        {
            bool empty = _visibleSnapshots.Count == 0;
            _emptyState.EnableInClassList("hidden", !empty);

            if (!empty)
            {
                return;
            }

            if (_snapshots.Count == 0)
            {
                _emptyTitle.text = "暂无日志";
                _emptyDescription.text = "运行项目或点击上方“发送自检日志”，在这里查看输出。";
                return;
            }

            _emptyTitle.text = "没有匹配的日志";
            _emptyDescription.text = "调整最低级别、Tag、日志类型或搜索词后再试。";
        }

        /// <summary>数据刷新后按快照内容恢复列表选中项。</summary>
        private void RestoreSelection(bool hierarchyMode)
        {
            if (!_hasSelection || _selectedEntry == null)
            {
                return;
            }

            if (hierarchyMode)
            {
                int rowIndex = FindTreeRowIndex(_selectedSnapshot);
                SetSelectionWithoutNotify(_treeList, rowIndex);
                return;
            }

            int itemIndex = FindFlatItemIndex(_selectedSnapshot);
            SetSelectionWithoutNotify(_flatList, itemIndex);
        }

        /// <summary>查找快照在平面列表中的下标。</summary>
        private int FindFlatItemIndex(LoggerSnapshot snapshot)
        {
            int itemCount = _flatItems.Count;

            for (int index = 0; index < itemCount; index++)
            {
                if (IsSameSnapshot(_flatItems[index].Latest, snapshot))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>查找快照在树行中的下标。</summary>
        private int FindTreeRowIndex(LoggerSnapshot snapshot)
        {
            int rowCount = _treeRows.Count;

            for (int index = 0; index < rowCount; index++)
            {
                TDebugTreeRow row = _treeRows[index];

                if (row.Entry == null)
                {
                    continue;
                }

                if (IsSameSnapshot(row.Entry.Latest, snapshot))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>判断两个快照是否来自同一次日志。</summary>
        private static bool IsSameSnapshot(LoggerSnapshot left, LoggerSnapshot right)
        {
            if (left.Frame != right.Frame)
                return false;

            if (left.Time != right.Time)
                return false;

            return string.Equals(left.Message, right.Message, StringComparison.Ordinal);
        }

        /// <summary>不触发回调地设置列表选中项。</summary>
        private void SetSelectionWithoutNotify(ListView list, int index)
        {
            _selectionBuffer.Clear();

            if (index >= 0)
            {
                _selectionBuffer.Add(index);
            }

            list.SetSelectionWithoutNotify(_selectionBuffer);
        }

        /// <summary>自动滚动到最新日志位置，仅平面模式生效。</summary>
        private void ScrollToLatest(bool hierarchyMode)
        {
            if (hierarchyMode || _paused || !_settings.AutoScroll || _flatItems.Count == 0)
            {
                return;
            }

            int targetIndex = _settings.NewestFirst ? 0 : _flatItems.Count - 1;
            _flatList.schedule.Execute(() =>
            {
                if (_flatItems.Count == 0)
                {
                    return;
                }

                int clampedIndex = Mathf.Clamp(targetIndex, 0, _flatItems.Count - 1);
                _flatList.ScrollToItem(clampedIndex);
            });
        }

        /// <summary>创建平面日志行实例。</summary>
        private VisualElement MakeLogRow()
        {
            return _logRowAsset.CloneTree();
        }

        /// <summary>创建树节点行实例，并注册一次展开按钮回调。</summary>
        private VisualElement MakeTreeRow()
        {
            TemplateContainer row = _treeRowAsset.CloneTree();
            Button expandButton = row.Q<Button>("expand-button");
            expandButton.clicked += () => OnExpandButtonClicked(expandButton);
            return row;
        }

        /// <summary>处理树行展开按钮点击。</summary>
        private void OnExpandButtonClicked(Button button)
        {
            if (!(button.userData is TDebugTreeRow row))
            {
                return;
            }

            if (row.Node == null || row.Entry != null)
            {
                return;
            }

            ToggleNode(row.Node);
        }

        /// <summary>绑定平面日志行内容。</summary>
        private void BindFlatRow(VisualElement element, int index)
        {
            if (index < 0 || index >= _flatItems.Count)
            {
                return;
            }

            LoggerStackEntry entry = _flatItems[index];
            LoggerSnapshot snapshot = entry.Latest;
            Label typeLabel = element.Q<Label>("log-type-label");
            Label levelLabel = element.Q<Label>("level-label");
            Label tagLabel = element.Q<Label>("tag-label");
            Label messageLabel = element.Q<Label>("message-label");
            Label sourceLabel = element.Q<Label>("source-label");
            Label countLabel = element.Q<Label>("count-label");
            Label frameLabel = element.Q<Label>("frame-label");
            Label timeLabel = element.Q<Label>("time-label");

            typeLabel.text = FormatLogType(snapshot.LogType);
            ApplyLogTypeClasses(element, snapshot.LogType);
            levelLabel.text = $"Lv{snapshot.Level}";
            tagLabel.text = string.IsNullOrEmpty(snapshot.Tag) ? "无标签" : snapshot.Tag;
            tagLabel.tooltip = tagLabel.text;
            messageLabel.text = snapshot.Message;
            messageLabel.tooltip = snapshot.Message;
            sourceLabel.text = FormatSourceShort(snapshot.Source);
            sourceLabel.tooltip = FormatSourceLong(snapshot.Source);
            countLabel.text = entry.Count > 1 ? $"×{entry.Count:n0}" : string.Empty;
            frameLabel.text = $"F{snapshot.Frame}";
            timeLabel.text = $"{snapshot.Time:F2}s";
        }

        /// <summary>绑定树节点行或日志叶子行内容。</summary>
        private void BindTreeRow(VisualElement element, int index)
        {
            if (index < 0 || index >= _treeRows.Count)
            {
                return;
            }

            TDebugTreeRow row = _treeRows[index];
            Button expandButton = element.Q<Button>("expand-button");
            Label iconLabel = element.Q<Label>("node-icon");
            Label nameLabel = element.Q<Label>("node-name-label");
            Label typeLabel = element.Q<Label>("node-type-label");
            Label countLabel = element.Q<Label>("node-count-label");
            int depth = Mathf.Clamp(row.Depth, 0, MaxIndentDepth);

            for (int indent = 0; indent <= MaxIndentDepth; indent++)
            {
                element.EnableInClassList($"depth-{indent}", indent == depth);
            }

            expandButton.userData = row;
            element.EnableInClassList("leaf-row", row.Entry != null);

            if (row.Entry != null)
            {
                LoggerSnapshot snapshot = row.Entry.Latest;
                ClearNodeClasses(iconLabel);
                iconLabel.text = FormatLogTypeShort(snapshot.LogType);
                ApplyLogTypeClasses(element, snapshot.LogType);
                nameLabel.text = snapshot.Message;
                nameLabel.tooltip = snapshot.Message;
                Label tagLabel = element.Q<Label>("node-tag");
                tagLabel.text = string.IsNullOrEmpty(snapshot.Tag) ? "无标签" : snapshot.Tag;
                tagLabel.tooltip = tagLabel.text;
                element.Q<Label>("node-level").text = $"Lv.{snapshot.Level}";
                element.Q<Label>("node-frame").text = $"F {snapshot.Frame}";
                countLabel.text = $"×{row.Entry.Count:n0}";
                return;
            }

            expandButton.EnableInClassList("expanded", row.Node.IsExpanded);
            ClearLogTypeClasses(element);
            ApplyNodeClasses(iconLabel, row.Node.NodeType);
            iconLabel.text = FormatNodeIcon(row.Node.NodeType);
            nameLabel.text = row.Node.DisplayName;
            nameLabel.tooltip = row.Node.DisplayName;
            typeLabel.text = FormatNodeType(row.Node.NodeType);
            countLabel.text = $"({row.Node.TotalCount:n0})";
        }

        /// <summary>统一设置行内图标、类型标签或详情图标的日志类型样式。</summary>
        private static void ApplyLogTypeClasses(VisualElement element, LogType logType)
        {
            element.EnableInClassList("log-type-log", logType == LogType.Log);
            element.EnableInClassList("log-type-warning", logType == LogType.Warning);
            element.EnableInClassList("log-type-error", logType == LogType.Error);
            element.EnableInClassList("log-type-exception", logType == LogType.Exception);
            element.EnableInClassList("log-type-assert", logType == LogType.Assert);
        }

        /// <summary>清除日志类型样式。</summary>
        private static void ClearLogTypeClasses(VisualElement element)
        {
            element.EnableInClassList("log-type-log", false);
            element.EnableInClassList("log-type-warning", false);
            element.EnableInClassList("log-type-error", false);
            element.EnableInClassList("log-type-exception", false);
            element.EnableInClassList("log-type-assert", false);
        }

        /// <summary>给树节点图标附加节点类型样式。</summary>
        private static void ApplyNodeClasses(VisualElement element, LoggerNodeType nodeType)
        {
            ClearNodeClasses(element);
            element.EnableInClassList("node-namespace", nodeType == LoggerNodeType.Namespace);
            element.EnableInClassList("node-type", nodeType == LoggerNodeType.Type);
            element.EnableInClassList("node-method", nodeType == LoggerNodeType.Method);
            element.EnableInClassList("node-block", nodeType == LoggerNodeType.CodeBlock);
        }

        /// <summary>清除树节点类型样式。</summary>
        private static void ClearNodeClasses(VisualElement element)
        {
            element.EnableInClassList("node-namespace", false);
            element.EnableInClassList("node-type", false);
            element.EnableInClassList("node-method", false);
            element.EnableInClassList("node-block", false);
        }

        /// <summary>格式化日志类型全称。</summary>
        private static string FormatLogType(LogType logType)
        {
            switch (logType)
            {
                case LogType.Warning:
                    return "WARNING";
                case LogType.Error:
                    return "ERROR";
                case LogType.Exception:
                    return "EXCEPTION";
                case LogType.Assert:
                    return "ASSERT";
                default:
                    return "LOG";
            }
        }

        /// <summary>格式化日志类型简称。</summary>
        private static string FormatLogTypeShort(LogType logType)
        {
            switch (logType)
            {
                case LogType.Warning:
                    return "WARN";
                case LogType.Error:
                    return "ERR";
                case LogType.Exception:
                    return "EXC";
                case LogType.Assert:
                    return "AST";
                default:
                    return "LOG";
            }
        }

        /// <summary>格式化节点图标字符。</summary>
        private static string FormatNodeIcon(LoggerNodeType nodeType)
        {
            switch (nodeType)
            {
                case LoggerNodeType.Namespace:
                    return "N";
                case LoggerNodeType.Type:
                    return "C";
                case LoggerNodeType.Method:
                    return "M";
                case LoggerNodeType.CodeBlock:
                    return "B";
                default:
                    return "·";
            }
        }

        /// <summary>格式化节点类型说明。</summary>
        private static string FormatNodeType(LoggerNodeType nodeType)
        {
            switch (nodeType)
            {
                case LoggerNodeType.Namespace:
                    return "命名空间 / 目录";
                case LoggerNodeType.Type:
                    return "类型 / 文件";
                case LoggerNodeType.Method:
                    return "方法";
                case LoggerNodeType.CodeBlock:
                    return "代码块";
                default:
                    return "根";
            }
        }

        /// <summary>格式化行内使用的简短来源文本。</summary>
        private static string FormatSourceShort(LoggerSourceInfo source)
        {
            string method = string.IsNullOrEmpty(source.MethodName) ? string.Empty : $" · {source.MethodName}()";

            if (string.IsNullOrEmpty(source.FileName))
            {
                return string.IsNullOrEmpty(method) ? "Runtime" : method.TrimStart(' ', '·');
            }

            return $"{source.FileName}:{source.LineNumber}{method}";
        }

        /// <summary>格式化详情面板使用的完整来源文本。</summary>
        private static string FormatSourceLong(LoggerSourceInfo source)
        {
            string file = string.IsNullOrEmpty(source.FilePath) ? "（无文件）" : $"{source.FilePath}:{source.LineNumber}";
            string method = string.IsNullOrEmpty(source.MethodName) ? "（未知方法）" : source.MethodName;
            string block = string.IsNullOrEmpty(source.BlockId) ? "（未知位置）" : source.BlockId;
            string type = string.IsNullOrEmpty(source.TypeName) ? string.Empty : $" · 类型 {source.TypeName}";
            string namespaceName = string.IsNullOrEmpty(source.NamespaceName) ? string.Empty : $" · 命名空间 {source.NamespaceName}";
            return $"来源 {file} · 方法 {method} · 代码块 {block}{type}{namespaceName}";
        }

        /// <summary>处理平面列表选中事件。</summary>
        private void OnFlatSelectionChanged(IEnumerable<object> selection)
        {
            foreach (object item in selection)
            {
                if (item is LoggerStackEntry entry)
                {
                    ShowEntryDetail(entry);
                }

                return;
            }
        }

        /// <summary>处理树状列表选中事件。</summary>
        private void OnTreeSelectionChanged(IEnumerable<object> selection)
        {
            foreach (object item in selection)
            {
                if (!(item is TDebugTreeRow row))
                {
                    return;
                }

                if (row.Entry != null)
                {
                    ShowEntryDetail(row.Entry);
                    return;
                }

                ShowNodeDetail(row.Node);
                return;
            }
        }

        /// <summary>显示日志聚合项详情。</summary>
        private void ShowEntryDetail(LoggerStackEntry entry)
        {
            LoggerSnapshot snapshot = entry.Latest;
            _hasSelection = true;
            _selectedEntry = entry;
            _selectedSnapshot = snapshot;
            ResetDetailView(false, snapshot.LogType);
            _detailMessage.text = snapshot.Message;
            string tag = string.IsNullOrEmpty(snapshot.Tag) ? "无标签" : snapshot.Tag;
            _detailMeta.text = $"类型  {snapshot.LogType}    |    级别  Lv.{snapshot.Level}    |    Tag  {tag}" +
                $"    |    帧  {snapshot.Frame}    |    时间  {snapshot.Time:F3}s";
            _detailSource.text = FormatSourceLong(snapshot.Source);

            if (entry.Count > 1)
            {
                _detailCount.text = $"堆叠 ×{entry.Count:n0} · 首帧 {entry.FirstFrame} → 末帧 {entry.LastFrame} · 首次 {entry.FirstTime:F3}s → 最近 {entry.LastTime:F3}s";
            }
            else
            {
                _detailCount.text = "单条日志";
            }

            _copyText = BuildCopyText(entry);
            _copyButton.SetEnabled(true);
            _openSourceButton.SetEnabled(!string.IsNullOrEmpty(snapshot.Source.FilePath) && File.Exists(snapshot.Source.FilePath));
            _pingButton.SetEnabled(snapshot.Context != null);
        }

        /// <summary>显示树节点详情。</summary>
        private void ShowNodeDetail(LoggerTreeNode node)
        {
            _hasSelection = false;
            _selectedEntry = null;
            _selectedSnapshot = default;
            ResetDetailView(false);
            _detailMessage.text = node.DisplayName;
            _detailMeta.text = $"节点类型 {FormatNodeType(node.NodeType)} · 层级 {node.Depth} · 日志 {node.TotalCount:n0} 条";
            _detailSource.text = $"子节点 {node.Children.Count:n0} 个 · 聚合项 {node.Entries.Count:n0} 个";
            _detailCount.text = node.IsExpanded ? "已展开" : "已折叠，点击左侧箭头展开";
            _copyText = $"{FormatNodeType(node.NodeType)} {node.DisplayName} · 日志 {node.TotalCount:n0} 条";
            _copyButton.SetEnabled(true);
            _openSourceButton.SetEnabled(false);
            _pingButton.SetEnabled(false);
        }

        /// <summary>切换详情时回到顶部，仅在选中日志时显示对应类型图标。</summary>
        private void ResetDetailView(bool idle, LogType? logType = null)
        {
            _detailScroll.scrollOffset = Vector2.zero;
            _detailPanel.EnableInClassList("idle", idle);
            _detailIcon.EnableInClassList("hidden", !logType.HasValue);
            if (logType.HasValue)
                ApplyLogTypeClasses(_detailIcon, logType.Value);
        }

        /// <summary>清空详情面板。</summary>
        private void ClearDetail()
        {
            _hasSelection = false;
            _selectedEntry = null;
            _selectedSnapshot = default;
            _copyText = string.Empty;
            ResetDetailView(true);
            _detailMessage.text = NoSelectionText;
            _detailMeta.text = string.Empty;
            _detailSource.text = string.Empty;
            _detailCount.text = string.Empty;
            _copyButton.SetEnabled(false);
            _openSourceButton.SetEnabled(false);
            _pingButton.SetEnabled(false);
        }

        /// <summary>生成聚合项的复制文本。</summary>
        private static string BuildCopyText(LoggerStackEntry entry)
        {
            LoggerSnapshot snapshot = entry.Latest;
            string tag = string.IsNullOrEmpty(snapshot.Tag) ? "无标签" : snapshot.Tag;
            string header = $"[{snapshot.LogType}][Lv{snapshot.Level}][{tag}] {snapshot.Message}";
            string source = FormatSourceLong(snapshot.Source);
            string count = entry.Count > 1 ? $"堆叠 ×{entry.Count}" : "单条";
            return $"{header}\n{source}\n帧 {snapshot.Frame} · 时间 {snapshot.Time:F3}s · {count}";
        }

        /// <summary>复制详情文本到系统剪贴板。</summary>
        private void CopyDetail()
        {
            if (string.IsNullOrEmpty(_copyText))
            {
                return;
            }

            EditorGUIUtility.systemCopyBuffer = _copyText;
        }

        /// <summary>在外部编辑器中打开选中日志的源码位置。</summary>
        private void OpenSelectedSource()
        {
            if (!_hasSelection)
            {
                return;
            }

            string filePath = _selectedSnapshot.Source.FilePath;

            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
            {
                return;
            }

            InternalEditorUtility.OpenFileAtLineExternal(filePath, _selectedSnapshot.Source.LineNumber);
        }

        /// <summary>在场景或资源中定位选中日志的上下文对象。</summary>
        private void PingSelectedContext()
        {
            if (!_hasSelection)
            {
                return;
            }

            UnityEngine.Object context = _selectedSnapshot.Context;

            if (context == null)
            {
                return;
            }

            Selection.activeObject = context;
            EditorGUIUtility.PingObject(context);
        }

        /// <summary>把模式选项文本解析为显示模式。</summary>
        private static TDebugDisplayMode ParseDisplayMode(string value)
        {
            return value == HierarchyModeChoice ? TDebugDisplayMode.Hierarchy : TDebugDisplayMode.Unity;
        }

        /// <summary>把堆叠键选项文本解析为堆叠键策略。</summary>
        private static StackKeyMode ParseStackKeyMode(string value)
        {
            if (value == StackKeyMessageChoice)
            {
                return StackKeyMode.MessageOnly;
            }

            if (value == StackKeySourceChoice)
            {
                return StackKeyMode.MessageAndSource;
            }

            return StackKeyMode.MessageAndType;
        }

        /// <summary>把堆叠键策略格式化为选项文本。</summary>
        private static string FormatStackKeyMode(StackKeyMode mode)
        {
            switch (mode)
            {
                case StackKeyMode.MessageOnly:
                    return StackKeyMessageChoice;
                case StackKeyMode.MessageAndSource:
                    return StackKeySourceChoice;
                default:
                    return StackKeyTypeChoice;
            }
        }
    }
}
