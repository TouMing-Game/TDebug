# TDebug

TDebug 是 Unity 的结构化日志插件。通过 `Window → TDebug` 打开日志窗口，可查看、筛选和导出日志。

## 安装

需要 Unity 6.3 或更高版本，以及已加入 PATH 的 Git。在 Unity 中打开 `Window → Package Management → Package Manager`，从 `+` 菜单选择 **Install package from git URL**，输入以下地址。

```text
https://github.com/TouMing-Game/TDebug.git#v0.1.1
```

`#v0.1.1` 锁定发行版本。升级时将地址末尾的标签改为目标版本。若项目已经在 `Assets` 中安装了 TDebug，迁移前请先提交或备份，再移除旧副本，避免重复的程序集和资源 GUID。

可以打开插件目录下的 `Samples/TDebugLogSample.unity`，进入播放模式观察各类示例日志。

```csharp
TDebug.TDebug.Log("游戏已启动");
TDebug.TDebug.LogWarning("配置缺失，使用默认值");
```

## 从 GoHome 发布

在 GoHome 的 `GoHome/Assets/Plugins/TDebug` 内继续开发、验证并提交。GoHome 直接加载该目录；GitHub 的 `main` 通过以下命令从此目录导出。

1. 在插件目录的 `package.json` 中更新版本，按需同步调整本页的安装示例，再把改动提交到 GoHome。
2. 从 GoHome 仓库根目录运行以下命令，将示例版本号改为本次版本。发行标签应指向拆分后的插件提交。

```powershell
$repo = 'https://github.com/TouMing-Game/TDebug.git'
$tag = 'v0.1.2'
$releaseCommit = git subtree split --prefix=GoHome/Assets/Plugins/TDebug
if ($LASTEXITCODE -ne 0) {
    throw 'TDebug 子树拆分失败'
}
git push --atomic $repo "${releaseCommit}:refs/heads/main" "${releaseCommit}:refs/tags/$tag"
```

外部修改先合入 GoHome 的插件目录，随后随下一版子树一起发布。
