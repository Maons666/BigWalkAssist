# Big Walk Assist

Windows 单文件游戏助手。**Full v0.3.5 是完整版主程序**，包含大地图、队友位置、夜视、移动／跳跃增强和随身激光笔。**Map v0.3.3-map.1** 与 **Laser v0.3.5-laser.1** 都是主程序的独立功能子版，分别只包含地图辅助、激光笔辅助。三个当前发行均为测试版。

每种程序的 EXE 都内置自己的游戏组件与加载器，负责安装、更新、卸载和功能设置。子版可独立运行，不必同时启动 Full；同一游戏安装只能启用一种组件。地图子版继续使用原有 0.3.3 基线。

本地发行目录统一分为三类：`dist/release/full/` 是完整版主程序，`dist/release/map/` 和 `dist/release/laser/` 分别是地图、激光笔子版。每个目录包含对应的 EXE、ZIP、校验文件与第三方声明。Map 和 Laser 都归属 Big Walk Assist；子版版本号表示所采用的主版基线，不要求每次主版更新都重新发布。

**[下载完整版 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.3.5/BigWalkAssist-v0.3.5.exe)** · **[下载地图子版 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.3.3-map.1/BigWalkAssist-v0.3.3-map.1.exe)** · **[下载激光笔子版 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.3.5-laser.1/BigWalkAssist-v0.3.5-laser.1.exe)**

## 随身激光笔

**0.3.5 修复了 0.3.4 的“当前场景尚未找到激光笔资源”误报。** 原因是旧版未识别游戏初始化时添加的模型组件；不需要随身携带原版激光笔。完整版与 Laser 子版均已修复。

- 空手时按 **L** 取出，再按 **L** 收回；拾取物品、互动机关、抱起队友、进入菜单或离开房间时自动收回。
- 手中已有物品时不替换或丢弃该物品，提示先放下。桌面 EXE 可停用功能或立即收回。
- 使用游戏当前场景中的原版激光笔外观与光束组件，生成仅由助手管理的临时对象。收回时销毁，不落地、不占用或搬走场景中的原有激光笔、不写入存档。
- **Steam 队友双方均须安装 v0.3.5 完整版或 v0.3.5-laser.1 子版，才能互相看到临时激光笔及光束。** 未安装者看不见；不支持与主机平台玩家同步。两种新版使用同一激光笔协议。
- 同步使用独立的 Steam 消息频道，仅接受当前房间玩家；断线时清除远端显示。不会注册或发送自定义 Mirror 游戏消息，也不会修改房间名称、密码或原版道具所有权。
- 当前版本仍需在真实房间验收原版模型握持位置、互动覆盖和双机光束同步，具体已测项目见 [验证记录](VALIDATION.md)。

## 版本编号

| 程序 | 编号示例 | 含义 |
| --- | --- | --- |
| 完整版主程序 | `v0.3.5` | 当前主版本号，不加功能后缀 |
| 地图子版 | `v0.3.3-map.1` | 基于主版 0.3.3 的地图子版，第 1 次发行 |
| 激光笔子版 | `v0.3.5-laser.1` | 基于主版 0.3.5，只包含激光笔，第 1 次发行 |
| 地图子版独立修订 | `v0.3.3-map.2` | 主版基线不变，只增加地图子版修订号；示例，尚未发布 |
| 跟随新主版更新 | `v0.3.5-map.1` | 基于主版 0.3.5 重新发布；示例，尚未发布 |

原 `v0.4.0` 是地图版采用独立编号时的历史发行，保留原标签和附件；现归入 `v0.3.3-map.1` 命名体系。当前分支可构建 Full 和 Laser 两种版本，地图子版源码保留在对应标签。完整规则见 [版本规范](VERSIONING.md)。

适配 Big Walk v1.6.0 (2609301522)、Steam build **25723723**、Unity **6000.3.17f1**、Windows x64。

## 地图功能

- **M 打开／收起**：本房间首次打开显示已知全图，正常游玩时地图收起。
- **本局记忆**：收起再打开保留地图中心与缩放；退出房间后清除，下次进房首次打开重新显示全图。视图不写入磁盘。
- **缩放和平移**：滚轮或底部滑条缩放，拖拽平移；“显示全图”主动复位，“定位自己”只移动中心，保留缩放。
- **自身箭头**：显示自己的位置和水平方向上的视线。
- **谜题奖励**：显示所属谜题名称、奖励状态和距离；名称根据游戏标识暂译，未知名称保留编号。
- **钥匙机关**：奖励收纳台、钥匙基座、加工站、钥匙插槽、解锁目标，以及已生成的大型钥匙。
- **地图内队友**：显示位置，地图侧栏列出姓名和距离；无人联机时显示“当前没有队友”。
- **自定义标记**：右键地图打点，或按 F10 在瞄准处打点；最多 24 个，离开房间后清除。EXE 可一键清除全部手动标点。
- **原创图标**：地图和图例使用自行绘制的矢量图标、深色描边与选中圆环；点击查看类型、状态、用途和距离，重复点击切换重叠标记。
- **地形底图**：独立地图渲染器排除全屏特效和透明天气层，收起地图后停止渲染；也可在 EXE 中关闭底图。

![原创地图图标](assets/map-icons.svg)

| 图标 | 含义 |
| --- | --- |
| 白色箭头 / 人物轮廓 | 自己与视线 / 队友 |
| 拼图片 | 谜题奖励：金色未解锁；绿色已解锁、未收纳，可拿取或搬运；紫色隐藏；灰色未知；暗绿色已收纳 |
| 递增条形 | 进度计数机关，显示当前计数／目标计数 |
| 收纳托盘 | 奖励收纳台或钥匙释放基座，显示插槽占用情况 |
| 剪刀 | 大型钥匙加工站 |
| 锁孔 | 钥匙插槽或解锁目标，具体门桥结合现场确认 |
| 钥匙 | 可搬运的大型钥匙，显示当前位置和加工状态 |
| 定位图钉 | 自定义标记 |

奖励标记指向奖励物／控制面板部件，不代表谜题的每个按钮或一般工具。钥匙机关来自当前已加载且启用的场景对象；尚未生成的钥匙不能显示。GPS、手电筒等工具尚未逐件标记。全图地形覆盖范围取决于当前已载入的地形。

## 使用与更新

1. 关闭游戏与旧版 EXE，打开 `BigWalkAssist-v0.3.5.exe` 或 `BigWalkAssist-v0.3.5-laser.1.exe`。程序自动查找 Steam 游戏目录，也可手动选择 `Big Walk.exe`。
2. 点击“安装 / 更新组件”。安装会将本机已有的 Big Walk Assist 组件替换为所选版本，保留配置与存档。
3. 点击“从 Steam 启动”，进入房间后空手按 **L** 使用激光笔。所有开关统一在 EXE 中调整。

| 快捷键 | 功能 |
| --- | --- |
| L | 取出／收回随身激光笔（两种新版） |
| M | 打开／收起大地图 |
| F8 | 开启／关闭夜视（完整版） |
| F9 | 开启／关闭移动与跳跃增强（完整版） |
| F10 | 在瞄准处打点；未命中时标在脚下 |

M 与 F10 仅在含地图的版本中生效。窗口没有系统标题栏，可拖动左上方品牌文字或连接状态移动，右上角保留最小化和关闭按钮。离线设置暂存，连接后点击“应用设置”。关闭 EXE 后，游戏内组件继续运行。激光笔子版在编译时排除了地图、夜视、移动／跳跃代码和对应参数。

需要配套的 EXE 和游戏组件；不同子版或版本不能互相控制。旧发行文件保留在 [历史发布](https://github.com/Maons666/BigWalkAssist/releases)。完整版夜视只在本机创建补光和曝光调整；移动辅助只修改本地角色参数，角色运动结果会照常被队友看见。

配置在游戏目录 `BepInEx/config/local.bigwalk.assist.cfg`。桌面预设分别保存为 `%LOCALAPPDATA%/BigWalkAssist/desktop-full.json` 和 `desktop-laser.json`，地图旧版仍使用 `desktop-map.json`。桌面与游戏之间通过本机文件连接；激光笔队友同步单独使用 Steam P2P 消息，不需要输入服务器地址。

关闭游戏后，在 EXE 中点击“卸载本插件”。卸载器只删除清单中属于本插件且未被改动的文件；存在其他插件时保留共享加载器。配置、日志、生成缓存和存档保留。

## 验证与反馈

编译、子版功能隔离、地图导航、激光笔协议、桌面安装器和隔离运行记录见 [验证记录](VALIDATION.md)。自动化协议测试不等于真实双机联机测试。

可按顺序检查：M 打开全图 → 缩放／拖动 → 收起再打开，视图保持 → 定位自己，缩放保持 → 显示全图复位 → 退出再进房，首次打开显示全图。

## 开发

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Prepare.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Desktop.ps1 -Edition Full
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Desktop.ps1 -Edition Laser
```

`Prepare.ps1` 将校验过的工具下载到 `.tools`，从本机游戏生成 `.local/interop`。可用 `-GamePath` 或 `BIGWALK_PATH` 指定游戏目录。游戏程序集、元数据和生成引用不包含在仓库或发布包中。普通使用无需 Python 或 .NET SDK；EXE 使用 Windows .NET Framework。

游戏组件在 `src/BigWalk.Assist`，桌面程序在 `desktop`，共享协议在 `shared`。`Build.ps1 -Edition Full|Laser` 编译组件并运行导航、分类、激光笔协议、子版功能隔离和 Unity 兼容性检查；`Build-Desktop.ps1` 默认按 Edition 输出到 `dist/release/full/` 或 `dist/release/laser/`，同时放入 EXE、ZIP、校验文件和第三方声明。`-OutputDirectory` 可覆盖默认位置。当前 Map 子版使用已发布的 `v0.3.3-map.1` 原始文件，保存在 `dist/release/map/`；其源码保留在同名标签中。

图标原稿在 `assets/map-icons.svg`，没有使用 emoji、图标字体或第三方图标库。`Build-Icons.ps1` 自动生成带抗锯齿与深色描边的 96 像素透明贴图，随组件嵌入。

`tests/MapGeometry` 验证导航与本局记忆；`tests/LaserProtocol` 验证包边界、房间挑战、收回顺序与超时。`tests/DesktopTests.ps1 -Edition Full|Laser` 验证协议与安装器，`-CoreOnly` 运行无需退出游戏的检查。`tests/RuntimeTests` 验证隔离地图绘制，`tests/LaserRuntime` 在真实 Unity 主菜单的合成夹具中验证激光笔视觉对象、原生射线与清理。测试 DLL 不随安装包发布。桌面 `--render <图片路径>` 可离线预览界面。

## 依赖

- [BepInEx be.785](https://builds.bepinex.dev/projects/bepinex_be)：内置加载器。
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)：互操作运行环境。
- [Cpp2IL pre-release.21](https://github.com/SamboyCoding/Cpp2IL/releases/tag/2022.1.0-pre-release.21) 与 [.NET SDK](https://dotnet.microsoft.com/download/dotnet/8.0)：仅开发需要。

第三方依赖保留各自许可证，详见 [第三方声明](THIRD-PARTY-NOTICES.md)。本项目不是 House House 官方插件。
