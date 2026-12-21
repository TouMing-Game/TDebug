using System;
using UnityEngine;

namespace TDebug.Samples
{
    /// <summary>演示生产代码如何持续生成可导出的 TDebug 日志。</summary>
    public sealed class TDebugLogSample : MonoBehaviour
    {
        /// <summary>两次生产日志之间的间隔，单位秒。</summary>
        [SerializeField]
        private float _intervalSeconds = 1.5f;

        /// <summary>是否在场景启动时生成一组完整日志。</summary>
        [SerializeField]
        private bool _emitOnStart = true;

        /// <summary>距离下一条生产日志的累计时间，单位秒。</summary>
        private float _elapsed;

        /// <summary>已生成的生产日志序号。</summary>
        private int _sequence;

        /// <summary>场景启动时输出各类示例日志。</summary>
        private void Start()
        {
            if (!_emitOnStart)
            {
                return;
            }

            EmitStartupLogs();
        }

        /// <summary>按配置间隔生成模拟生产日志。</summary>
        private void Update()
        {
            _elapsed += Time.deltaTime;

            if (_elapsed < Mathf.Max(0.1f, _intervalSeconds))
            {
                return;
            }

            _elapsed = 0f;
            EmitProductionLog();
        }

        /// <summary>通过 Inspector 上下文菜单立即生成一组示例日志。</summary>
        [ContextMenu("生成 TDebug 示例日志")]
        private void EmitSampleLogs()
        {
            EmitStartupLogs();
            EmitProductionLog();
        }

        /// <summary>输出启动阶段的普通、警告、错误和异常日志。</summary>
        private void EmitStartupLogs()
        {
            TDebug.Log("TDebug sample 已启动", this)
                .SetTag("Sample")
                .SetLevel(1)
                .SetBlock("Startup");
            TDebug.LogWarning("TDebug sample 正在使用模拟生产数据", this)
                .SetTag("Sample")
                .SetLevel(2)
                .SetBlock("Startup");
            TDebug.LogError("TDebug sample 模拟一次可观测错误", this)
                .SetTag("Sample")
                .SetLevel(3)
                .SetBlock("Startup");
            TDebug.LogException(new InvalidOperationException("TDebug sample 模拟异常"), this)
                .SetTag("Sample")
                .SetLevel(4)
                .SetBlock("Startup");
        }

        /// <summary>输出一条带序号的生产日志，并周期性生成警告。</summary>
        private void EmitProductionLog()
        {
            _sequence++;
            TDebug.Log($"生产日志事件 {_sequence:000}", this)
                .SetTag("Production")
                .SetLevel(1)
                .SetBlock("Tick");

            if (_sequence % 4 != 0)
            {
                return;
            }

            TDebug.LogWarning($"生产日志事件 {_sequence:000} 触发采样告警", this)
                .SetTag("Production")
                .SetLevel(2)
                .SetBlock("TickWarning");
        }
    }
}
