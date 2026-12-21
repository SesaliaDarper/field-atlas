# 任务拾取指南：来源证据与图片授权

数据快照：2026-12-21（Asia/Shanghai）。`data/guides.json` 中每条记录均使用 Regular 模式稳定任务 ID，并关联随项目任务点数据中的精确英文目标文本。仅在来源提供了具体地标时描述拾取位置；来源允许多个候选点时保留不确定性。

## Evidence and coverage

| 任务 / taskId | 对应目标 | 来源证据 |
|---|---|---|
| 背景调查 — `5936da9e86f7742d65037edf` | Locate and obtain the bronze pocket watch on Customs | [Escape from Tarkov Wiki: Background Check](https://escapefromtarkov.fandom.com/wiki/Background_Check) 说明 Machinery key 可打开油罐车驾驶室车门；另一份攻略把钥匙线索指向三层宿舍 205 室。Wiki 对怀表保留房间或油罐车两种可能，指南照此表达。 |
| 往事速递 — `59674eb386f774539f14813a` | Locate and obtain the valuable folder in Tarcone director's office on Customs | [Wiki: Delivery From the Past](https://escapefromtarkov.fandom.com/wiki/Delivery_From_the_Past) 将文件定位在大型红仓库二楼办公室；[Shin'Game](https://kamigame.jp/escapefromtarkov/page/348769302213581095.html) 佐证红仓库靠近 Trailer Park。 |
| 化学品 - 1 — `5979f9ba86f7740f6c3fe9f2` | Locate and obtain any information about the deputy chief’s past life on Customs | [Wiki: Chemical - Part 1](https://escapefromtarkov.fandom.com/wiki/Chemical_-_Part_1) 记载 Secure Folder 0013 在 Boiler Tanks 区域一节火车车厢内有多个候选位置。随包任务另有休息地点目标；此条只说明证据拾取。 |
| 化学品 - 2 — `597a0b2986f77426d66c0633` | Locate and obtain any information that could help with the investigation on Customs | [Wiki: Chemical - Part 2](https://escapefromtarkov.fandom.com/wiki/Chemical_-_Part_2) 指向宿舍 220 室、架上的密封信以及笔记本电脑中的 Sliderkey Secure Flash drive。 |
| 化学品 - 3 — `597a0e5786f77426d66c0636` | Locate and obtain the chemical syringe on Factory | [Wiki: Chemical - Part 3](https://escapefromtarkov.fandom.com/wiki/Chemical_-_Part_3) 指向 Factory 办公室区域；Wiki 历史版本中的地点说明进一步提到可破门进入的房间和半开的文件柜抽屉。 |
| 金色失物 — `5979eee086f774311955e614` | Locate and obtain the golden Zibbo lighter from Dorm room 303 on Customs | [Wiki: Golden Swag](https://escapefromtarkov.fandom.com/wiki/Golden_Swag) 的文字和历史版本图片说明均将打火机标在 303 室桌上。 |

任务 ID 和目标文本已与项目内 `data/tasks.json`、`data/poi.json` 交叉核对。任务目录来源于 Regular 数据镜像 [json.tarkov.dev/regular/tasks](https://json.tarkov.dev/regular/tasks)，详见 `POI-SOURCES.md`。

## 图片分发情况

未随数据收录图片（每条记录的 `image` 均为 `null`）。搜索结果中虽有 Wiki 图片引用，但没有下载具体图片文件；游戏截图／图片版权及社区 Wiki 上传图片许可，不能从 Wiki 代码许可证推定。没有使用物品图标、生成图、重构场景或未经核验的截图冒充地点图，因此没有图片资源可再分发，也没有图片署名条目。只有在核对具体文件页、作者署名要求及许可后，才应把 `image` 设为仓库内 `guides/...` 路径，并在 `imageCredit` 填写要求的署名。抓图脚本需明确提供图片直链和署名信息，且下载后会检查响应确为图片。
