# 离线地图来源、坐标和许可证

## 数据集

已实际获取十张可被 Windows `System.Drawing.Image.FromFile` 读取的 PNG：Customs、Woods、Interchange、Factory、Shoreline、Reserve、Lighthouse、Streets、Ground Zero、Labs。运行时只需要 `data/maps.json` 与其 `image` 指定的 PNG；全程离线显示，不访问游戏进程或定位软件。

- 校准元数据：[the-hideout/tarkov-dev / src/data/maps.json](https://github.com/the-hideout/tarkov-dev/blob/main/src/data/maps.json)，下载内容的 Git blob 为 `e43699265aa68184c70995e498c81bf53e2f4cc8`。本地原件 `data/sources/upstream-maps.json`。
- 元数据 MIT 许可证，Copyright (c) 2019 Oskar Risberg，完整文本保留于 `data/sources/LICENSE-tarkov-dev.txt`。
- 底图一律真实下载，没有生成或手绘地形，没有复制任何第三方定位软件实现。
- SVG 转 PNG 使用本机 Microsoft Edge 无头浏览器；脚本会隐藏非主楼层顶层分组，保留原 SVG 的主层和 `data-keep-with-group` 辅助图层。未裁切地理范围。
- 下载脚本：`tools/fetch-maps.ps1`。Windows PowerShell 5.1 可运行 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\fetch-maps.ps1`。默认复用本地原始资源；`-Download` 会重新下载上游活动版本，若上游校准已更新请重新检查。

## 底图作者与许可

九张 SVG 的作者按 tarkov.dev 元数据为 **Shebuka**，来源为 [the-hideout/tarkov-dev-svg-maps](https://github.com/the-hideout/tarkov-dev-svg-maps)。PNG 是相应 SVG 主楼层的光栅化衍生版；署名与许可随本目录保留。

- 许可：[Creative Commons Attribution-NonCommercial-ShareAlike 4.0 International](https://creativecommons.org/licenses/by-nc-sa/4.0/)。完整文本 `data/sources/svg-LICENSE.md`。
- 原作者仓库 README 另列游戏作弊用途禁用条款，包括 in-game radar / ESP、cheat clients、automation / pixel-bots。原文完整保留 `data/sources/svg-README.md`。这不是通用 MIT 图片资源，分发时请一并保留这些声明；商业发布前应单独处理权利。
- **Labs 栅格瓦片**：作者在校准元数据中为 **Tarkov.dev**；来源 `https://assets.tarkov.dev/maps/labs_v4/1st/{z}/{x}/{y}.png`。已查看的源元数据和站点代码许可未单独明示该栅格美术资产许可，因此在 JSON 显式记录 `Raster asset license not explicitly stated`，不将仓库代码 MIT 或 SVG CC 许可擅自套给它。保留下载原瓦片与 URL 供核对；重新分发前应向资源方确认。若项目要求所有美术许可明确，可移除 Labs 条目及其 PNG。

## 主层与图像尺寸

| id | 主层 | PNG 像素尺寸 | 下载图像 |
|---|---|---|---|
| customs | Ground_Level | 2048×1032 | https://assets.tarkov.dev/maps/svg/Customs.svg |
| woods | Ground_Level | 2048×1975 | https://assets.tarkov.dev/maps/svg/Woods.svg |
| interchange | Ground_Level | 2048×1720 | https://assets.tarkov.dev/maps/svg/Interchange.svg |
| factory | Ground_Floor | 2048×2211 | https://assets.tarkov.dev/maps/svg/Factory.svg |
| shoreline | Ground_Level | 2048×1356 | https://assets.tarkov.dev/maps/svg/Shoreline.svg |
| reserve | Ground_Level | 2048×1884 | https://assets.tarkov.dev/maps/svg/Reserve.svg |
| lighthouse | Ground_Level | 2048×3331 | https://assets.tarkov.dev/maps/svg/Lighthouse.svg |
| streets | Ground_Level | 2048×2813 | https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg |
| groundzero | Ground_Level | 2048×2867 | https://assets.tarkov.dev/maps/svg/GroundZero.svg |
| labs | First Level / 1st | 1024×1024 | labs_v4/1st，zoom=2，x/y=0..3 的16张瓦片 |

**楼层限制**：每图只提供一种主楼层；Factory 不显示地下室与二/三层，Interchange 不显示上层和地下停车场，Streets/Ground Zero 不显示地下层和高层，Reserve 不显示地堡，Labs 不显示 Technical/Second Level。二维落点只表达 X/Z，不判断 Y 所属层。

`data/sources/Labs.svg` 也保留了下载原件，但当前上游 maps.json 没有将该 SVG 绑定到一个校准范围，故没有猜测其范围，也没有用于运行时底图。

## 变换依据

world 使用游戏坐标 `(x,z)`，输出图片归一化坐标 `(u,v)`，左上 `(0,0)`、右下 `(1,1)`。

在 tarkov.dev 页面当前源码 [src/pages/map/index.jsx](https://github.com/the-hideout/tarkov-dev/blob/main/src/pages/map/index.jsx) 中，CRS 将 world `(x,z)` 先绕世界原点按 `coordinateRotation` 旋转，再应用 `transform=[sx,mx,sy,my]`：

```
xr = cos(theta)*x - sin(theta)*z
zr = sin(theta)*x + cos(theta)*z
screenX = sx*xr + mx
screenY = -sy*zr + my
```

SVG 通过 `svgBounds ?? bounds` 覆盖到这个 CRS 的矩形。脚本变换 bounds 的全部四角，取变换后 screen 的极值作为图片两角，并生成：

```
u = affine[0]*x + affine[1]*z + affine[2]
v = affine[3]*x + affine[4]*z + affine[5]
```

元数据中的原始 bounds 不总是图片左上/右下，直接照抄会产生翻转/90度错误。JSON 的 `left/top` 和 `right/bottom` 是经上述逆变换计算的**真实图片左上和右下世界 X/Z**，不是 min/max。180°地图通常 `left>right, top<bottom`；Factory 90° 的左上为 `(77,67.4)`、右下 `(-65.5,-64.5)`，必须用带交叉项的 affine，而不是独立的 x/z 线性插值。所有条目统一提供 affine。

**Reserve 例外**：必须使用 SVG 的 `svgBounds=[[289,-274],[-303,272]]`，而不是栅格地图的 `bounds=[[289,-293],[-303,244]]`。当前 PNG 左上 world `(289,-274)`，右下 `(-303,272)`。

**Labs 栅格**：上游 `coordinateRotation=270`，`transform=[0.575,281.2,0.575,193.7]`、`tileSize=175`，瓦片服务器文件实际为256×256。Leaflet zoom2 的4×4瓦片在 CRS screen 空间覆盖 `[0,700]×[0,700]`，拼成 native 1024×1024，不把256误当上游显示tileSize。故：

```
u = (0.575*z + 281.2) * 4/700
v = (0.575*x + 193.7) * 4/700
```

Labs 的图片两角为 world `(-336.86956521739131,-489.04347826086956)` 与 `(-32.521739130434767,-184.69565217391303)`；范围含原地图外的背景，坐标对应的是完整拼接画布，不伪装成仅有效地形的紧裁剪。

## 验证与精度说明

- 十张 PNG 均由 Windows GDI+ 解码，尺寸与 JSON 一致，并通过15×15采样确认非单色空白图。
- 九张 SVG 的四个原始世界边界角代入 affine 均在浮点误差 `1e-8` 内落到四个归一化角。Factory 特别验证轴交换；Reserve 验证 svgBounds。
- Labs 的16张瓦片全部实际 HTTP 下载并解码，全部256×256，无缺片；CRS 拼接采用 tileSize175，保留原始瓦片并记录 URL。十图 SHA256、尺寸、字节数、SVG四角和Labs瓦片列表在 `data/validation.json`。
- 本验证证明下载、解码、主层过滤、与上游校准的数学一致性；没有启动游戏逐地标实测。坐标本身的误差、游戏版本变化或上游画图误差由原数据决定，不声称额外精度。
- SVG 原件 `viewBox` 长宽比和上游 world bounds 的比例可能存在轻微差异；本工具把整个 viewBox 显式拉伸到覆盖矩形，避免图像容器自动 letterbox 带来的额外偏移。PNG 内无浏览器工具栏/滚动条。
