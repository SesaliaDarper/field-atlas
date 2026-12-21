# 楼层地图来源、标定与许可

## 输出内容

`data/floors.json` 描述可选楼层；PNG 均从上游 SVG 的既有楼层 `<g>` 分组渲染，不裁切、不绘制或生成地形。Interchange、Factory、Reserve 楼层 PNG 的宽高与 `data/maps.json` 对应底图相同，因此复用每张主图现有 affine。Labs 的 SVG 没有与当前 `labs.png` 瓦片底图匹配的 SVG world bounds / affine，故不放进可定位楼层目录或便携包，不在未标定图片上落点。

| 地图 | SVG 图层 ID | PNG | 画布 |
|---|---|---|---|
| Interchange | `First_Floor` / `Second_Floor` | `floors/interchange-first.png` / `floors/interchange-second.png` | 2048×1720 |
| Factory | `Second_Floor` / `Third_Floor` / `Basement` | `floors/factory-second.png` / `floors/factory-third.png` / `floors/factory-basement.png` | 2048×2211 |
| Reserve | `Bunkers` | `floors/reserve-bunkers.png` | 2048×1884 |

## 数据来源与范围

- SVG 原件和校准/楼层元数据来自 [the-hideout/tarkov-dev-svg-maps](https://github.com/the-hideout/tarkov-dev-svg-maps) 与 [the-hideout/tarkov-dev `src/data/maps.json`](https://github.com/the-hideout/tarkov-dev/blob/main/src/data/maps.json)。当前工作区原始元数据副本为 `data/sources/upstream-maps.json`；SVG 下载地址与每图层源见 `tools/fetch-floors.ps1`。
- SVG 美术作者为 Shebuka，适用 CC BY-NC-SA 4.0；保留许可与来源声明，见 `data/sources/svg-LICENSE.md` 和 `MAP-SOURCES.md`。
- Interchange：默认层 `_heightRange` 为 `[-1000,25)`；`First_Floor` 上游名为 2nd Floor，高度 `[25,34)`；`Second_Floor` 上游名为 3rd Floor，高度 `[34,1000)`。两个额外楼层都限定在上游 `mall` bounds `[[120,218],[-222,-327]]`，故规范化 region 为 `x∈[-222,120]`、`z∈[-327,218]`。室外区域不因高度单独切入商场楼层，未命中时由默认地面层兜底。
- Factory：地面 `[-1,3)`、二层 `[3,6)`、三层 `[6,10000)`、地下室 `[-10000,-1)`，来自上游 `heightRange` 与 layer extents。原数据没有这些楼层的 x/z bounds，故高度规则覆盖地图校准范围；高度缺失/边界之外时调用方回退默认层。
- Reserve：上游地面 `[-7,10000)`；Bunkers 有五条独立 extents，每条须同时满足高度区间与至少一个 region。保持五条规则，避免把分散地堡和不同层高错误合并成整图/单一高度规则。源 bounds 首两对数按世界 x/z 角点分别取 min/max。
- Labs：`maps.json` 的主底图是瓦片拼接图；虽有真实 `Labs.svg` 图层，但没有可用于 SVG 的 bounds/affine 标定，本版暂不启用。

## 重新获取 / 渲染

Windows PowerShell 5.1：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\fetch-floors.ps1
# 重新获取上游 SVG：
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\fetch-floors.ps1 -Download
```

渲染依赖 Microsoft Edge headless 和本机 System.Drawing；脚本每张图核验 PNG 解码成功且尺寸等于主图，最终写出 `data/floors.json`。它使用当前本地 `data/sources/upstream-maps.json` 中的层级范围，更新上游时应重新核对数据与许可。
