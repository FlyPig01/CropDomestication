# 作物驯化 · Crop Domestication

## 玩法 · Gameplay

适用于 RimWorld 1.7 的作物育种模组。每收获一株自己播种的作物，就为该作物积累 1 点驯化点。用这些点数升级耐温、丰产、长寿、光照适应、发光、耐贫瘠、环境抗性和美观；每种作物独立成长，同一存档里的所有地图共享品系。第一次升级需要 50 点，之后逐级提高，最高时每级 1,000 点。

为了兼容性和省事，模组直接修改整个作物品系的定义，让升级后的数值由游戏原有的信息显示直接读取，不必逐株维护容易出错的状态。同种的野生作物也使用这份品系定义，所以会跟着变强；但驯化点只来自你亲手播种并收获的作物。

环境抗性达到 5 级后，作物不再受枯萎病和有毒尘埃伤害，已有的枯萎病会被清除，还能在污染土地上生长。光照适应达到 1 级后，会被光照杀死的作物会免疫光照伤害。升级后的温度、产量等数值会直接显示在游戏里的植株信息和种植菜单中，安装 Nice Plants Menu 时也会同步。

发光是第八个方向，需要先有 1 级光照适应。1 级让作物发出白色光，之后每级把发光半径扩大 0.6 格，最高到原版的 40 格上限；亮度按原版光照规则逐格计算，最亮处封顶 50%。

默认 100% 倍率时，第一次升级需要 50 点；每级按总等级增加 50，原价封顶 1,000 点。在「选项 → 模组设置 → 作物驯化」里可以先设定所有作物的默认「升级所需点数倍率」，再为个别作物勾选并单独设置；范围 10%–100%，默认 100%。每棵作物只有一个实际倍率，它只改变之后购买该作物升级时需要的驯化点，不改等级、每级效果、已有驯化点或开发者按钮；下一级价格、进度条和升级提醒也使用同一个实际倍率，设置会自动保存。

开启游戏开发者模式后，品系窗口会多出「-1 级」「+1 级」按钮：它们免费调整当前选中的等级，不扣也不退驯化点；等级仍会计入之后的正常升级价格，并随存档保存。关闭开发者模式只会隐藏按钮，不会回滚改动。

RimWorld 1.7 mod for breeding your own crop cultivars. Every successful harvest of a player-sown plant earns 1 domestication point for that crop. Spend points to improve temperature tolerance, yield, longevity, light adaptation, glow, poor-soil tolerance, hazard resistance, and beauty. Each crop grows its own cultivar, shared by all maps in a save. The first upgrade costs 50 points; each later upgrade costs more, up to 1,000 points per upgrade.

For compatibility and convenience, the mod changes the whole cultivar definition directly, so the game's existing info displays read the upgraded values without maintaining error-prone per-plant state. Wild plants of the same species share that definition and get stronger too, but only crops you sow and harvest earn domestication points.

At Hazard Resistance level 5, a crop is fully immune to blight and toxic fallout, clears existing blight, and can grow on polluted terrain. At Light Adaptation level 1, crops that would die from light become immune to light damage. Upgraded temperatures, yield, and other values show up directly in the game's plant info and growing menus; Nice Plants Menu picks them up as well.

Glow is the eighth direction and requires Light adaptation level 1. Level 1 makes a crop glow white; each level extends its glow radius by 0.6 tiles, up to the vanilla 40-tile limit. Brightness follows the vanilla light rules and peaks at 50%.

At the default 100% multiplier, the first upgrade costs 50 points; each later level adds 50, up to a base cap of 1,000. In Options → Mod settings → Crop Domestication, you can set a default point-cost multiplier for all crops, then tick individual crops to give them their own value (10%–100%, default 100%). Each crop has one effective multiplier. It changes only the points needed for future purchases for that crop; levels, per-level effects, existing points and the developer buttons are unchanged. The next cost, progress bar and upgrade letter all use that same effective multiplier, and settings are saved automatically.

With RimWorld's developer mode enabled, the cultivar window also shows "-1 level" and "+1 level" buttons. They change the selected level for free: no domestication points are spent or refunded, but the level still counts toward future normal upgrade prices and is saved. Turning developer mode off hides the buttons without undoing the changes.

[Steam 创意工坊 · Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3850257664) · [中文工坊文案](docs/workshop-zh-CN.txt) · [English Workshop description](docs/workshop-en.txt)

其他语言 · Other languages: [Русский](docs/workshop-ru.txt) · [한국어](docs/workshop-ko.txt) · [日本語](docs/workshop-ja.txt) · [Deutsch](docs/workshop-de.txt) · [Français](docs/workshop-fr.txt) · [Español](docs/workshop-es.txt) · [Português (Brasil)](docs/workshop-pt-BR.txt) · [Polski](docs/workshop-pl.txt) · [Türkçe](docs/workshop-tr.txt) · [繁體中文](docs/workshop-zh-TW.txt)

## 依赖与构建 · Requirements and build

需要 RimWorld 1.7、Harmony 和 .NET 10 SDK。以下命令在仓库根目录运行。将游戏目录与 Harmony DLL 路径替换为你的安装位置。

Requires RimWorld 1.7, Harmony, and the .NET 10 SDK. Run the commands below from the repository root and use the paths for your installation.

```powershell
$rimWorldDir = 'D:\steam\steamapps\common\RimWorld'
$harmonyAssembly = 'D:\steam\steamapps\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll'
dotnet build ./Source/CropDomestication.csproj -c Release `
    "-p:RimWorldDir=$rimWorldDir" "-p:HarmonyAssembly=$harmonyAssembly"
```

手动安装时，将仓库中的 `About/` 和 `1.7/` 复制到 `RimWorld/Mods/CropDomestication/`，再将 `Source/bin/Release/net10.0/CropDomestication.dll` 放到该模组的 `1.7/Assemblies/`。游戏内启用 Harmony 和作物驯化，使用一个作物驯化副本。

For a manual install, copy `About/` and `1.7/` into `RimWorld/Mods/CropDomestication/`. Place the built `Source/bin/Release/net10.0/CropDomestication.dll` in the installed mod's `1.7/Assemblies/` directory. Enable Harmony and one copy of Crop Domestication in the in-game mod list.

[Harmony on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077)

## 致谢 · Credits

由 chenyifei 开发和维护。作物育种的玩法灵感来自 Adamas 的《Plant genetics》。感谢 JamEstHamEst 接手维护续更版。

Developed and maintained by chenyifei. The crop-breeding concept was inspired by Adamas's Plant genetics. Thanks to JamEstHamEst for maintaining the continued edition.

[Plant genetics](https://steamcommunity.com/sharedfiles/filedetails/?id=3049746470) · [Plant genetics (Continued)](https://steamcommunity.com/sharedfiles/filedetails/?id=3537990347)

## 许可证 · License

作物驯化当前源码和本项目的原创内容采用 MIT 许可证。RimWorld 和 Harmony 为外部依赖，各自适用其许可证。

The current Crop Domestication source and original project content are licensed under the MIT License. RimWorld and Harmony are external dependencies under their own licenses.

Copyright © 2026 chenyifei. [许可证全文 · Full license](LICENSE)
