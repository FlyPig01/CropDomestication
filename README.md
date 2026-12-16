# 作物驯化 · Crop Domestication

## 玩法 · Gameplay

适用于 RimWorld 1.7 的作物育种模组。每收获一株自己播种的作物，就为该作物积累 1 点驯化点。用这些点数升级耐温、丰产、速生、长寿、耐阴、耐贫瘠、环境抗性和美观；每种作物独立成长，同一存档里的所有地图共享品系。第一次升级需要 50 点，之后逐级提高，最高时每级 1,000 点。

品系直接按作物种类来改：为了让升级后的数值与游戏原有的信息显示保持兼容，也免得逐株维护状态、让显示容易出错，模组直接修改整个作物的品系定义。因此，同种的野生作物也会跟着变强；但驯化点只来自你亲手播种并收获的作物。

环境抗性达到 5 级后，作物不再受枯萎病和有毒尘埃伤害，已有的枯萎病会被清除，还能在污染土地上生长；这项升级到此圆满。耐贫瘠达到 5 级，除了树木，作物可以种进水培盆。升级后的温度、生长时间、产量等数值会直接显示在游戏里的植株信息和种植菜单中，安装 Nice Plants Menu 时也会同步。

RimWorld 1.7 mod for breeding your own crop cultivars. Every successful harvest of a player-sown plant earns 1 domestication point for that crop. Spend points to improve temperature tolerance, yield, growth speed, longevity, shade tolerance, poor-soil tolerance, hazard resistance, and beauty. Each crop grows its own cultivar, shared by all maps in a save. The first upgrade costs 50 points; each later upgrade costs more, up to 1,000 points per upgrade.

The cultivar is changed directly at the crop-species level: to keep upgraded values compatible with the game's own info displays, and to avoid maintaining per-plant state where it is easy to show wrong values, the mod modifies the whole cultivar definition. Wild plants of the same species therefore get stronger too, but only crops you sow and harvest earn domestication points.

At Hazard Resistance level 5, a crop is fully immune to blight and toxic fallout, clears existing blight, and can grow on polluted terrain; that upgrade is then complete. At Poor Soil Tolerance level 5, any crop except trees can be grown in hydroponics. Upgraded temperatures, growth time, yield, and other values show up directly in the game's plant info and growing menus; Nice Plants Menu picks them up as well.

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
