using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TDebug.Editor;

namespace TDebug.Tests
{
    /// <summary>验证从运行时到 AI 查询的完整历史语义。</summary>
    public sealed class TDebugAiTests
    {
        /// <summary>验证旧版单选设置、全关和多选配置的兼容性。</summary>
        [Test]
        public void TypeFiltersPreserveLegacyAndCombinedSettings()
        {
            Assert.AreEqual(TDebugWindow.LogTypeMask.All, TDebugWindow.ParseTypes("全部类型"));
            Assert.AreEqual(TDebugWindow.LogTypeMask.Error, TDebugWindow.ParseTypes("Error"));
            Assert.AreEqual(TDebugWindow.LogTypeMask.None, TDebugWindow.ParseTypes("None"));
            var selected = TDebugWindow.LogTypeMask.Warning | TDebugWindow.LogTypeMask.Exception;
            Assert.AreEqual(selected, TDebugWindow.ParseTypes(selected.ToString()));
        }

        /// <summary>测试前的采集开关。</summary>
        private bool _enabled;
        /// <summary>测试前的转发设置。</summary>
        private bool _forward;
        /// <summary>测试前的最低采集级别。</summary>
        private int _minimum;

        /// <summary>隔离测试产生的历史。</summary>
        [SetUp]
        public void Prepare()
        {
            _enabled = TDebug.Enabled;
            _forward = TDebug.ForwardToUnity;
            _minimum = TDebug.CaptureMinLevel;
            TDebug.Enabled = true;
            TDebug.ForwardToUnity = false;
            TDebug.CaptureMinLevel = 0;
            TDebug.ClearHistory();
        }

        /// <summary>恢复原来的全局开关。</summary>
        [TearDown]
        public void Restore()
        {
            TDebug.ClearHistory();
            TDebug.Enabled = _enabled;
            TDebug.ForwardToUnity = _forward;
            TDebug.CaptureMinLevel = _minimum;
        }

        /// <summary>同帧同消息在追加日志后翻页仍各自独立。</summary>
        [Test]
        public void PagesUseFrozenBoundsAndUniqueIds()
        {
            TDebug.Log("重复");
            TDebug.Log("重复");
            TDebug.FlushNow();
            var first = new TDebugHistory();
            JObject page = first.Read("tdebug_query", new JObject { ["limit"] = 1 });
            TDebug.Log("新增");
            TDebug.FlushNow();
            var second = new TDebugHistory();
            JObject next = second.Read("tdebug_query", new JObject { ["cursor"] = page["nextCursor"] });
            Assert.AreNotEqual((string)page["items"][0]["id"], (string)next["items"][0]["id"]);
            Assert.AreEqual(1, ((JArray)next["items"]).Count);
            JObject delta = second.Read("tdebug_query", new JObject { ["after"] = page["tailCursor"] });
            Assert.AreEqual("新增", (string)delta["items"][0]["message"]);
        }

        /// <summary>超过真实环形容量时应报告被覆盖的区间。</summary>
        [Test]
        public void RingOverflowReportsGapAndExpiredId()
        {
            string start = TDebug.HistoryGeneration + ":0";
            TDebug.Log("第一条");
            TDebug.FlushNow();
            int capacity = TDebug.HistoryCapacity;
            for (int i = 0; i < capacity; i++)
                TDebug.Log("覆盖");
            TDebug.FlushNow();
            var history = new TDebugHistory();
            JObject page = history.Read("tdebug_query", new JObject { ["after"] = start });
            Assert.IsTrue((bool)page["gap"]);
            Assert.AreEqual(1, (long)page["missingTo"]);
            var error = Assert.Throws<TDebugFault>(() => history.Read("tdebug_detail",
                new JObject { ["id"] = TDebug.HistoryGeneration + ":1" }));
            Assert.AreEqual("LOG_EXPIRED", error.Code);
        }

        /// <summary>清空后旧游标必须失效，低于阈值的记录不占用序号。</summary>
        [Test]
        public void CaptureThresholdAndResetAreDistinct()
        {
            string old = TDebug.HistoryGeneration + ":0";
            TDebug.CaptureMinLevel = 3;
            TDebug.Log("过滤")
                .SetLevel(1);
            TDebug.Log("保留")
                .SetLevel(3);
            TDebug.FlushNow();
            Assert.AreEqual(1, TDebug.HistoryWritten);
            TDebug.ClearHistory();
            var history = new TDebugHistory();
            var error = Assert.Throws<TDebugFault>(() => history.Read("tdebug_query", new JObject { ["after"] = old }));
            Assert.AreEqual("HISTORY_RESET", error.Code);
        }

        /// <summary>验证长消息的分页不会切断代理对，上下文不受查询标签限制。</summary>
        [Test]
        public void DetailPreservesUnicodeAndAdjacentLogs()
        {
            string message = new string('测', 8191) + "🌍完成";
            TDebug.Log("上下文")
                .SetTag("其他");
            TDebug.LogError(message)
                .SetTag("测试");
            TDebug.FlushNow();
            var history = new TDebugHistory();
            JObject result = history.Read("tdebug_summary", new JObject { ["tag"] = "测试" });
            Assert.AreEqual(1, (int)result["total"]);
            var args = new JObject { ["id"] = result["groups"][0]["firstId"] };
            JObject detail = history.Read("tdebug_detail", args);
            Assert.AreEqual("其他", (string)detail["context"][0]["tag"]);
            args["offset"] = detail["item"]["nextOffset"];
            JObject continuation = history.Read("tdebug_detail", args);
            Assert.AreEqual(message, (string)detail["item"]["message"] + (string)continuation["item"]["message"]);
        }

        /// <summary>拒绝伪造参数类型、错误分页上限以及空写请求。</summary>
        [Test]
        public void ToolValidationRejectsUnsafeArguments()
        {
            JObject args = TDebugTools.Target();
            args["expectInstanceId"] = "test";
            Assert.Throws<TDebugFault>(() => TDebugTools.Validate("tdebug_set_runtime", args));
            args["enabled"] = "true";
            Assert.Throws<TDebugFault>(() => TDebugTools.Validate("tdebug_set_runtime", args));
            args.Remove("enabled");
            args["limit"] = 101;
            Assert.Throws<TDebugFault>(() => TDebugTools.Validate("tdebug_query", args));
        }
    }
}
