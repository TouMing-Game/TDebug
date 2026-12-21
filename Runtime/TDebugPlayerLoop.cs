using System;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.PlayerLoop;

namespace TDebug
{
    /// <summary>将 TDebug Flush 注册到 PostLateUpdate 尾部。</summary>
    internal static class TDebugPlayerLoop
    {
        /// <summary>是否已安装。</summary>
        private static bool _installed;
        /// <summary>重置静态状态。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _installed = false; TDebug.ResetRuntime(); }
        /// <summary>程序集加载后安装。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void InstallAfterAssembliesLoaded() { Install(); }
        /// <summary>安装 PlayerLoop 系统。</summary>
        internal static void Install()
        {
            if (_installed) return;
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            if (Contains(loop)) { _installed = true; return; }
            PlayerLoopSystem system = new PlayerLoopSystem { type = typeof(TDebugPlayerLoop), updateDelegate = Update };
            if (!Append(ref loop, system)) return;
            PlayerLoop.SetPlayerLoop(loop); _installed = true;
        }
        /// <summary>PlayerLoop 更新回调。</summary>
        private static void Update() { TDebug.FlushRuntime(); }
        /// <summary>检查系统是否已存在。</summary>
        private static bool Contains(PlayerLoopSystem root)
        {
            if (root.type == typeof(TDebugPlayerLoop)) return true;
            if (root.subSystemList == null) return false;
            for (int index = 0; index < root.subSystemList.Length; index++) if (Contains(root.subSystemList[index])) return true;
            return false;
        }
        /// <summary>递归追加到 PostLateUpdate。</summary>
        private static bool Append(ref PlayerLoopSystem root, PlayerLoopSystem system)
        {
            if (root.type == typeof(PostLateUpdate))
            {
                PlayerLoopSystem[] children = root.subSystemList ?? Array.Empty<PlayerLoopSystem>();
                PlayerLoopSystem[] expanded = new PlayerLoopSystem[children.Length + 1];
                Array.Copy(children, expanded, children.Length); expanded[children.Length] = system; root.subSystemList = expanded; return true;
            }
            if (root.subSystemList == null) return false;
            for (int index = 0; index < root.subSystemList.Length; index++)
            {
                PlayerLoopSystem child = root.subSystemList[index];
                if (Append(ref child, system)) { root.subSystemList[index] = child; return true; }
            }
            return false;
        }
    }
}
