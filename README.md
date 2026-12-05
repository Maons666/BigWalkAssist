# Big Walk Assist

Big Walk 的 Windows 探索助手。单文件 EXE 内置游戏组件与加载器，负责安装、更新、卸载和功能设置；游戏内按 **M** 打开大地图。

当前版本 **0.3.0 测试版**，适配 Big Walk v1.6.0 (2609301522)、Steam build **25723723**、Unity **6000.3.17f1**、Windows x64。

**[下载单文件 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.3.0/BigWalkAssist-v0.3.0.exe)** · [发布说明与校验文件](https://github.com/Maons666/BigWalkAssist/releases/tag/v0.3.0)

## 大地图

- **M 打开／收起**：主视角不再常驻小地图。每次打开根据已载入地形边界和已知目标自动显示全图。
- **局部查看**：滚轮或底部缩放条放大／缩小，拖拽平移；“显示全图”复位，“定位自己”回到当前位置。
- **自身箭头**：白色描边箭头表示自己及水平方向上的视线，随地图缩放、平移保持对应世界位置。
- **任务点**：显示挑战奖励点和可选进度机关，区分未解锁、待收取、已收纳、隐藏和未知状态；左键点击追踪。
- **队友**：显示位置、名字和距离；离开当前视野后显示在边缘。无人联机时显示“当前没有队友”。
- **自定义标记**：右键地图打点，或按 F10 在瞄准处打点；最多 24 个，离开房间后清除。
- **地形底图**：独立渲染配置排除游戏的全屏特效和透明天气层；收起地图后停止渲染，也可在 EXE 中关闭底图，只显示网格与标记。

任务点以游戏的**挑战奖励位置**为主，不是官方任务日志，也不提供解谜答案。同步状态尚不可用时显示“状态未知”。全图地形覆盖范围取决于当前场景中已载入的地形；地图不能补出未加载的场景资源。

## 桌面设置

**已移除 F6 游戏内设置面板。** 所有功能开关与参数统一在 EXE 中设置。窗口没有系统标题栏，可拖动左上方品牌文字或连接状态移动，右上角保留最小化和关闭按钮。

- 地图开关、底图、奖励与机关筛选、队友位置、画面内队友姓名和距离。
- “定位自己半径”控制点击地图中“定位自己”后的局部范围；每次打开地图仍显示全图。
- 夜视补光与曝光亮度，关闭时恢复。
- 步行、冲刺、蹲行、游泳速度 1–3 倍；跳跃力度 1–2.5 倍，关闭或离开场景时恢复原参数。力度倍率不是实际跳跃高度倍率。
- 清除自定义标记、一键关闭夜视与移动增强。

默认启用地图、任务点和队友；夜视与移动增强默认关闭。旧版 F7 默认地图键会迁移为 M，其他功能设置保留。

## 使用与更新

1. 关闭游戏，打开 `BigWalkAssist-v0.3.0.exe`。程序自动查找 Steam 游戏目录，也可手动选择 `Big Walk.exe`。
2. 点击“安装 / 更新组件”，再点击“从 Steam 启动”。首次加载可能需要几分钟。
3. 进入自己的游戏房间，按 **M** 打开地图。功能设置在桌面 EXE 中调整，连接期间自动同步。
4. 从 0.2.0 更新时，先退出旧版 EXE，再使用新版安装／更新组件。

| 快捷键 | 功能 |
| --- | --- |
| M | 打开／收起大地图 |
| F8 | 开关夜视 |
| F9 | 开关移动与跳跃增强 |
| F10 | 在瞄准处打点；未命中时标在脚下 |

离线设置会暂存，连上游戏后点击“应用设置”。**关闭 EXE 后，游戏插件继续运行。** EXE 使用 Windows 的 .NET Framework，普通使用无需安装 Python 或 .NET SDK。ZIP 包保留脚本安装方式。

配置在游戏目录 `BepInEx/config/local.bigwalk.assist.cfg`，桌面预设在 `%LOCALAPPDATA%/BigWalkAssist/desktop.json`。连接仅通过本机文件，不监听网络端口。

关闭游戏后，在 EXE 中点击“卸载本插件”。卸载器只删除清单中属于本插件且未被改动的文件；存在其他插件时保留共享加载器。配置、日志、生成缓存和存档保留。

## 验证与反馈

编译、地图几何与导航、桌面安装器和实际 Unity 隔离渲染检查见 [验证记录](VALIDATION.md)。**真实岛屿地形、多人同步和实际移动手感仍需房间内验收。** 模拟队友的绘制检查不能代替多人联机测试。

可按以下顺序检查新版：M 打开全图 → 检查白色自身箭头 → 缩放／拖动 → 定位自己 → 收起地图 → 检查主视角恢复。若底图仍有异常，可在 EXE 关闭“地图地形底图”，并反馈游戏版本、位置、复现步骤和最新的 `BepInEx/LogOutput*.log`；公开日志前请移除个人信息。

## 开发

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Prepare.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Desktop.ps1
```

`Prepare.ps1` 将校验过的工具下载到 `.tools`，从本机游戏生成 `.local/interop`。可用 `-GamePath` 或 `BIGWALK_PATH` 指定游戏目录。游戏程序集、元数据和生成引用不包含在仓库与发布包中。

游戏组件在 `src/BigWalk.Assist`，桌面程序在 `desktop`，共享协议在 `shared`。`Build.ps1` 编译游戏组件并运行地图几何与 Unity 兼容性检查；`Build-Desktop.ps1` 再打包单文件 EXE 和校验文件。现有 EXE 正在运行时可用 `-OutputDirectory dist\release` 更换输出目录。

`tests/MapGeometry` 检查全图边界、矩形投影、缩放锚点和平移；`tests/DesktopTests.ps1` 检查协议和安装器；`tests/RuntimeTests` 在实际 Unity 进程中进行隔离渲染检查，测试 DLL 不随安装包发布。桌面 `--render <图片路径>` 可离线预览界面。

## 依赖

- [BepInEx be.785](https://builds.bepinex.dev/projects/bepinex_be)：内置加载器。
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)：互操作运行环境。
- [Cpp2IL pre-release.21](https://github.com/SamboyCoding/Cpp2IL/releases/tag/2022.1.0-pre-release.21) 与 [.NET SDK](https://dotnet.microsoft.com/download/dotnet/8.0)：仅开发需要。

第三方依赖保留各自许可证，详见 [第三方声明](THIRD-PARTY-NOTICES.md)。本项目不是 House House 官方插件。
