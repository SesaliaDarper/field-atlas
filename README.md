<div align="center">

<img src="docs/assets/logo.png" width="92" height="92" alt="Field Atlas 路线与等高线标志" />

# Field Atlas · 塔科夫地图台

**看一张截图，找回自己的位置。**

为《逃离塔科夫》制作的轻量 Windows 离线地图工具。<br />
截图定位、撤离标注、本图任务，以及始终置顶的小地图。

<p>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%2F%2011-27313e?style=flat-square&amp;logo=windows&amp;logoColor=white" />
  <img alt="版本 1.7" src="https://img.shields.io/badge/version-1.7-f6be65?style=flat-square&amp;labelColor=27313e" />
  <img alt="运行时离线" src="https://img.shields.io/badge/runtime-offline-8be9bf?style=flat-square&amp;labelColor=27313e" />
  <img alt="C# WinForms" src="https://img.shields.io/badge/C%23-WinForms-9ca9b9?style=flat-square&amp;labelColor=27313e" />
</p>

[下载 Windows 便携版](../../releases) · [完整使用指南](docs/USAGE.md) · [地图来源](MAP-SOURCES.md) · [点位数据](POI-SOURCES.md)

<img src="docs/assets/desktop.png" width="100%" alt="Field Atlas 主界面：海关地图、轻量撤离名称、本图任务列表与目标坐标" />

</div>

## 地图在眼前，信息刚刚好

Field Atlas 读取游戏原生截图**文件名**里的坐标，将截图时的视点与朝向映射到社区地图。日常使用不请求网络，不读取游戏进程、内存或网络流量，也不需要游戏插件。

- **截图即定位**：监视截图目录，也支持粘贴文件名、完整路径和拖入文件。
- **撤离点直接看名字**：青绿描边文字替代厚底板，密集处避让；撤离、转移、地标与危险点可分别开关。
- **任务跟着地图走**：选工厂，只列工厂有点位的任务；单击后直接叠加在当前地图，不遮掉玩家和撤离点。
- **小窗保持克制**：无边框、置顶、鼠标穿透、玩家回中，保留附近撤离名称和已选任务标记；快捷键冲突时自动回退并显示实际恢复键。

### 一张更安静的小地图

<p align="center">
  <img src="docs/assets/compact.png" width="370" alt="Field Atlas 小窗：单行操作栏、玩家居中与轻量撤离名称" />
</p>

小窗收到新位置后会以玩家为中心，滚轮可缩放，抓手可拖动窗口。点「穿透」后，鼠标操作交给下方游戏；通常按 **`Ctrl + Alt + L`**，若该键被占用会自动改用界面提示的备用恢复键。**`Ctrl + Alt + M`** 显示或隐藏窗口。建议配合游戏的无边框窗口模式使用。

## 三步开始

1. 从 [Releases](../../releases) 下载 ZIP，**完整解压**后运行 `TarkovLocator.exe`。
2. 打开「截图输入」，选择游戏实际使用的 `Escape from Tarkov\Screenshots` 目录，并选定本局地图。
3. 在对局里使用游戏原生截图键（通常为 `Print Screen`），工具会在地图上标出截图时的位置。

想先试界面？选择「立交桥 Interchange」，把下面这一行粘进「截图输入」并解析：

```text
2026-09-04[18-33]_7.86, 38.06, -27.57_-0.03307, -0.13322, 0.00384, -0.99053_21.87 (0).png
```

> 定位是**截图时刻的快照**，不是连续追踪；移动后请再截图。纯图片剪贴板没有原文件名，请复制文件或文件名。不同地图的坐标范围可能重叠，手动选择当前地图最可靠。

## 做任务，只看相关的地点

选择地图后，右侧任务索引只显示这张图上有明确坐标的任务。支持中文、英文任务名和目标关键词搜索。没有地点坐标的击杀、普通交付等任务不会挤进列表。

选择一项任务，编号地点会**原图叠加**；点击编号或右侧 `‹` / `›` 可查看目标说明及 X / Y / Z，「定位」可放大到该点。切换任务会替换旧的任务标记，「清除任务」只移除任务标记，地图和其他图层保持原样。

当前快照覆盖 **10 张底图、137 个撤离标记和 215 项任务的 631 个地点**。任务标记是目标区或候选位置，不代表当局物品一定刷新，也不跟踪任务完成进度。

## 楼层地图与拾取指引

- 立交桥的商场二层、三层会在截图的 **X/Z 区域和 Y 高度**同时命中时自动切换；室外不会因为高度相同误切到商场层。工厂支持二层、三层和地下室，储备站支持带区域边界的地堡层。
- 同层显示完整点位和名称；已确认在其他层的点只保留半透明 `↑` / `↓`。密集提示会避让，点箭头可预览目标层；下一张截图恢复自动判断，或返回先前手动锁定的层。没有可信楼层信息的点保留原样。
- 工具栏的「楼层」菜单可手动锁定楼层，选「自动楼层」解除。实验室仍只显示主图，因为它的 SVG 图层缺少与瓦片主图一致的标定。
- 有可靠公开地点文字的拾取任务会在目标卡出现「拾取指引」；没有明确地点的任务不添加猜测。当前指南以文字为主，没有将未确认版权的 Wiki 图片复制进仓库。
- 楼层来源和边界见 [FLOOR-SOURCES.md](FLOOR-SOURCES.md)，拾取文本来源见 [GUIDE-SOURCES.md](GUIDE-SOURCES.md)。

## 可选：回收刚用过的新截图

「截图输入 → 定位成功后回收新截图」**默认关闭**。

开启后，仅对当前目录里新检测到、并已成功标到当前地图的原生截图尝试移入 Windows 回收站。**启动或重新选择目录时首次读取的截图、历史文件、手动读取和粘贴的文件都保留。** 回收后使用已解析的位置，不回跳到旧截图。

回收站不可用或文件仍在变化时保留原文件，不降级为永久删除。该功能仅支持普通本地 NTFS 目录；还原位置与暂存机制见 [完整指南](docs/USAGE.md#定位后回收新截图默认关闭)。

## 从源码构建

使用 Windows 10 / 11、Windows PowerShell 5.1 和 .NET Framework 4.x 编译器，无需安装 Python 或额外 UI 包。

```powershell
# 构建可执行程序和品牌图标
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# 构建、测试，并验证一次全新解压的便携包
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
```

运行时请保留程序旁的 `data` 目录。地图资源重新生成和点位更新由 `tools` 下的脚本单独执行；刷新数据需要联网，不是程序正常运行的依赖。

### Windows 启动提示

按当前用户权限启动，不主动请求管理员权限。当前便携构建未签名，Windows 仍可能显示 SmartScreen 或未知发布者警告。详见 [Windows 启动提示与签名](docs/WINDOWS.md)。

### 测试

```powershell
.\TarkovLocator.exe --test
.\TarkovLocator.exe --smoke
```

- `--test` 检查文件名与朝向解析、地图变换、数据关联和设置存储。
- `--smoke` 在 Windows 实际创建界面，检查地图渲染、本图任务叠加、小窗标签、回中、穿透、楼层边界与拾取指引。

报告分别写入 `test-results.txt` 和 `smoke-results.txt`。界面与数学校验不替代游戏内逐地标核对。

## 数据、署名与限制

感谢 **Tarkov.dev / The Hideout contributors、Shebuka** 及相关社区作者。底图、校准和点位有各自来源，**它们不随本项目代码统一变成 MIT 资源**。

- 九张社区 SVG 衍生底图采用 **CC BY-NC-SA 4.0**；上游另有用途声明，详情与原文见 [地图来源说明](MAP-SOURCES.md)。
- **Labs 栅格底图的独立美术许可尚未明示**；当前实现保留来源说明，不将代码许可证套用到该资产。再次分发前应确认该资源的许可。
- 点位和任务摘录自 Tarkov.dev **Regular / 普通 PvP** 数据；数据与游戏文字的权利不等同于网站或 API 的代码许可，见 [点位数据说明](POI-SOURCES.md)。

仅有可靠标定的地图支持分层，其余地图保留主图。撤离标记不表示本局已开放，条件以游戏内为准。地图改版和上游数据变化也可能造成偏差。

---

<div align="center">
  <sub>FIELD ATLAS · 把注意力留给地图。</sub>
</div>
