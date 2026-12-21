# Custom Rust Map Generator (Ferrite)

This branch targets the **new-engine** branch of Rust Dedicated Server on Windows x64. Keep the **Preview** folder next to **CustomGeneratorLauncher.exe**. Select the server folder containing RustDedicated.exe and bin/Ferrite.Procedural.dll. The preview process uses the .NET runtime bundled with that server.

Build with the .NET 11 SDK. Copy the launcher and its Preview folder from CustomGenerator.Launcher/bin/Release, then put CustomGenerator/bin/Release/CustomGenerator.dll into HarmonyMods in the launcher folder. Keep CustomGenerator.Server.dll for the live server only.

    dotnet build CustomGenerator.sln -c Release -p:RustServerDir=D:/server/rust-new-engine

![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/hammzat/HarmonyCustomGenerator/total?style=for-the-badge&color=blue)
[![Boosty](https://img.shields.io/badge/Support%20on-Boosty-orange?style=for-the-badge)](https://boosty.to/aristocratos)

Allows you to generate semi-custom maps on default Rust generator.

Download the latest build from [Releases](https://github.com/hammzat/HarmonyCustomGenerator/releases). For installation, full config reference and monument swap instructions, see the [wiki](https://github.com/hammzat/HarmonyCustomGenerator/wiki).

> ⚠️ The mod is for **map generation only**: once the map is saved it shuts the server down. Don't keep it on a live server.

For help, report issue and etc. join [our discord](https://discord.gg/xUdpkm8RUS).
 
### Features

1. QoL (Quality of Life)
- [x] Disable AI navmesh generation on start (faster startup)

2. Map Settings
- [x] Generate map over default limits
> Don't generate maps larger than 6000!  
> Rust client won't be able to process them and will just display as a 6000 map with flying prefabs and monuments

- [x] Generate new map every time
- [x] Save map in specific folder
- [x] Save map with specific name
  
3. Generator
- [x] Try to generate Road Ring on any map
- [x] Enable/Disable roadside monuments
- [x] Enable/Disable roadside objects
- [x] Try to generate Rail Ring on any map
- [x] Enable/Disable railside monuments
- [ ] Enable/Disable railside objects (option exists in the config but has no effect yet)
- [x] Remove car wrecks near roads
- [x] Remove rivers
- [x] Remove tunnel entrances
- [x] Remove underground tunnels
- [x] Remove large powerlines
- [x] Scale river width
- [x] Configure tier percentages (Tier0, Tier1, Tier2)
- [x] Configure biome percentages (Arid, Temperate, Tundra, Arctic + Jungle separately)
- [x] Generate unique environment (oasis, canyons, lakes)

4. Monuments
- [ ] Full monument placement configuration
- [x] Configure distances between monuments
- [x] Configure specific monument counts
- [x] Monument placement filters (biome, splat, topology)
- [x] Choose prefabs inside a monument group (include / exclude / number of copies)
- [x] Override a group's prefab path, ignore the vanilla world-size count multiplier

5. Map Image Generator
- [x] Generate splat/height map
- [x] Generate monument names
- [x] Generate map grid
- [x] Configurable scale, ocean margin, grid and names (or turn the preview off)

6. Additional Features
- [x] Custom Monuments
  - Place your own RustEdit monuments (`.map` or `.prefab`) at new spots, with their terrain
  - Stamp or flatten terrain, copy textures, topology and holes
  - Placement checks: height, slope, distances, biome/topology filter
- [x] RustEdit IO (wires) of custom and swapped monuments, wired on the live server by `CustomGenerator.Server.dll`
- [x] Monument Swapping
  - Replace vanilla monuments with custom ones
  - Swap specific monument types (e.g., replace Outpost with custom version)
  - Keep original monument positions and connections
- [x] Save both map versions (with and without swaps)
- [x] Generation report: placed monuments, custom monuments, swaps, warnings (in the log and next to the map)
- [x] Config editor in the browser: `HarmonyConfig/CustomGenerator.editor.html`, no install needed
- [x] Launcher (`CustomGeneratorLauncher.exe`): generate maps from the browser, live log, last run with preview and report, presets
- [x] Config in English or Russian, switchable in the config itself
- [x] Config validation with warnings in the log, automatic backup on update

### Configuration
All features are configured in `HarmonyConfig/CustomGenerator.json` (created on the first run). The easiest way: unpack the release into any folder and run `CustomGeneratorLauncher.exe`. It opens the config editor in your browser and generates maps with your Rust server, which gets the mod only for the time of a generation. Every option is described in the [wiki](https://github.com/hammzat/HarmonyCustomGenerator/wiki), and monument swapping has its own page: [Monument swap](https://github.com/hammzat/HarmonyCustomGenerator/wiki/Monument-swap).

### License
[MIT](LICENSE) with the [Commons Clause](https://commonsclause.com/): use it, change it, fork it and share it for free, including on servers that make money (VIP, donations). What isn't allowed is selling the mod itself, or a paid product or service built mostly on it (for example, paid map generation with this mod). Keep the license and the copyright notice in copies.

------
### Authors and Credits
- [@aristocratos](https://github.com/hammzat)
  - For support join to [discord server](https://discord.gg/xUdpkm8RUS)
 
Thanks to:
- bmgjet
- I4IgO Kurasaki
- FlySelf (rustmaps custom prefabs)
