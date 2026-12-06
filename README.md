# Big Walk Assist · Map

**Map 是 Big Walk Assist 主程序的地图子版**，可作为独立 EXE 使用。当前完整版主版本为 **v0.3.3**，地图子版为 **v0.3.3-map.1 测试版**。单文件 EXE 内置游戏组件与加载器，负责安装、更新、卸载和地图设置。

本版已删除夜视、移动和跳跃增强的实现、参数与 F8 / F9 快捷键。保留 M 大地图、谜题与钥匙机关标记、地图内队友位置、自定义标点和本局视图记忆。

**[下载地图子版 EXE](https://github.com/Maons666/BigWalkAssist/releases/download/v0.3.3-map.1/BigWalkAssist-v0.3.3-map.1.exe)** · [地图子版发布说明](https://github.com/Maons666/BigWalkAssist/releases/tag/v0.3.3-map.1) · [完整版 v0.3.3](https://github.com/Maons666/BigWalkAssist/releases/tag/v0.3.3)

## 版本编号

| 程序 | 编号示例 | 含义 |
| --- | --- | --- |
| 完整版主程序 | `v0.3.3` | 主版本号，不加功能后缀 |
| 地图子版 | `v0.3.3-map.1` | 基于主版 0.3.3 的地图子版，第 1 次发行 |
| 地图子版独立修订 | `v0.3.3-map.2` | 主版基线不变，只增加地图子版修订号；示例，尚未发布 |
| 跟随新主版更新 | `v0.3.4-map.1` | 基于主版 0.3.4 重新发布；示例，尚未发布 |

原 `v0.4.0` 是地图版采用独立编号时的历史发行，保留原标签和附件；现在统一归入 `v0.3.3-map.1` 命名体系。当前分支为 Map 子版源码，完整版源码可查看 `v0.3.3` 标签。完整规则见 [版本规范](VERSIONING.md)。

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

1. 关闭游戏与旧版 EXE，打开 `BigWalkAssist-v0.3.3-map.1.exe`。程序自动查找 Steam 游戏目录，也可手动选择 `Big Walk.exe`。
2. 点击“安装 / 更新组件”。安装会将本机已有的 Big Walk Assist 组件替换为纯地图版，保留地图设置与存档。
3. 点击“从 Steam 启动”，进入房间后按 **M** 打开地图。地图开关与筛选统一在 EXE 中调整。

| 快捷键 | 功能 |
| --- | --- |
| M | 打开／收起大地图 |
| F10 | 在瞄准处打点；未命中时标在脚下 |

窗口没有系统标题栏，可拖动左上方品牌文字或连接状态移动，右上角保留最小化和关闭按钮。桌面只显示地图设置；离线设置暂存，连接后点击“应用设置”。关闭 EXE 后，游戏内地图组件继续运行。

纯地图版需要配套的 EXE 和游戏组件。旧版程序无法控制本版组件；0.3.x 发行文件仍保留在 [历史发布](https://github.com/Maons666/BigWalkAssist/releases)。

配置在游戏目录 `BepInEx/config/local.bigwalk.assist.cfg`。桌面预设独立保存为 `%LOCALAPPDATA%/BigWalkAssist/desktop-map.json`，首次使用可继承旧 `desktop.json` 中的地图设置。连接仅通过本机文件，不监听网络端口。

关闭游戏后，在 EXE 中点击“卸载本插件”。卸载器只删除清单中属于本插件且未被改动的文件；存在其他插件时保留共享加载器。配置、日志、生成缓存和存档保留。

## 验证与反馈

编译、纯地图组件引用检查、地图导航、桌面安装器和隔离渲染记录见 [验证记录](VALIDATION.md)。真实房间内的奖励与钥匙状态、地形覆盖和多人同步仍需验收；模拟队友的绘制检查不能代替联机测试。

可按顺序检查：M 打开全图 → 缩放／拖动 → 收起再打开，视图保持 → 定位自己，缩放保持 → 显示全图复位 → 退出再进房，首次打开显示全图。

## 开发

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Prepare.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Build-Desktop.ps1
```

`Prepare.ps1` 将校验过的工具下载到 `.tools`，从本机游戏生成 `.local/interop`。可用 `-GamePath` 或 `BIGWALK_PATH` 指定游戏目录。游戏程序集、元数据和生成引用不包含在仓库或发布包中。普通使用无需 Python 或 .NET SDK；EXE 使用 Windows .NET Framework。

游戏组件在 `src/BigWalk.Assist`，桌面程序在 `desktop`，共享协议在 `shared`。`Build.ps1` 编译组件并运行导航、分类、纯地图边界和 Unity 兼容性检查；`Build-Desktop.ps1` 打包单文件 EXE 和校验文件。可用 `-OutputDirectory dist\release` 更换输出目录。

图标原稿在 `assets/map-icons.svg`，没有使用 emoji、图标字体或第三方图标库。`Build-Icons.ps1` 自动生成带抗锯齿与深色描边的 96 像素透明贴图，随组件嵌入。

`tests/MapGeometry` 验证导航、本局记忆、定位保持缩放和房间重置；`tests/DesktopTests.ps1` 验证协议与安装器，`-CoreOnly` 运行无需退出游戏的检查；`tests/RuntimeTests` 在实际 Unity 菜单中使用独立场景验证地图绘制。测试 DLL 不随安装包发布。桌面 `--render <图片路径>` 可离线预览界面。

## 依赖

- [BepInEx be.785](https://builds.bepinex.dev/projects/bepinex_be)：内置加载器。
- [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop)：互操作运行环境。
- [Cpp2IL pre-release.21](https://github.com/SamboyCoding/Cpp2IL/releases/tag/2022.1.0-pre-release.21) 与 [.NET SDK](https://dotnet.microsoft.com/download/dotnet/8.0)：仅开发需要。

第三方依赖保留各自许可证，详见 [第三方声明](THIRD-PARTY-NOTICES.md)。本项目不是 House House 官方插件。
