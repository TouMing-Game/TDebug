using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace TDebug.Tests
{
    /// <summary>验证 TDebug 日志文件和运行时快照生产流程。</summary>
    public sealed class TDebugLogTests
    {
        /// <summary>测试前保存的启用状态。</summary>
        private bool _enabled;

        /// <summary>测试前保存的 Unity 转发状态。</summary>
        private bool _forwardToUnity;

        /// <summary>测试前保存的捕获最低级别。</summary>
        private int _captureMinLevel;

        /// <summary>测试前保存的转发最低级别。</summary>
        private int _forwardMinLevel;

        /// <summary>保存全局状态并清空运行时历史。</summary>
        [SetUp]
        public void SetUp()
        {
            _enabled = TDebug.Enabled;
            _forwardToUnity = TDebug.ForwardToUnity;
            _captureMinLevel = TDebug.CaptureMinLevel;
            _forwardMinLevel = TDebug.ForwardMinLevel;
            TDebug.Enabled = true;
            TDebug.ForwardToUnity = false;
            TDebug.CaptureMinLevel = 0;
            TDebug.ClearHistory();
        }

        /// <summary>恢复全局状态并清空测试历史。</summary>
        [TearDown]
        public void TearDown()
        {
            TDebug.ClearHistory();
            TDebug.Enabled = _enabled;
            TDebug.ForwardToUnity = _forwardToUnity;
            TDebug.CaptureMinLevel = _captureMinLevel;
            TDebug.ForwardMinLevel = _forwardMinLevel;
        }

        /// <summary>验证结构化快照导出后可以完整导回。</summary>
        [Test]
        public void ExportAndImportPreservesStructuredSnapshot()
        {
            LoggerSourceInfo source = new LoggerSourceInfo(
                "TDebug.Samples",
                "TDebugLogSample",
                "EmitProductionLog",
                "Assets/Plugins/TDebug/Samples/TDebugLogSample.cs",
                88,
                "Tick");
            LoggerSnapshot original = new LoggerSnapshot(
                "生产日志事件 007",
                LogType.Warning,
                2,
                "Production",
                null,
                42,
                3.75d,
                source);
            List<LoggerSnapshot> sourceSnapshots = new List<LoggerSnapshot> { original };

            string content = TDebugLogSerializer.Export(sourceSnapshots);

            Assert.That(content, Does.StartWith(TDebugLogSerializer.Header));
            Assert.IsTrue(TDebugLogSerializer.TryImport(
                content,
                out List<LoggerSnapshot> importedSnapshots,
                out string message));
            Assert.That(message, Is.EqualTo("已导入 1 条日志。"));
            Assert.AreEqual(1, importedSnapshots.Count);
            Assert.AreEqual(original.Message, importedSnapshots[0].Message);
            Assert.AreEqual(original.LogType, importedSnapshots[0].LogType);
            Assert.AreEqual(original.Level, importedSnapshots[0].Level);
            Assert.AreEqual(original.Tag, importedSnapshots[0].Tag);
            Assert.AreEqual(original.Frame, importedSnapshots[0].Frame);
            Assert.AreEqual(original.Time, importedSnapshots[0].Time);
            Assert.AreEqual(original.Source.FilePath, importedSnapshots[0].Source.FilePath);
            Assert.AreEqual(original.Source.LineNumber, importedSnapshots[0].Source.LineNumber);
            Assert.AreEqual(original.Source.BlockId, importedSnapshots[0].Source.BlockId);
        }

        /// <summary>验证生产日志 API 会在 Flush 后生成历史快照。</summary>
        [Test]
        public void ProductionLogCallCreatesHistorySnapshot()
        {
            TDebug.Log("生产日志测试事件")
                .SetTag("ProductionTest")
                .SetLevel(3)
                .SetBlock("Test");

            Assert.AreEqual(1, TDebug.PendingCount);
            TDebug.FlushNow();

            Assert.AreEqual(1, TDebug.HistoryCount);
            LoggerSnapshot snapshot = TDebug.GetHistory(0);
            Assert.AreEqual("生产日志测试事件", snapshot.Message);
            Assert.AreEqual("ProductionTest", snapshot.Tag);
            Assert.AreEqual(3, snapshot.Level);
            Assert.AreEqual("Test", snapshot.Source.BlockId);
        }

        /// <summary>验证异常在历史和转发到 Unity Console 时都保持异常类型，并保留对象上下文。</summary>
        [Test]
        public void LogExceptionPreservesTypeAndContext()
        {
            TDebug.ForwardToUnity = true;
            TDebug.ForwardMinLevel = int.MinValue;
            var context = new GameObject("TDebug 日志上下文");
            try
            {
                var exception = new InvalidOperationException("TDebug exception forwarding");
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: TDebug exception forwarding");

                TDebug.LogException(exception, context);
                TDebug.FlushNow();

                LoggerSnapshot snapshot = TDebug.GetHistory(0);
                Assert.AreEqual(LogType.Exception, snapshot.LogType);
                Assert.AreSame(context, snapshot.Context);
                StringAssert.Contains(exception.Message, snapshot.Message);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(context);
            }
        }

        /// <summary>验证缺少版本头的文件不会被导入。</summary>
        [Test]
        public void ImportRejectsMissingVersionHeader()
        {
            bool imported = TDebugLogSerializer.TryImport(
                "{\"version\":1,\"message\":\"invalid\"}",
                out List<LoggerSnapshot> snapshots,
                out string message);

            Assert.IsFalse(imported);
            Assert.IsEmpty(snapshots);
            StringAssert.Contains("版本头", message);
        }
    }
}
