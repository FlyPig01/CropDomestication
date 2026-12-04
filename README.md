# 作物驯化 · Crop Domestication

适用于 RimWorld 1.7 的作物品系模组。每成功收获一株玩家播种的作物，就为该物种积累 1 点驯化点。用驯化点升级耐寒、耐热、产量、寿命、光照需求、贫瘠适应、枯萎病抗性和美观度。同一种作物在同一存档的各张地图共享进度。

RimWorld 1.7 mod for improving crop cultivars. Each successful harvest of a player-sown plant earns one domestication point for its species. Spend those points to improve cold tolerance, heat tolerance, yield, lifespan, light requirements, poor-soil tolerance, blight resistance, and beauty. All maps within a save share the cultivar progress for each species.

[Steam 创意工坊 · Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3850257664) · [中文工坊文案](docs/workshop-zh-CN.txt) · [English Workshop description](docs/workshop-en.txt)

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

作物驯化源码和随本项目发布的原创内容采用 GNU GPL v3.0（`GPL-3.0-only`）。RimWorld 和 Harmony 为外部依赖，各自适用其许可证。

Crop Domestication's source and original project content are licensed under GNU GPL v3.0 (`GPL-3.0-only`). RimWorld and Harmony are external dependencies under their own licenses.

Copyright © 2026 chenyifei. [许可证全文 · Full license](LICENSE)
