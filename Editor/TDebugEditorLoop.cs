using UnityEditor;

namespace TDebug.Editor
{
    /// <summary>在编辑器模式下按帧提交 TDebug 待处理日志，让窗口在未播放时也能实时显示。</summary>
    [InitializeOnLoad]
    internal static class TDebugEditorLoop
    {
        /// <summary>注册编辑器更新回调。</summary>
        static TDebugEditorLoop()
        {
            EditorApplication.update += FlushPendingLogs;
        }

        /// <summary>存在待处理日志时立即提交。</summary>
        private static void FlushPendingLogs()
        {
            if (TDebug.PendingCount <= 0)
            {
                return;
            }

            TDebug.FlushNow();
        }
    }
}
