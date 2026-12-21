using CustomGenerator.Utility;
using HarmonyLib;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

using static CustomGenerator.ExtConfig;
namespace CustomGenerator.Patches
{
    // "Monument positions": a monument of a PlaceMonuments group goes into a circle picked on the map, or exactly to a point.
    // Before the group runs, the game's own TryFindSpawn looks for a spot for it, with every check it normally does,
    // but its random positions come from the circle (transpiler below). Placed prefabs are taken out of the group's
    // candidates, so the group doesn't place them a second time and places only what's left of its target count.
    // Mode Relaxed then looks again without the tier, the filters and the distances; Force puts it at the center.
    // Every group's prefabs also go to CustomGenerator.monuments.json: what the editor needs to show where they can stand.
    [HarmonyPatch]
    internal static class MonumentZones
    {
        private static readonly MethodInfo TryFindSpawn = AccessTools.Method(typeof(PlaceMonuments), "TryFindSpawn");
        private static readonly MethodInfo GetDistanceInfo = AccessTools.Method(typeof(PlaceMonuments), "GetDistanceInfo");
        private static readonly Type SpawnInfo = AccessTools.Inner(typeof(PlaceMonuments), "SpawnInfo");
        private static readonly AccessTools.FieldRef<PlaceMonuments, int> TargetCount = AccessTools.FieldRefAccess<PlaceMonuments, int>("TargetCount");
        private static readonly AccessTools.FieldRef<TerrainPath, List<MonumentInfo>> Monuments = AccessTools.FieldRefAccess<TerrainPath, List<MonumentInfo>>("Monuments");
        public static readonly string CatalogLocation = Paths.Get("HarmonyConfig", "CustomGenerator.monuments.json");

        // The circle TryFindSpawn samples from while it runs for us; null = the whole map as usual
        private static MonumentPosition _zone;
        private static float _nextZ;
        // Prefab paths placed by us for the group running now, taken out of its candidates
        private static readonly HashSet<string> Placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Rules that found their prefab in some group, for the warning about the others
        private static readonly HashSet<MonumentPosition> Matched = new HashSet<MonumentPosition>();
        private static readonly Dictionary<string, object> Catalog = new Dictionary<string, object>();

        private static IEnumerable<MonumentPosition> Rules =>
            (Config.Monuments?.Positions ?? new List<MonumentPosition>()).Where(x => x != null && x.Enabled && !string.IsNullOrWhiteSpace(x.Prefab));

        private static MethodBase TargetMethod() => AccessTools.Method(typeof(PlaceMonuments), nameof(PlaceMonuments.Process));

        // After the group settings (Monuments.cs), so their TargetCount, filter and prefab rules are what we see
        [HarmonyPriority(Priority.Low)]
        private static bool Prefix(PlaceMonuments __instance, ref uint seed, bool __runOriginal) {
            Placed.Clear();
            if (!__runOriginal || World.Networked || TryFindSpawn == null || SpawnInfo == null) return __runOriginal;
            if (World.Size < __instance.MinWorldSize || string.IsNullOrWhiteSpace(__instance.ResourceFolder)) return true;

            var candidates = __instance.ResourceFolder.Split(',')
                .SelectMany(folder => Prefab.Load<MonumentInfo>("assets/bundled/prefabs/autospawn/" + folder.Trim() + "/") ?? new Prefab<MonumentInfo>[0])
                .Where(x => x?.Component != null).GroupBy(x => x.Name).Select(x => x.First()).ToList();
            foreach (var prefab in candidates) Describe(__instance, prefab);

            var rules = Rules.ToList();
            if (rules.Count == 0 || candidates.Count == 0) return true;

            var spawns = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(SpawnInfo));
            int placed = 0;
            foreach (var rule in rules) {
                var matching = candidates.Where(x => Path.GetFileNameWithoutExtension(x.Name).IndexOf(rule.Prefab.Trim(), StringComparison.OrdinalIgnoreCase) >= 0 && !Placed.Contains(x.Name)).ToList();
                if (matching.Count == 0) continue;
                Matched.Add(rule);
                var prefab = matching[(int)(SeedRandom.Value(ref seed) * matching.Count) % matching.Count];
                string name = Path.GetFileNameWithoutExtension(prefab.Name);
                string where = rule.Radius > 0f ? $"within {rule.Radius:0} m of ({rule.X:0}, {rule.Z:0})" : $"at ({rule.X:0}, {rule.Z:0})";

                Vector3 pos; Quaternion rot; Vector3 scale;
                if (Find(__instance, prefab, rule, spawns, ref seed, out pos, out rot, out scale)) {
                    Logging.Generation($"Monument position: {name} {where}: placed at ({pos.x:0}, {pos.z:0})");
                } else {
                    string why = Diagnose(__instance, prefab, rule, spawns, ref seed);
                    if (ZoneMode.AllowsRelaxed(rule.Mode) && FindRelaxed(prefab, rule, spawns, ref seed, out pos, out rot, out scale)) {
                        Logging.Warning($"Monument position: {name} {where}: no spot passes the game's rules ({why}), placed without the tier, filter and distance rules at ({pos.x:0}, {pos.z:0})");
                    } else if (ZoneMode.AllowsForce(rule.Mode)) {
                        if (!FindForced(prefab, rule, out pos, out rot, out scale, out string blocker)) {
                            Logging.Warning($"Monument position: {name} {where}: no spot passes the game's rules ({why}), and Force found no free ground near the center ({blocker} is there). Move the zone");
                            continue;
                        }
                        float moved = new Vector2(pos.x - rule.X, pos.z - rule.Z).magnitude;
                        Logging.Warning($"Monument position: {name} {where}: no spot passes the game's rules ({why}), forced " +
                            (moved < 1f ? "at the center" : $"{moved:0} m from the center at ({pos.x:0}, {pos.z:0}), clear of {blocker}"));
                    } else {
                        Logging.Warning($"Monument position: {name} {where}: no spot passes the game's rules ({why}). Make the zone bigger or move it, or set Mode to Relaxed or Force");
                        continue;
                    }
                }
                World.AddPrefab("Monument", prefab, pos, rot, scale);
                Placed.Add(prefab.Name);
                placed++;
            }
            if (placed == 0) return true;

            // The group places the rest. Its target is TargetCount times a curve of the map size; while it runs, the curve is 1
            // and TargetCount what's left, put back afterwards (the same step object runs every generation). 0 = no limit: it
            // places whatever fits, minus the prefabs placed here
            int target = Mathf.RoundToInt(TargetCount(__instance) * (__instance.TargetCountWorldSizeMultiplier?.Evaluate(World.Size) ?? 1f));
            if (target > 0) {
                if (target <= placed) { Logging.Generation($"{__instance.Description}: target of {target} reached by monument positions"); return false; }
                _restore = (__instance, TargetCount(__instance), __instance.TargetCountWorldSizeMultiplier);
                TargetCount(__instance) = target - placed;
                __instance.TargetCountWorldSizeMultiplier = AnimationCurve.Constant(0f, 100000f, 1f);
                Logging.Generation($"{__instance.Description}: {placed} of its {target} placed by monument positions, it places the other {target - placed}");
            }
            return true;
        }

        private static (PlaceMonuments group, int target, AnimationCurve curve)? _restore;

        private static void Finalizer() {
            Placed.Clear(); _zone = null;
            if (_restore is var (group, target, curve)) { TargetCount(group) = target; group.TargetCountWorldSizeMultiplier = curve; _restore = null; }
        }

        // Force: the zone's center, or the free ground closest to it. Never over a monument that is already there
        // (arctic bases, harbors and the like are placed before Main Monuments)
        private static bool FindForced(Prefab<MonumentInfo> prefab, MonumentPosition rule, out Vector3 pos, out Quaternion rot, out Vector3 scale, out string blocker) {
            var others = Monuments(TerrainMeta.Path) ?? new List<MonumentInfo>();
            bool wet = (prefab.Attribute ?? Prefab.DefaultAttribute).FindAll<WaterCheck>(prefab.ID).Length > 0;
            Vector3 origin = TerrainMeta.Position, size = TerrainMeta.Size;
            blocker = null;
            float reach = Mathf.Max(rule.Radius, 0f) + 500f;
            for (float ring = 0f; ring <= reach; ring += 25f) {
                int steps = ring == 0f ? 1 : Mathf.Max(8, Mathf.RoundToInt(ring * Mathf.PI * 2f / 40f));
                for (int k = 0; k < steps; k++) {
                    float angle = k * Mathf.PI * 2f / steps;
                    pos = new Vector3(rule.X + Mathf.Cos(angle) * ring, 0f, rule.Z + Mathf.Sin(angle) * ring);
                    if (pos.x < origin.x + 50f || pos.z < origin.z + 50f || pos.x > origin.x + size.x - 50f || pos.z > origin.z + size.z - 50f) continue;
                    rot = prefab.Object.transform.localRotation;
                    scale = prefab.Object.transform.localScale;
                    prefab.ApplyDecorComponents(ref pos, ref rot, ref scale);
                    pos.y = Mathf.Max(TerrainMeta.HeightMap.GetHeight(pos), 1f);
                    if (!wet && TerrainMeta.HeightMap.GetHeight(pos) < 0.5f) continue;
                    var obb = new OBB(pos, scale, rot, prefab.Component.Bounds);
                    var hit = others.FirstOrDefault(m => m != null && m.SqrDistance(obb) < 30f * 30f);
                    if (hit != null) { blocker = blocker ?? MonumentName(hit); continue; }
                    blocker = blocker ?? "nothing";
                    return true;
                }
            }
            pos = default; rot = default; scale = default;
            blocker = blocker ?? "water";
            return false;
        }

        private static string MonumentName(MonumentInfo m) {
            string name = m.name ?? "a monument";
            int cut = name.IndexOf(" (", StringComparison.Ordinal);
            return Path.GetFileNameWithoutExtension(cut > 0 ? name.Substring(0, cut) : name);
        }

        // The same rungs the game goes through for a monument it must place: full spacing first, then less, then fewer tier corners
        private static readonly (float spacing, int corners, bool adjacent)[] Rungs = {
            (1f, 3, false), (0.75f, 3, false), (0.5f, 3, false), (1f, 2, false), (0.5f, 2, false), (1f, 1, false), (0.5f, 1, false), (1f, 3, true), (0.5f, 3, true),
        };

        private static bool Find(PlaceMonuments group, Prefab<MonumentInfo> prefab, MonumentPosition rule, IList spawns, ref uint seed, out Vector3 pos, out Quaternion rot, out Vector3 scale) {
            pos = default; rot = default; scale = default;
            int attempts = rule.Radius > 0f ? 10000 : 400;
            _zone = rule;
            try {
                foreach (var rung in Rungs) {
                    var args = new object[] { prefab, spawns, seed, null, null,
                        Relax(group.MinDistanceSameType, rung.spacing), Relax(group.MinDistanceDifferentType, rung.spacing),
                        100000, rung.corners, rung.adjacent, attempts, null, null };
                    bool ok = (bool)TryFindSpawn.Invoke(group, args);
                    seed = (uint)args[2];
                    if (!ok) continue;
                    object spawn = args[11];
                    spawns.Add(spawn);
                    var t = Traverse.Create(spawn);
                    pos = t.Field("position").GetValue<Vector3>();
                    rot = t.Field("rotation").GetValue<Quaternion>();
                    scale = t.Field("scale").GetValue<Vector3>();
                    return true;
                }
                return false;
            }
            finally { _zone = null; }
        }

        private static float Relax(int configured, float relaxation) => configured <= 50 ? configured : Mathf.Max(configured * relaxation, 50f);

        // A random point of the zone in world meters
        private static Vector3 Sample(MonumentPosition zone, ref uint seed) {
            float angle = SeedRandom.Range(ref seed, 0f, Mathf.PI * 2f), r = zone.Radius * Mathf.Sqrt(SeedRandom.Value(ref seed));
            Vector3 origin = TerrainMeta.Position, size = TerrainMeta.Size;
            return new Vector3(Mathf.Clamp(zone.X + Mathf.Cos(angle) * r, origin.x, origin.x + size.x), 0f, Mathf.Clamp(zone.Z + Mathf.Sin(angle) * r, origin.z, origin.z + size.z));
        }

        // Why the zone failed: TryFindSpawn's checks in its order on points of the zone, counting the first one each point fails.
        // With the loosest rung (half the spacing, adjacent tier), so what's counted is what no rung could get past
        private static string Diagnose(PlaceMonuments group, Prefab<MonumentInfo> prefab, MonumentPosition rule, IList spawns, ref uint seed) {
            var counts = new Dictionary<string, int>();
            var dungeon = prefab.Component.DungeonEntrance;
            int samples = rule.Radius > 0f ? 300 : 60;
            for (int i = 0; i < samples; i++) {
                var pos = rule.Radius > 0f ? Sample(rule, ref seed) : new Vector3(rule.X, 0f, rule.Z);
                string reason = FirstFailure(group, prefab, spawns, pos, dungeon);
                counts[reason] = counts.TryGetValue(reason, out int n) ? n + 1 : 1;
            }
            return string.Join(", ", counts.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value * 100 / samples}%"));
        }

        private static string FirstFailure(PlaceMonuments group, Prefab<MonumentInfo> prefab, IList spawns, Vector3 pos, DungeonGridInfo dungeon) {
            if (group.Filter != null && group.Filter.GetFactor(TerrainMeta.NormalizeX(pos.x), TerrainMeta.NormalizeZ(pos.z)) <= 0f) return "group filter (biome/topology)";
            pos.y = TerrainMeta.HeightMap.GetHeight(pos);
            Quaternion rot = prefab.Object.transform.localRotation;
            Vector3 scale = prefab.Object.transform.localScale, ground = pos;
            prefab.ApplyDecorComponents(ref pos, ref rot, ref scale);
            if (GetDistanceInfo != null) {
                var info = Traverse.Create(GetDistanceInfo.Invoke(group, new object[] { spawns, prefab, pos, rot, scale, ground }));
                if (info.Field("minDistanceSameType").GetValue<float>() < Relax(group.MinDistanceSameType, 0.5f)) return "too close to the same kind";
                if (info.Field("minDistanceDifferentType").GetValue<float>() < Relax(group.MinDistanceDifferentType, 0.5f)) return "too close to other monuments";
            }
            if (!prefab.ApplyTerrainFilters(pos, rot, scale)) return "prefab filter (road, river, monument...)";
            if (!prefab.ApplyTerrainAnchors(ref pos, rot, scale, group.Filter)) return "uneven ground";
            if (!prefab.Component.CheckPlacement(pos, rot, scale, 1, true)) return $"tier (needs {prefab.Component.Tier})";
            if (!prefab.ApplyTerrainChecks(pos, rot, scale, group.Filter)) return "uneven ground";
            if (!prefab.ApplyWaterChecks(pos, rot, scale)) return "water";
            if (!prefab.ApplyEnvironmentVolumeChecks(pos, rot, scale) || prefab.CheckEnvironmentVolumes(pos, rot, scale, EnvironmentType.Underground | EnvironmentType.TrainTunnels)) return "tunnels or other volumes";
            return "stricter rungs or boat path";
        }

        // Relaxed: only what keeps the monument whole and dry. No group or prefab filter, no tier, no spacing beyond not overlapping
        // another monument. The closest passing point to the center wins
        private static bool FindRelaxed(Prefab<MonumentInfo> prefab, MonumentPosition rule, IList spawns, ref uint seed, out Vector3 best, out Quaternion bestRot, out Vector3 bestScale) {
            best = default; bestRot = default; bestScale = default;
            float bestDistance = float.MaxValue;
            var others = Monuments(TerrainMeta.Path) ?? new List<MonumentInfo>();
            int attempts = rule.Radius > 0f ? 3000 : 200, found = 0;
            bool wet = (prefab.Attribute ?? Prefab.DefaultAttribute).FindAll<WaterCheck>(prefab.ID).Length > 0;
            for (int i = 0; i < attempts && found < 16; i++) {
                var pos = rule.Radius > 0f ? Sample(rule, ref seed) : new Vector3(rule.X, 0f, rule.Z);
                pos.y = TerrainMeta.HeightMap.GetHeight(pos);
                Quaternion rot = prefab.Object.transform.localRotation;
                Vector3 scale = prefab.Object.transform.localScale;
                prefab.ApplyDecorComponents(ref pos, ref rot, ref scale);
                if (!prefab.ApplyTerrainAnchors(ref pos, rot, scale)) continue;
                if (!prefab.ApplyTerrainChecks(pos, rot, scale) || !prefab.ApplyWaterChecks(pos, rot, scale)) continue;
                if (!prefab.ApplyEnvironmentVolumeChecks(pos, rot, scale) || prefab.CheckEnvironmentVolumes(pos, rot, scale, EnvironmentType.Underground | EnvironmentType.TrainTunnels)) continue;
                var obb = new OBB(pos, scale, rot, prefab.Component.Bounds);
                // The group filter usually keeps monuments out of the sea; without it, one with no water points must stay on land
                if (!wet) {
                    int dry = 0;
                    foreach (var corner in new[] { obb.GetPoint(-1f, 0f, -1f), obb.GetPoint(-1f, 0f, 1f), obb.GetPoint(1f, 0f, -1f), obb.GetPoint(1f, 0f, 1f) })
                        if (TerrainMeta.HeightMap.GetHeight(corner) > 0f) dry++;
                    if (dry < 3 || TerrainMeta.HeightMap.GetHeight(pos) < 0.5f) continue;
                }
                if (others.Any(m => m != null && m.SqrDistance(obb) < 20f * 20f)) continue;
                found++;
                float distance = new Vector2(pos.x - rule.X, pos.z - rule.Z).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = pos; bestRot = rot; bestScale = scale; }
            }
            return found > 0;
        }

        // TryFindSpawn picks x, then z with SeedRandom.Range over the whole map. While a zone is active both come from it:
        // a uniform point in the circle, clamped to the map
        [HarmonyPatch]
        private static class Sampling {
            private static MethodBase TargetMethod() => TryFindSpawn;

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) {
                var range = AccessTools.Method(typeof(SeedRandom), nameof(SeedRandom.Range), new[] { typeof(uint).MakeByRefType(), typeof(float), typeof(float) });
                var replacements = new[] { AccessTools.Method(typeof(MonumentZones), nameof(RangeX)), AccessTools.Method(typeof(MonumentZones), nameof(RangeZ)) };
                int found = 0;
                foreach (var code in instructions) {
                    if (found < 2 && code.Calls(range)) { code.opcode = OpCodes.Call; code.operand = replacements[found++]; }
                    yield return code;
                }
                if (found < 2) Logging.Error("Monument positions: TryFindSpawn has changed, zones won't work");
            }
        }

        public static float RangeX(ref uint seed, float min, float max) {
            var zone = _zone;
            if (zone == null) return SeedRandom.Range(ref seed, min, max);
            float angle = SeedRandom.Range(ref seed, 0f, Mathf.PI * 2f);
            float r = zone.Radius * Mathf.Sqrt(SeedRandom.Value(ref seed));
            _nextZ = Mathf.Clamp(zone.Z + Mathf.Sin(angle) * r, min, max);
            return Mathf.Clamp(zone.X + Mathf.Cos(angle) * r, min, max);
        }

        public static float RangeZ(ref uint seed, float min, float max) => _zone == null ? SeedRandom.Range(ref seed, min, max) : _nextZ;

        // Placed prefabs out of the group's candidates, after every other filter
        [HarmonyPatch]
        private static class Candidates {
            private static MethodBase TargetMethod() => AccessTools.Method(typeof(Prefab), "FindPrefabNames");

            [HarmonyPriority(Priority.Last - 1)]
            private static void Postfix(ref string[] __result) {
                if (Placed.Count == 0 || __result == null) return;
                __result = __result.Where(x => !Placed.Contains(x)).ToArray();
            }
        }

        // ---------- catalog for the editor ----------
        // Everything the game checks about a spot that can be judged from the terrain alone, in the prefab's own frame
        // (meters, no rotation). The editor repeats the checks on the terrain preview.
        private static void Describe(PlaceMonuments group, Prefab<MonumentInfo> prefab) {
            string name = Path.GetFileNameWithoutExtension(prefab.Name);
            if (Catalog.ContainsKey(name)) return;
            try {
                var info = prefab.Component;
                var lib = prefab.Attribute ?? Prefab.DefaultAttribute;
                var bounds = info.Bounds;
                Func<Vector3, float[]> p = v => new[] { R(v.x), R(v.y), R(v.z) };
                Catalog[name] = new Dictionary<string, object> {
                    ["group"] = group.Description,
                    ["folder"] = group.ResourceFolder,
                    ["tier"] = (int)info.Tier,
                    ["minSame"] = group.MinDistanceSameType,
                    ["minOther"] = group.MinDistanceDifferentType,
                    ["filter"] = Filter(group.Filter),
                    ["bounds"] = new[] { R(bounds.center.x), R(bounds.center.z), R(bounds.extents.x), R(bounds.extents.z) },
                    ["scale"] = p(prefab.Object.transform.localScale),
                    ["yaw"] = R(prefab.Object.transform.localRotation.eulerAngles.y),
                    ["anchors"] = lib.FindAll<TerrainAnchor>(prefab.ID).Select(a => new Dictionary<string, object> {
                        ["p"] = p(a.worldPosition), ["ext"] = R(a.Extents), ["off"] = R(a.Offset), ["r"] = R(a.Radius) }).ToList(),
                    ["checks"] = lib.FindAll<TerrainCheck>(prefab.ID).Select(c => new Dictionary<string, object> {
                        ["p"] = p(c.worldPosition), ["ext"] = R(c.Extents), ["rot"] = c.Rotate }).ToList(),
                    ["filters"] = lib.FindAll<TerrainFilter>(prefab.ID).Select(f => new Dictionary<string, object> {
                        ["p"] = p(f.worldPosition), ["f"] = Filter(f.Filter), ["r"] = R(f.CheckTopologyRadius) }).ToList(),
                    ["water"] = lib.FindAll<WaterCheck>(prefab.ID).Select(w => new Dictionary<string, object> {
                        ["p"] = p(w.worldPosition), ["rot"] = w.Rotate }).ToList(),
                };
            }
            catch (Exception ex) { Logging.Warning($"Monument catalog: {name}: {ex.Message}"); }
        }

        private static Dictionary<string, int> Filter(SpawnFilter f) => f == null ? null : new Dictionary<string, int> {
            ["splat"] = (int)f.SplatType, ["biome"] = (int)f.BiomeType, ["any"] = (int)f.TopologyAny, ["all"] = (int)f.TopologyAll, ["not"] = (int)f.TopologyNot,
        };

        private static float R(float v) => (float)Math.Round(v, 2);

        // At the end of the generation: rules whose prefab no group had, and the catalog for the editor
        public static void Finish() {
            foreach (var rule in Rules.Where(x => !Matched.Contains(x)))
                Logging.Warning($"Monument position: no monument group has a prefab named like '{rule.Prefab}' on this map size (see the prefab names in the editor)");
            if (Catalog.Count == 0) return;
            try {
                // Merged with what earlier runs found, so groups that don't appear on this map size stay known
                var all = new Dictionary<string, object>();
                if (File.Exists(CatalogLocation))
                    try { all = JsonConvert.DeserializeObject<Dictionary<string, object>>(File.ReadAllText(CatalogLocation)) ?? all; } catch { }
                foreach (var item in Catalog) all[item.Key] = item.Value;
                File.WriteAllText(CatalogLocation, JsonConvert.SerializeObject(all));
            }
            catch (Exception ex) { Logging.Warning($"Monument catalog not saved: {ex.Message}"); }
        }
    }
}
