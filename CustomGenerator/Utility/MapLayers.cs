using HarmonyLib;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEngine;

using static CustomGenerator.ExtConfig;
namespace CustomGenerator.Utility
{
    // Layers for the launcher's map viewer, next to the map image: <map>.layers.json. Grids are gzip + base64,
    // row 0 = south, x = west to east, in map coordinates (the image's ocean margin is described, not included).
    //   topology  int32 per cell, the game's topology bits (names in topologyNames)
    //   biome     byte per cell, index of the strongest biome (biomeNames)
    //   spawns    byte per cell, 255 where a fresh player can spawn (the game's character spawn filter, away from monuments)
    //   ores      byte per cell, 0..255 density of the ore spawn populations
    internal static class MapLayers
    {
        private const int MaxRes = 1024, SpawnRes = 512, OreRes = 512;
        private static readonly AccessTools.FieldRef<TerrainPath, List<MonumentInfo>> _monuments = AccessTools.FieldRefAccess<TerrainPath, List<MonumentInfo>>("Monuments");
        private static List<MonumentInfo> AllMonuments() => (TerrainMeta.Path == null ? null : _monuments(TerrainMeta.Path)) ?? new List<MonumentInfo>();

        public static void Export(string mapName, string imageFile, int imageSize, int margin, int mapRes) {
            var watch = Stopwatch.StartNew();
            try {
                var topologyMap = TerrainMeta.TopologyMap;
                var biomeMap = TerrainMeta.BiomeMap;
                if (topologyMap == null || biomeMap == null) { Logging.Warning("Map layers: the terrain maps aren't ready, skipped"); return; }

                int res = Math.Min(MaxRes, Mathf.NextPowerOfTwo(Math.Max(256, (int)World.Size / 4)));
                var topology = new byte[res * res * 4];
                var biome = new byte[res * res];
                for (int z = 0; z < res; z++) {
                    float nz = (z + 0.5f) / res;
                    for (int x = 0; x < res; x++) {
                        float nx = (x + 0.5f) / res;
                        int i = z * res + x;
                        int bits = topologyMap.GetTopology(nx, nz);
                        topology[i * 4] = (byte)bits; topology[i * 4 + 1] = (byte)(bits >> 8); topology[i * 4 + 2] = (byte)(bits >> 16); topology[i * 4 + 3] = (byte)(bits >> 24);
                        biome[i] = (byte)biomeMap.GetBiomeMaxIndex(nx, nz);
                    }
                }

                var data = new Dictionary<string, object> {
                    ["version"] = 1,
                    ["size"] = World.Size,
                    ["image"] = imageFile,
                    ["imageSize"] = imageSize,
                    ["margin"] = margin,
                    ["mapRes"] = mapRes,
                    ["res"] = res,
                    ["topologyNames"] = Enum.GetValues(typeof(TerrainTopology.Enum)).Cast<TerrainTopology.Enum>()
                        .Where(x => Convert.ToInt64(x) != 0).ToDictionary(x => x.ToString(), x => Convert.ToInt64(x)),
                    ["biomeNames"] = new[] { "Arid", "Temperate", "Tundra", "Arctic", "Jungle" },
                    ["topology"] = Pack(topology),
                    ["biome"] = Pack(biome),
                    ["monuments"] = Monuments(),
                };

                var spawns = PlayerSpawns(SpawnRes);
                if (spawns != null) data["spawns"] = new Dictionary<string, object> { ["res"] = SpawnRes, ["data"] = Pack(spawns) };
                var ores = Ores(OreRes, out var oreNames);
                if (ores != null) data["ores"] = new Dictionary<string, object> { ["res"] = OreRes, ["data"] = Pack(ores), ["populations"] = oreNames };

                string path = Paths.Get("mapimages", mapName + ".layers.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(data));
                Logging.Info($"Map layers saved to {path} in {watch.Elapsed.TotalSeconds:0.0}s ({res}x{res}" + (spawns == null ? ", no player spawns" : "") + (ores == null ? ", no ore spawns" : "") + ")");
            }
            catch (Exception ex) {
                Logging.Error("Map layers: failed", ex);
            }
        }

        // Where SpawnHandler would put a fresh player: its character filter above the cutoff, at least 50 m from monuments
        private static byte[] PlayerSpawns(int res) {
            var handler = SingletonComponent<SpawnHandler>.Instance;
            if (handler == null || handler.CharacterSpawn == null) return null;
            var filter = handler.CharacterSpawn;
            float cutoff = handler.CharacterSpawnCutoff;
            var monuments = AllMonuments().Where(x => x != null)
                .Select(x => (info: x, center: x.transform.position, reach: x.Bounds.extents.magnitude * Mathf.Max(1f, x.transform.lossyScale.x) + 50f)).ToList();
            var map = new byte[res * res];
            Vector3 origin = TerrainMeta.Position, size = TerrainMeta.Size;
            int allowed = 0, nearMonuments = 0;
            for (int z = 0; z < res; z++) {
                for (int x = 0; x < res; x++) {
                    float nx = (x + 0.5f) / res, nz = (z + 0.5f) / res;
                    if (filter.GetFactor(nx, nz) <= cutoff) continue;
                    allowed++;
                    var pos = new Vector3(origin.x + nx * size.x, 0f, origin.z + nz * size.z);
                    pos.y = TerrainMeta.HeightMap.GetHeight(pos);
                    bool near = false;
                    foreach (var m in monuments) {
                        float dx = m.center.x - pos.x, dz = m.center.z - pos.z;
                        if (dx * dx + dz * dz > m.reach * m.reach) continue;
                        if (m.info.Distance(pos) < 50f) { near = true; break; }
                    }
                    if (!near) map[z * res + x] = 255; else nearMonuments++;
                }
            }
            Logging.Info($"Map layers: player spawns {allowed - nearMonuments} of {res * res} cells ({nearMonuments} more are near monuments), cutoff {cutoff}, filter: splat {filter.SplatType}, biome {filter.BiomeType}, any {filter.TopologyAny}, all {filter.TopologyAll}, not {filter.TopologyNot}");
            return map;
        }

        // Ore nodes spawn at runtime from populations; their base map is where and how dense they can appear
        private static byte[] Ores(int res, out List<string> names) {
            names = new List<string>();
            var handler = SingletonComponent<SpawnHandler>.Instance;
            if (handler == null) return null;
            var all = Traverse.Create(handler).Field("AllSpawnPopulations").GetValue<SpawnPopulationBase[]>() ?? handler.SpawnPopulations;
            // resource/ores, ores_sand, ores_snow: "ores" as a whole word of the folder ("forest" has it inside)
            var word = new System.Text.RegularExpressions.Regex(@"(^|[/_\s])ores([/_\s]|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var ores = (all ?? new SpawnPopulationBase[0]).Where(x => x != null && word.IsMatch(string.IsNullOrEmpty(x.ResourceFolder) ? x.name ?? "" : x.ResourceFolder)).ToList();
            if (ores.Count == 0) return null;
            var map = new byte[res * res];
            foreach (var population in ores) {
                byte[] values;
                try { values = population.GetBaseMapValues(res); } catch (Exception ex) { Logging.Warning($"Map layers: ore population {population.name} failed: {ex.Message}"); continue; }
                if (values == null || values.Length != map.Length) continue;
                string label = string.IsNullOrEmpty(population.ResourceFolder) ? population.name : population.ResourceFolder;
                if (!names.Contains(label)) names.Add(label);
                for (int i = 0; i < map.Length; i++) if (values[i] > map[i]) map[i] = values[i];
            }
            return names.Count > 0 ? map : null;
        }

        private static List<Dictionary<string, object>> Monuments() {
            var list = new List<Dictionary<string, object>>();
            foreach (var m in AllMonuments()) {
                if (m == null) continue;
                var p = m.transform.position;
                bool shown = m.shouldDisplayOnMap;
                list.Add(new Dictionary<string, object> {
                    ["name"] = MapImageRender.GetMonumentName(m), ["x"] = Math.Round(p.x), ["z"] = Math.Round(p.z),
                    ["kind"] = m.IsSafeZone ? "safe" : !shown ? "hidden" : m.Type == MonumentType.Lighthouse || m.Type == MonumentType.WaterWell || m.Type == MonumentType.Roadside ? "small" : "regular",
                    ["prefab"] = Path.GetFileNameWithoutExtension(m.name ?? ""),
                });
            }
            foreach (var custom in tempData.customMonuments)
                list.Add(new Dictionary<string, object> { ["name"] = custom.Key, ["x"] = Math.Round(custom.Value.x), ["z"] = Math.Round(custom.Value.z), ["kind"] = "custom" });
            return list;
        }

        private static string Pack(byte[] bytes) {
            using (var memory = new MemoryStream()) {
                using (var gzip = new GZipStream(memory, CompressionMode.Compress, true)) gzip.Write(bytes, 0, bytes.Length);
                return Convert.ToBase64String(memory.ToArray());
            }
        }
    }
}
