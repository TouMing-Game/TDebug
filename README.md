# TDebug

Unity 的结构化日志 API 和编辑器日志窗口。支持级别、标签和消息筛选、源码定位以及导入和导出 `.tlog`。

## 安装

需要 Unity 6.3 或更高版本，以及已加入 PATH 的 Git。打开 `Window → Package Management → Package Manager`，从 `+` 菜单选择 **Install package from git URL**。 输入以下地址。

```text
https://github.com/TouMing-Game/TDebug.git#v0.2.0
```

如果项目已有同一插件的 Assets 副本，迁移前请先备份，再移除旧副本，避免重复的程序集和资源 GUID。

## 使用

通过 `Window → TDebug` 打开日志窗口。在脚本中调用日志 API，即可在窗口中查看输出。

```csharp
TDebug.TDebug.Log("游戏已启动");
TDebug.TDebug.LogWarning("配置缺失，使用默认值");
```

在 Project 窗口打开 `Packages/TDebug/Samples/TDebugLogSample.unity`，进入播放模式可查看示例日志。

从 0.2.0 起，HTTP 和 MCP 接入由 [TQA](https://github.com/TouMing-Game/TQA) 提供。
