using UnityEngine.UIElements;

namespace TDebug.Editor
{
    /// <summary>窗口与本机服务之间的显式绑定。</summary>
    public sealed partial class TDebugWindow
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

        /// <summary>窗口和远程请求共用相同的暂停处理。</summary>
        internal void ChangePause(bool paused)
        {
            if (_paused != paused)
                SetPaused(paused);
            SyncSwitches();
        }

        /// <summary>绑定 UXML 中的本机服务控制区。</summary>
        private static void BindAi(VisualElement root)
        {
            var panel = root.Q<VisualElement>("ai-panel");
            var expand = panel.Q<Button>("ai-expand");
            var body = panel.Q<VisualElement>("ai-body");
            var state = panel.Q<Label>("ai-state");
            var access = panel.Q<Label>("ai-access");
            var notice = panel.Q<Label>("ai-notice");
            const string foldKey = "TDebug.AI.Collapsed";
            bool collapsed = UnityEditor.SessionState.GetBool(foldKey, false);
            var port = panel.Q<IntegerField>("ai-port");
            var protect = panel.Q<TDebugSwitch>("ai-protect");
            var auto = panel.Q<TDebugSwitch>("ai-auto");
            var control = panel.Q<TDebugSwitch>("ai-control");
            var start = panel.Q<Button>("ai-start");
            var copy = panel.Q<Button>("ai-copy");
            var mcp = panel.Q<Button>("ai-mcp");
            var token = panel.Q<Button>("ai-token");
            var url = panel.Q<Label>("ai-url");
            var warning = panel.Q<Label>("ai-warning");
            expand.clicked += () =>
            {
                collapsed = !collapsed;
                UnityEditor.SessionState.SetBool(foldKey, collapsed);
                Refresh();
            };
            port.value = TDebugServer.Port;
            auto.SetValueWithoutNotify(TDebugServer.Auto);
            protect.SetValueWithoutNotify(TDebugServer.Protected);
            auto.valueChanged += value => TDebugServer.Auto = value;
            control.valueChanged += value =>
            {
                TDebugServer.Control = value && TDebugServer.Running;
                Refresh();
            };
            start.clicked += () =>
            {
                if (TDebugServer.Running)
                    TDebugServer.Stop();
                else
                    TDebugServer.Start(port.value, protect.value);
                Refresh();
            };
            copy.clicked += () => UnityEditor.EditorGUIUtility.systemCopyBuffer = TDebugServer.Url;
            mcp.clicked += () => UnityEditor.EditorGUIUtility.systemCopyBuffer = TDebugServer.Url + "mcp";
            token.clicked += TDebugServer.CopyToken;

            // 折叠后仍然显示服务权限和最近一次调用。
            void Refresh()
            {
                bool running = TDebugServer.Running;
                body.style.display = collapsed ? DisplayStyle.None : DisplayStyle.Flex;
                expand.text = collapsed ? "▶  AI 接入" : "▼  AI 接入";
                state.text = running ? "●  运行中" : "●  已停止";
                state.EnableInClassList("online", running);
                access.text = TDebugServer.Control ? "允许控制" : "只读";
                access.style.display = running ? DisplayStyle.Flex : DisplayStyle.None;
                access.EnableInClassList("online", TDebugServer.Control);
                string message = TDebugServer.Notice;
                notice.text = running && message != "就绪" ? "最近调用  " + message : message;
                notice.tooltip = message;
                if (running)
                {
                    port.SetValueWithoutNotify(TDebugServer.Port);
                    protect.SetValueWithoutNotify(TDebugServer.Protected);
                }
                url.text = $"{TDebugServer.Project}    http://127.0.0.1:{port.value}/";
                start.text = running ? "停止服务" : "启动服务";
                port.SetEnabled(!running);
                protect.SetEnabled(!running);
                control.SetEnabled(running);
                control.SetValueWithoutNotify(TDebugServer.Control);
                copy.SetEnabled(running);
                mcp.SetEnabled(running);
                token.SetEnabled(running && TDebugServer.Protected);
                warning.EnableInClassList("status-warn", !protect.value);
                warning.text = protect.value ? "令牌保护已选中，停止服务会撤销令牌" : "未启用令牌，本机程序可读日志，授权后可控制";
                warning.tooltip = warning.text;
            }

            Refresh();
            panel.schedule
                .Execute(Refresh)
                .Every(500);
        }
    }
}
