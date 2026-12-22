# TDebug

TDebug 是 Unity 的结构化日志插件。它提供 C# 日志 API 和编辑器窗口，可以按级别、标签和消息筛选日志，按源码位置查看日志树，并导入或导出 `.tlog` 文件。

## 安装

需要 Unity 6.3 或更高版本，以及已加入 PATH 的 Git。在 Unity 中打开 `Window → Package Management → Package Manager`，从 `+` 菜单选择 **Install package from git URL**，输入以下地址。

```text
https://github.com/TouMing-Game/TDebug.git#v0.1.1
```

`#v0.1.1` 锁定发行版本。升级时将地址末尾的标签改为目标版本。若项目已经在 `Assets` 中安装了 TDebug，迁移前请先提交或备份，再移除旧副本，避免重复的程序集和资源 GUID。

## 使用

通过 `Window → TDebug` 打开日志窗口。在脚本中调用日志 API，即可在窗口中查看输出。

```csharp
TDebug.TDebug.Log("游戏已启动");
TDebug.TDebug.LogWarning("配置缺失，使用默认值");
```

在 Unity 的 Project 窗口中，打开 `Packages/TDebug/Samples/TDebugLogSample.unity`，进入播放模式即可观察示例日志。
