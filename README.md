# Big Walk Assist

Big Walk 的本地探索助手，提供与 Rat Trainer 类似的**单文件 Windows EXE**，内置加载器与游戏组件。桌面窗口可安装、更新、卸载插件，并与游戏内 F6 面板同步设置。

当前版本 **0.2.0 测试版**，适配 Steam build **25723723**、Unity **6000.3.17f1**、metadata **39**。

**[下载单文件 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.2.0/BigWalkAssist-v0.2.0.exe)** · [发布说明及校验文件](https://github.com/Maons666/BigWalkAssist/releases/tag/v0.2.0)

安装与桌面同步已验证；真实地图位置、多人队友同步和角色移动手感仍需房间内验收。具体范围见 [验证记录](VALIDATION.md)。

## 功能

- 小地图：实时场景俯视图、缩放、朝向箭头；可关闭场景渲染以使用轻量雷达。
- 任务标记：读取游戏的奖励点坐标表和同步状态，区分未解锁、待收取、已收纳、隐藏和未知状态。可额外显示进度机关，并点击目标追踪。
- 队友：读取游戏玩家列表，每帧更新地图位置、距离和画面内姓名标签。超出地图范围时显示在地图边缘。
- 夜视：添加本地补光灯和独立曝光效果，关闭时停用；不改变游戏时间。
- 移动增强：步行、冲刺、蹲行、游泳速度 1–3 倍，跳跃力度 1–2.5 倍；仅作用于自己的角色，关闭或离开场景时恢复原参数。
- 自定义标记：瞄准打点，或打开设置后右键点击地图；最多 24 个，离开房间时清除。

任务标记以**挑战奖励点**为主，进度机关是额外的谜题步骤。它不是官方任务日志，也不会显示解谜答案。静态坐标能读取、同步状态尚不可用时，明确显示“状态未知”。

## 使用

普通使用只需要 `BigWalkAssist-v0.2.0.exe`，不需要解压 ZIP、运行脚本、安装 Python 或 .NET SDK。

1. 关闭游戏，双击 EXE。程序自动查找 Steam 游戏目录，也可点击“选择游戏目录”定位 `Big Walk.exe`。
2. 点击“安装 / 更新组件”。组件和加载器均已内置，会安装到游戏目录。
3. 点击“从 Steam 启动”，等待窗口显示“已连接”。首次加载需要生成接口，可能等待几分钟。
4. 在桌面调节地图、队友、夜视与移动参数，游戏确认后显示同步成功。游戏内 F6 面板和快捷键的变动也会回传到桌面。

离线时可暂存设置，连上游戏后需要点击“应用设置”；连接期间的调整会自动应用。**关闭桌面程序后，游戏内插件继续运行。** 安装完成后，也可以只从 Steam 启动游戏，用 F6 面板操作。

桌面程序使用 Windows 的 .NET Framework，与 Rat Trainer 的运行方式相同。开发用的 SDK 不随 EXE 分发。仍保留 ZIP 和 `Install.cmd` / `Uninstall.cmd` 供原有方式使用。

| 快捷键 | 功能 |
| --- | --- |
| F6 | 打开 / 关闭中文设置面板 |
| F7 | 显示 / 隐藏小地图 |
| F8 | 开关夜视 |
| F9 | 开关移动与跳跃增强 |
| F10 | 在瞄准位置打点；未命中时标在脚下 |

默认开启小地图、任务点与队友显示；夜视、移动增强默认关闭。默认移动倍率 1.6、跳跃力度倍率 1.5。力度倍率不是实际跳跃高度倍率。

配置保存在游戏目录 `BepInEx/config/local.bigwalk.assist.cfg`，也可在其中更改快捷键。面板中的设置自动保存。

桌面预设与游戏目录保存在 `%LOCALAPPDATA%/BigWalkAssist/desktop.json`。桌面连接只在本机读写控制文件，不监听网络端口。游戏切到后台后继续更新，以便桌面设置能够生效。

## 游戏内验收

安装后可按照以下步骤检查游戏内效果。若反馈问题，请附上游戏版本、复现步骤与最新的 `BepInEx/LogOutput*.log`，并移除日志中不希望公开的个人信息。

1. 启动后按 **F6**，检查中文面板；按 F6 关闭，再进入你选择的游戏房间。
2. 检查右上角小地图，使用半径滑条缩放；点击任务点查看距离，按 **F10** 添加一个手动标记。
3. 与队友一起移动，核对地图圆点、名字、距离是否跟随变化。
4. 在暗处按 **F8** 对比亮度，关闭后检查画面恢复。
5. 在平坦区域按 **F9** 对比移动和跳跃，关闭后检查恢复。默认速度 1.6 倍、跳跃力度 1.5 倍，可在面板调整。
6. 离开房间再进入，核对旧标记已清除、功能按配置重新应用。

这里的任务点主要是游戏中的挑战奖励点；隐藏奖励可能提前出现在地图上。进度机关可单独开启。若俯视场景影响帧率，可关闭“场景俯视图”，保留地图标记。

关闭游戏后，在 EXE 中点击“卸载本插件”，或运行 `Uninstall.cmd`。卸载器根据安装清单删除本插件拥有且未被改动的文件；如果发现其他插件，会保留共享加载器。配置、日志、生成缓存与存档保留。

## 开发

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Prepare.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Desktop.ps1
```

`Prepare.ps1` 将校验过的工具下载到 `.tools`，从本机游戏生成 `.local/interop`。这些引用和游戏元数据不包含在发布包中。可通过 `-GamePath` 或 `BIGWALK_PATH` 指定游戏目录。

游戏组件源码位于 `src/BigWalk.Assist`，桌面程序在 `desktop`，共享控制协议与原子文件写入在 `shared`。桌面目标为 .NET Framework，使用本地 SDK 的 Roslyn 编译器生成单 EXE，安装器不依赖 PowerShell。

`tests/MapGeometry` 检查地图投影；`tests/InstallRoundTrip.ps1` 检查原有脚本安装器；`tests/DesktopTests.ps1` 检查桌面协议、内置资源校验、旧版升级与安装卸载；`tools/Audit` 检查被裁剪或不安全的 Unity 接口。

`scripts/Build-Desktop.ps1` 生成 `dist/BigWalkAssist-v0.2.0.exe` 和校验文件。若现有 EXE 正在运行，可用 `-OutputDirectory dist\release` 指定另一个 EXE 输出目录。`scripts/Package.ps1` 单独生成 ZIP 包。桌面界面支持 `--render <图片路径>` 离线预览，不连接或修改游戏。

## 验证范围

0.2.0 已通过编译、地图坐标检查、**28 项桌面检查**和真实游戏主菜单内的双向设置同步验证。0.1.0 的 13 项渲染与参数隔离检查保留在验证记录中。真实任务点、实际角色手感和多人同步仍需房间内验收；详见 `VALIDATION.md`。游戏更新后需要重新生成引用并验证；EXE 会校验适配版本及内置文件哈希。

## 依赖

- [BepInEx be.785](https://builds.bepinex.dev/projects/bepinex_be)：加载器，完整包自带。
- [Cpp2IL pre-release.21](https://github.com/SamboyCoding/Cpp2IL/releases/tag/2022.1.0-pre-release.21)：本地生成类型与方法信息，仅开发需要。
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)：由 BepInEx 提供的互操作运行环境。
- [Microsoft .NET SDK](https://dotnet.microsoft.com/download/dotnet/8.0)：仅开发需要。

第三方依赖保留其各自许可证。这个项目不是 House House 官方插件。
