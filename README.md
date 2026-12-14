# OC2DIYLevel Ingredient Variant Fix · 自制图食材版本修复

《胡闹厨房 2》[OC2DIYLevel](https://github.com/gua248/Overcooked2-LevelEditor) 自制关卡的 BepInEx 5 插件，修复“明明是对的食材，锅 / 搅拌碗却放不进去”的一类问题。

## 问题原因

游戏里很多食材有原版和 DLC 两份资源，例如 `Egg` / `DLC13_Egg`、`Orange` / `DLC04_Orange`、`MixedFlourEggChocolate` / `DLC13_MixedFlourEggChocolate`。它们外观相同，但 ID 不同，游戏按 ID 判断能否放入。

地图作者给某口锅或某个搅拌碗单独设置允许列表时，如果选的版本和本关食材箱给的不是同一份，这件厨具就会拒收。旁边没单独设置的厨具则正常，于是看起来像随机的 bug。

对本机安装的 400 多个自制关卡做静态扫描，在约 20 个关卡、15 个地图包里发现了这种不一致（锅里的土豆、奶酪、洋葱、鸡肉，搅拌碗里的橙子、草莓、鸡蛋面粉，煎锅里的巧克力面糊等）。

## 插件做了什么

第一次往某件厨具放东西前，把它允许列表里每一项的**同名其它版本**也加进去。搅拌好、煮好的组合食材按成分替换版本，各成分可以来自不同版本（如原版鸡蛋 + DLC 牛奶）。

- 不改地图文件，地图更新后依然有效。
- 不放宽作者的限制：列表里没有的食材，仍然放不进去。
- 原版关卡和没有单独设置列表的厨具不受影响。
- 每件被补充的厨具会在 `BepInEx/LogOutput.log` 记一行 `+N variant(s)`，方便核对。

## 安装

- **OC2 MOD Manager**：已收录进[官方 MOD 源](https://github.com/CH3NGYZ/Overcooked-2-MOD-Manager-Repos)，在“DIYLevel 修复”分组里找到“自制图食材版本修复”安装即可。
- **手动**：从 [Releases](../../releases) 下载 `OC2DIYLevel-IngredientVariantFix.dll`，放进 `BepInEx/plugins/`。

前置：BepInEx 5、OC2DIYLevel 0.11.x。联机时请所有玩家都安装，否则双方对“能否放入”的判断可能不一致。

配置文件：`BepInEx/config/oc2.diylevel.ingredientvariantfix.cfg`，`Enabled = false` 可关闭。

## 构建

需要一份已安装 BepInEx 的游戏（引用游戏自带的程序集，不随仓库分发）。使用 Windows 自带的 C# 编译器，无需安装 SDK：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "D:\Steam\steamapps\common\Overcooked! 2"
```

输出：`bin/Release/OC2DIYLevel-IngredientVariantFix.dll`。

## 测试

```powershell
# 名称规则单元测试（C# 与 Python 各跑一遍，无需游戏）
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1
# 再加上：构建插件，并对本机所有自制关卡离线模拟插件效果（需要 pip install UnityPy）
powershell -ExecutionPolicy Bypass -File .\tests\run-tests.ps1 -GameDir "D:\Steam\steamapps\common\Overcooked! 2"
```

离线模拟（`tools/simulate.py`）是插件逻辑的 Python 移植，只读关卡文件、不运行游戏。对每件设置了允许列表的厨具，它用本关食材箱的食材做出列表里的每样东西，检查插件前被拒收的现在能放入，且没有放宽到无关食材。自定义菜谱一并模拟，汉堡、披萨、拼盘、三明治类可选配料菜谱除外。

在作者本机 377 个含厨具列表的关卡、4506 件厨具上（含 7540 个自定义菜谱条目）：78 处原本拒收的情况全部变为可放入，0 处误放宽。

## 关卡扫描工具

只读扫描本机所有自制关卡，列出厨具允许列表与食材箱版本不一致的位置（需要 `pip install UnityPy`）：

```powershell
python tools/scan2.py "D:\Steam\steamapps\common\Overcooked! 2" report.json
```

## English

A BepInEx 5 plugin for Overcooked! 2 DIY levels. Many ingredients exist as both a base-game and a DLC asset with different uIDs. When a level author restricts a pan/pot/mixer to one variant while the level's crates hand out the other, that utensil rejects the food. In DIY levels only, this plugin adds the same-named variants of every entry already on a utensil's allowed list (composite batters/cooked items also accept ingredients from mixed versions). It never accepts food that isn't on the list in some variant.

Install it from OC2 MOD Manager (listed in the official repositories as "DIYLevel Ingredient Variant Fix") or drop the DLL from [Releases](../../releases) into `BepInEx/plugins/`.

## License

MIT
