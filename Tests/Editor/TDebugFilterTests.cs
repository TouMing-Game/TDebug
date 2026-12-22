using NUnit.Framework;
using TDebug.Editor;

namespace TDebug.Tests
{
    public sealed class TDebugFilterTests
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
    }
}
