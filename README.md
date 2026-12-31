# OC2DIYLevel Ingredient Variant Fix · 自制图食材版本修复

《胡闹厨房 2》[OC2DIYLevel](https://github.com/gua248/Overcooked2-LevelEditor) 自制关卡的 BepInEx 5 插件，处理原版和 DLC 的同名食材因编号不同而无法入锅、加料、烹饪、装盘或交单的问题。

## v0.5.0 按需匹配和食材来源检查

本分支把锅具和搅拌碗改为按需匹配，沿用 v0.4.0 的普通交单逻辑。对实际遇到的食材按关卡缓存名称和 DLC 前缀，不再预先扩充允许列表、克隆组合菜或枚举最多 64 种组合。只在指定检查期间兼容不同版本的同名食材，普通关卡和其他比较保持原行为。

新版规则更严格。只忽略大小写和不同的 `DLC数字_` 前缀，不合并仅有复数、空格、内部下划线或 `SO` 后缀差异的名称。此前靠宽松名称规则匹配的第三方地图需要实测。

食材来源检查只供排查。v0.5.0 默认开启，之后的版本默认关闭，需要时在配置文件 `[Diagnostics]` 下设置 `CheckSources = true`。升级不会改动已有配置，不需要检查的话请手动改为 `false`。

开启后，进入自制关卡，房主首次生成普通订单时会扫描场上可见食材箱和后续加工形态。每种订单首次出现时检查其必需原料，日志位于 `BepInEx/LogOutput.log`，搜索 `[crate audit]`。

- `Milk <- DLC11_Milk` 表示配方和食材箱用的是不同版本。
- `source unknown` 表示未在当前快照找到来源。酱料机、动态刷出的食材、可选配料和地图脚本都可能影响结果，不能据此认定关卡无法通关。
- 检查只记录提示，不修改订单或补发食材。关闭检查不影响修复功能。

退出游戏后用 [v0.5.0 发布附件](../../releases/tag/v0.5.0) 替换同名 DLL，回退时换回 v0.4.0 的 DLL。详见[对照测试和实机验证清单](tests/README.md)。

## 问题原因

游戏里很多食材有原版和 DLC 两份资源，例如 `Egg` / `DLC13_Egg`、`Orange` / `DLC04_Orange`、`MixedFlourEggChocolate` / `DLC13_MixedFlourEggChocolate`。它们外观相同，但 ID 不同，游戏按 ID 判断能否放入。

地图作者给某口锅或某个搅拌碗单独设置允许列表时，如果选的版本和本关食材箱给的不是同一份，这件厨具就会拒收。旁边没单独设置的厨具则正常，于是看起来像随机的 bug。

对本机安装的 400 多个自制关卡做静态扫描，在约 20 个关卡、15 个地图包里发现了这种不一致（锅里的土豆、奶酪、洋葱、鸡肉，搅拌碗里的橙子、草莓、鸡蛋面粉，煎锅里的巧克力面糊等）。

## 插件做了什么

锅具查找食材模型失败后，再按同名食材重试查询。搅拌碗在原有允许列表检查期间使用相同的版本规则。组合菜依然逐项检查各成分，允许不同版本混用，例如原版鸡蛋和 DLC 牛奶。

- 不改地图文件，地图更新后依然有效。
- 不放宽作者的限制：列表里没有的食材，仍然放不进去。
- 插件只在自制关卡生效。
- 可在 `BepInEx/LogOutput.log` 搜索 `mixer accepted` 和 `mixer rejected` 查看搅拌碗匹配记录。

### v0.4.0 普通订单交付

有些菜可以装盘，送到出餐口时仍然匹配不到订单。例如 `s_level_3` 的热巧克力配方使用 `Milk`，食材箱提供 `DLC11_Milk`。

游戏先在全部当前订单中按原规则查找。只有一次都没匹配到，插件才允许跨版本同名食材匹配，再调用一次游戏的订单查询。游戏仍负责检查餐具、配方结构和加工状态，并返回订单 ID 和剩余时间比例。插件不会再次提交菜品、移除订单或发放分数。

在 `BepInEx/LogOutput.log` 中搜索 `delivery lookup recovered` 可查看重试成功时的关卡和查询中遇到的食材版本。相同记录每个场景只打印一次，匹配日志每个场景最多 32 条。若没有日志，请先确认 `OC2DIYLevel Ingredient Variant Fix 0.5.0 loaded` 和配置中的 `Enabled = true`。

**适用范围**为使用普通订单队列的自制关卡。部落模式独立的喂食判定、托盘分格、缺失的地图资源和未列入允许列表的原料不在本次修复范围内。详见[测试结果及实机复现步骤](tests/README.md)。

### v0.3.0 配方检查

例如，`xqy_level_5` 和 `s_young_11` 的披萨可选配料表写的是 `Chicken`，食材箱提供的是 `DLC08_Chicken`。现在直接加料、容器间转移配料时都会识别这两种鸡肉。游戏仍会检查重复配料、数量上限和禁配组合。

装盘、烹饪台验证配方、查找食材模型时，先尝试原有判定。失败后只重试查询，不重复转移食物。新检查只对食材节点忽略 `DLC数字_` 前缀和大小写，保留烹饪阶段、器皿和配方结构。不会给缺少原料的地图自动添加原料，也不改交单计分逻辑。

在 `BepInEx/LogOutput.log` 搜索 `plate lookup recovered`、`topping accepted`、`topping rejected` 或 `cooking recipe recovered` 可查看命中记录。定位问题时请提供关卡、食材、制作步骤和房主或客机身份。

## 安装

- **OC2 MOD Manager**：已收录进[官方 MOD 源](https://github.com/CH3NGYZ/Overcooked-2-MOD-Manager-Repos)，在“DIYLevel 修复”分组里找到“自制图食材版本修复”安装即可。
- **手动**：从 [Releases](../../releases) 下载 `OC2DIYLevel-IngredientVariantFix.dll`，放进 `BepInEx/plugins/`。

从旧版升级请替换同名 DLL。用过独立测试补丁 `DiyAssemblyFix.dll` 的玩家，请先移除该测试补丁，再启动游戏。

前置：BepInEx 5、OC2DIYLevel 0.11.x。联机时请所有玩家都安装相同版本，否则双方对“能否放入”的判断可能不一致。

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

传入 `-GameDir` 时还会用本机 BepInEx 的 HarmonyX 在模拟对象上运行 `tests/AssemblyChecksTests.cs`，检查装盘、直接加料、倒料、烹饪验证、模型查找、禁配、交单和异常后的状态恢复。这些测试无法验证实际游玩、联机同步或其他 MOD 的组合效果。

## 关卡扫描工具

只读扫描本机所有自制关卡，列出厨具允许列表与食材箱版本不一致的位置（需要 `pip install UnityPy`）：

```powershell
python tools/scan2.py "D:\Steam\steamapps\common\Overcooked! 2" report.json
```

## English

Version 0.5.0 compares ingredients on demand without cloning recipes. Only different DLC prefixes and case are ignored. The optional `[Diagnostics] CheckSources` audit checks required ingredients against a snapshot of active pickup crates when standard orders appear. Unknown sources may be scripted or dynamic. The audit is on by default in 0.5.0 and off in later builds. Existing config files keep their value. See `tests/README.md` for limitations.

Version 0.4.0 retries a failed standard order lookup with same-named DLC ingredients. Exact matches take priority across the queue. The game selects the order and computes the time remaining. The plugin never repeats delivery or awards points. Horde feeding, tray slot selection and missing map assets are outside this fix. Offline tests passed. In-game and multiplayer behavior remain unverified.

Version 0.3.0 added plating, direct and transferred toppings, cooking checks and model lookups. Remove the standalone test plugin `DiyAssemblyFix.dll` before upgrading. Use the same version on all peers.

A BepInEx 5 plugin for Overcooked! 2 DIY levels. Many ingredients exist as both a base-game and a DLC asset with different uIDs. When a level author restricts a pan/pot/mixer to one variant while the level's crates hand out the other, that utensil rejects the food. In DIY levels only, this plugin adds the same-named variants of every entry already on a utensil's allowed list (composite batters/cooked items also accept ingredients from mixed versions). It never accepts food that isn't on the list in some variant.

Install it from OC2 MOD Manager (listed in the official repositories as "DIYLevel Ingredient Variant Fix") or drop the DLL from [Releases](../../releases) into `BepInEx/plugins/`.

## License

MIT
