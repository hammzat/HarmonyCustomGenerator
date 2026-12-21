using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using CustomGenerator.Utility;
using Newtonsoft.Json.Linq;

namespace CustomGenerator
{
    public class ExtConfig {
        public static ConfigData Config;
        public static TempData tempData;
        private static readonly string CurrentVersion = "0.4.0";

        private static readonly string Location = Paths.Get("HarmonyConfig", "CustomGenerator.json");
        private static readonly string SchemaLocation = Paths.Get("HarmonyConfig", "CustomGenerator.schema.json");
        private static readonly string EditorLocation = Paths.Get("HarmonyConfig", "CustomGenerator.editor.html");

        static ExtConfig() => LoadConfig();

        public class ConfigData {
            // Lets editors (VS Code etc.) pick up the schema written next to the config
            [JsonProperty("$schema", Order = -3)]
            [Schema(ReadOnly = true)]
            public string SchemaPath = "./" + Path.GetFileName(SchemaLocation);

            [JsonProperty("Language (en/ru)", Order = -2)]
            [Desc("Config language. Change it and restart the server: keys are rewritten in this language, values are kept",
                  "Язык конфига. Измените и перезапустите сервер: ключи перепишутся на этом языке, значения сохранятся")]
            [Schema(Values = new[] { "en", "ru" })]
            public string Language = DetectLanguage();

            [Loc("Map Settings", "Настройки Карты")]
            public MapSettings mapSettings = new();

            [Loc("Map Image", "Превью Карты")]
            public MapImageSettings MapImage = new();

            [Loc("Main Generator", "Основной Генератор")]
            public GeneratorSettings Generator = new();

            [Loc("Swap Monuments", "Замена Монументов")]
            public SwapSettings Swap = new();

            [Loc("Monuments", "Монументы")]
            public MonumentSettings Monuments = new();

            [Loc("Custom Monuments", "Кастомные Монументы")]
            public CustomMonumentSettings CustomMonuments = new();

            [Loc("Map Requirements", "Требования к Карте")]
            public RequirementSettings Requirements = new();

            [JsonProperty(Order = -1)]
            [Desc("Mod version the config was written by. Don't edit", "Версия мода, которой записан конфиг. Не изменяйте")]
            [Schema(ReadOnly = true)]
            public string Version = CurrentVersion;
        }
        public sealed class MapSettings {
            [Loc("Generate new map everytime", "Генерировать новую карту каждый раз")]
            public bool GenerateNewMapEverytime = true;
            [Loc("Override Map Sizes (9000 not be changed to 6000)", "Принудительный размер карты (карта 9000 не сменится на 6000)")]
            public bool OverrideSizes = true;
            [Loc("Override Map Folder (saves to <Server Root>/maps/)", "Перезаписать папку с картой (<папка сервера>/maps/)")]
            [Desc("Save maps to maps/ next to the mod's files. With the launcher they always go to the launcher's maps/",
                  "Сохранять карты в maps/ рядом с файлами мода. С лаунчером они всегда идут в maps/ папки лаунчера")]
            public bool OverrideFolder = true;
            [Loc("Override Map Name", "Перезаписать название карты")]
            public bool OverrideName = true;
            [Loc("Map Name ({0} - size, {1} - seed)", "Название карты ({0} - размер, {1} - сид)")]
            public string MapName = "CustomGenerator{0}_{1}";
        }

        public sealed class MapImageSettings {
            [Loc("Enabled", "Включить")]
            public bool Enabled = true;
            [Loc("Scale (pixels per meter)", "Масштаб (пикселей на метр)")]
            [Desc("0.75 on a 4000 map gives a 3000 px map plus the ocean margin", "0.75 на карте 4000 даёт 3000 px карты плюс отступ океана")]
            [Schema(Min = 0.1, Max = 4)]
            public float Scale = 0.75f;
            [Loc("Ocean margin (pixels)", "Отступ океана (пиксели)")]
            [Desc("Ocean around the map on each side", "Океан вокруг карты с каждой стороны")]
            [Schema(Min = 0)]
            public int OceanMargin = 350;
            [Loc("Draw grid", "Рисовать сетку")]
            public bool Grid = true;
            [Loc("Draw monument names", "Подписывать монументы")]
            public bool MonumentNames = true;
            [Loc("Draw monument markers", "Рисовать маркеры монументов")]
            [Desc("A dot under each name, colored by kind: safe zone green, custom purple, small and roadside light, others orange",
                  "Точка под каждым названием, цвет по типу: безопасная зона зелёная, кастомный фиолетовый, малые и придорожные светлые, остальные оранжевые")]
            public bool MonumentMarkers = true;
            [Loc("Draw rails", "Рисовать железную дорогу")]
            public bool Rails = true;
            [Loc("Save layers", "Сохранять слои")]
            [Desc("For the launcher's map viewer: topology, tiers, biomes, player spawns, ore spawns and monuments, switched on and off over the map. Saves <name>.layers.json and the clean copy",
                  "Для просмотра карты в лаунчере: топология, тиры, биомы, спавны игроков, спавны руды и монументы, включаются и выключаются поверх карты. Сохраняет <имя>.layers.json и чистую копию")]
            public bool Layers = true;
            [Loc("Save a clean copy", "Сохранять чистую копию")]
            [Desc("Also save <name>.clean.png: the map without names, markers, rails, grid and the caption",
                  "Также сохранять <имя>.clean.png: карту без названий, маркеров, ЖД, сетки и подписи")]
            public bool SaveCleanCopy = false;
        }

        public sealed class GeneratorSettings {
            [Desc("Roads: ring road and roadside monuments/objects", "Дороги: кольцевая дорога и придорожные монументы/объекты")]
            public SimplePath Road = new();
            [Desc("Rails: ring rail and railside monuments", "Железная дорога: кольцо и монументы у железной дороги")]
            public SimplePath Rail = new();
            [Desc("Oases, canyons and lakes on any map size", "Оазисы, каньоны и озёра на любом размере карты")]
            public UniqueEnviroment UniqueEnviroment = new();
            [Loc("Land shape", "Форма суши")]
            [Desc("Reshapes the base terrain before everything else is placed: more or less land, higher or flatter mountains, wide beaches",
                  "Меняет исходный рельеф до того, как на него что-то ставится: больше или меньше суши, выше или ниже горы, широкие пляжи")]
            public LandShapeSettings LandShape = new();

            [Loc("Remove Rivers", "Удалить реки")]
            public bool RemoveRivers = false;
            [Loc("River width scale (1 = default)", "Множитель ширины рек (1 = по умолчанию)")]
            [Schema(Min = 0)]
            public float RiverWidthScale = 1f;

            [Loc("Max rivers (0 = vanilla)", "Максимум рек (0 = как в игре)")]
            [Desc("The game keeps at most 2 rivers, 3 on maps over 4000; jungle rivers don't count. More rivers need room: each one needs a slope to start and the spacing below",
                  "Игра оставляет не больше 2 рек, 3 на картах больше 4000; реки джунглей не считаются. Для большего числа нужно место: склон для начала и расстояние ниже")]
            [Schema(Min = 0, Max = 50)]
            public int MaxRivers = 0;
            [Loc("Min distance between rivers (m)", "Мин. расстояние между реками (м)")]
            [Desc("Vanilla 520. Less lets more rivers fit", "В игре 520. Меньше - поместится больше рек")]
            [Schema(Min = 50)]
            public float RiverSpacing = 520f;

            [Loc("Decor density (part of folder: multiplier)", "Плотность декора (часть папки: множитель)")]
            [Desc("More or fewer decor and resources by their folder under autospawn/, e.g. \"decor/iceberg\": 3, \"resource/ores\": 2, \"decor/v3_rock_formations\": 0.5. 0 = none",
                  "Больше или меньше декора и ресурсов по папке в autospawn/, например \"decor/iceberg\": 3, \"resource/ores\": 2, \"decor/v3_rock_formations\": 0.5. 0 = ни одного")]
            [Schema(Min = 0)]
            public Dictionary<string, float> DecorDensity = new Dictionary<string, float>();

            [Loc("Remove Car Wrecks around Road", "Удалить разбитые префабы машин около дороги")]
            public bool RemoveCarWrecks = false;
            [Loc("Allow building on road", "Разрешить строительство на дорогах")]
            public bool AllowRoadBuild = false;
            [Loc("Remove large powerlines", "Удалить большие ЛЭП")]
            public bool RemovePowerlines = false;
            [Loc("Remove tunnel entrances", "Удалить входы в туннели")]
            public bool RemoveTunnelsEntrances = false;

            [Loc("Remove underground tunnels (also removes entrances)", "Удалить подземные туннели (вместе со входами)")]
            public bool RemoveTunnels = false;
            [Loc("No rail link to the metro", "Без связи ЖД с метро")]
            [Desc("Tunnel entrances where the surface rail goes underground aren't placed: the surface rail and the metro stay apart. Entrances for players stay",
                  "Входы в туннели, где наземная ЖД уходит под землю, не ставятся: наземная ЖД и метро не связаны. Входы для игроков остаются")]
            public bool RemoveRailLinks = false;

            [Loc("Blocked prefabs", "Заблокированные префабы")]
            [Desc("Prefabs that never get on the map: a part of the path (\"decor/iceberg\", \"monument/cave/\"), a full path for an exact match, * for any text. Case doesn't matter. Doesn't touch custom monuments and the swap",
                  "Префабы, которые никогда не попадут на карту: часть пути (\"decor/iceberg\", \"monument/cave/\"), полный путь для точного совпадения, * для любого текста. Регистр не важен. Не трогает кастомные монументы и свап")]
            public List<string> BlockedPrefabs = new List<string>();
            [Loc("Remove rocks along the coast", "Убрать камни вдоль берега")]
            [Desc("No coastal rocks and cliffs on beaches and in the shallows, so coasts are free to build on. Same as adding decor/coastal_rocks, decor/cliff_coastal, decor/rock-waterside and decor/v2_rockbeachside to Blocked prefabs",
                  "Без прибрежных камней и скал на пляжах и на мелководье, чтобы на берегу было удобно строиться. То же, что добавить decor/coastal_rocks, decor/cliff_coastal, decor/rock-waterside и decor/v2_rockbeachside в Заблокированные префабы")]
            public bool RemoveShoreRocks = false;
            [Loc("Remove grass", "Убрать траву")]
            [Desc("Grass ground texture becomes dirt, so no grass grows. Changes the look of the map",
                  "Текстура травы становится землёй, и трава не растёт. Меняет вид карты")]
            public bool RemoveGrass = false;

            [Loc("Change percentages", "Изменить проценты")]
            public bool ModifyPercentages = false;
            [Loc("Tier Percentages (100 in total)", "Проценты Тиров (всего 100)")]
            [Schema(SumTo = 100)]
            public TierSettings Tier = new ();
            [Loc("Biome Percentages (Arid+Temperate+Tundra+Arctic = 100, Jungle is separate)", "Проценты Биомов (Пустыня+Умеренный+Тундра+Арктика = 100, Джунгли отдельно)")]
            [Schema(SumTo = 100, SumFields = "Arid,Temperate,Tundra,Arctic")]
            public BiomSettings Biom = new ();
        }

        public sealed class CustomMonumentSettings {
            [Loc("Enabled", "Включить")]
            public bool Enabled = false;
            [Loc("Folder with .map files (relative to server root)", "Папка с .map файлами (относительно папки сервера)")]
            public string Folder = "maps/custom";
            [Loc("List", "Список")]
            [Schema(ItemTitle = "Name,File", Addable = true)]
            public List<CustomMonument> List = new();
        }

        public class CustomMonument {
            [Desc("Place this monument", "Размещать этот монумент")]
            public bool Enabled = true;
            [Desc("Name on the in-game map, the map image and in the log, the file name is used if empty",
                  "Имя на карте в игре, на превью и в логе, если пусто - используется имя файла")]
            public string Name = "";
            [Desc("Name the monument on the in-game map with Name: adds a monument marker in the center, the file's own markers get Name too",
                  "Подписать монумент на карте в игре именем из Name: ставит монумент-маркер в центр, свои маркеры файла тоже получают Name")]
            public bool MapMarker = true;
            [Desc("File in the custom monuments folder, e.g. \"my_gas_station.map\" or \"my_gas_station.prefab\"",
                  "Файл в папке кастомных монументов, например \"my_gas_station.map\" или \"my_gas_station.prefab\"")]
            [Schema(Suggest = "customFiles")]
            public string File = "";
            [Desc("How many copies to place (fewer if there is no room)", "Сколько копий разместить (меньше, если не хватит места)")]
            [Schema(Min = 0)]
            public int Count = 1;

            [Desc("Footprint radius in meters, 0 = auto from prefab positions", "Радиус площадки в метрах, 0 = автоматически по префабам")]
            [Schema(Min = 0)]
            public float Radius = 0f;
            [Desc("Width of the transition ring between the monument terrain and the world, meters",
                  "Ширина переходного кольца между рельефом монумента и миром, в метрах")]
            [Schema(Min = 0)]
            public float Blend = 25f;
            [Desc("Stamp = terrain heights from the file, Flatten = flat pad, None = keep world terrain",
                  "Stamp = рельеф из файла, Flatten = ровная площадка, None = оставить рельеф мира")]
            [Schema(Values = new[] { "Stamp", "Flatten", "None" })]
            public string HeightMode = "Stamp";
            [Desc("Copy ground textures from the file", "Копировать текстуры земли из файла")]
            public bool CopySplat = false;
            [Desc("Copy topology from the file", "Копировать топологию из файла")]
            public bool CopyTopology = false;
            [Desc("Copy terrain holes (e.g. bunker entrances)", "Копировать дыры в рельефе (например, входы в бункеры)")]
            public bool CopyAlpha = true;
            [Desc("Rotate every copy randomly", "Поворачивать каждую копию случайно")]
            public bool RandomRotation = true;

            [Desc("Max height difference of the world terrain under the footprint, meters", "Макс. перепад высот рельефа мира под площадкой, в метрах")]
            [Schema(Min = 0)]
            public float MaxHeightDifference = 15f;
            [Desc("Min terrain height (above sea level) at the center", "Мин. высота рельефа (над уровнем моря) в центре")]
            public float MinHeight = 2f;
            [Desc("Max terrain height (above sea level) at the center", "Макс. высота рельефа (над уровнем моря) в центре")]
            public float MaxHeight = 150f;
            [Desc("Min distance to any other monument, meters", "Мин. расстояние до любого другого монумента, в метрах")]
            [Schema(Min = 0)]
            public int MinDistanceToMonuments = 150;
            [Desc("Min distance between copies of this monument, meters", "Мин. расстояние между копиями этого монумента, в метрах")]
            [Schema(Min = 0)]
            public int MinDistanceSameType = 500;
            [Desc("Where the monument may stand", "Где может стоять монумент")]
            public SpawnFilterCfg Filter = new SpawnFilterCfg();
            [Desc("Place it inside a circle picked on the map, or exactly at a point (radius 0). The checks above still apply, Mode says what to do when no spot passes them",
                  "Ставить внутри круга, выбранного на карте, или ровно в точке (радиус 0). Проверки выше работают, Mode говорит, что делать, если места нет")]
            [Schema(Zone = true)]
            public MapZone Zone = new MapZone();
        }

        // A circle on the map in meters from the map center: X to the east, Z to the north
        public static class ZoneMode {
            public const string Strict = "Strict", Relaxed = "Relaxed", Force = "Force";
            public static bool AllowsRelaxed(string mode) => string.Equals(mode, Relaxed, StringComparison.OrdinalIgnoreCase) || AllowsForce(mode);
            public static bool AllowsForce(string mode) => string.Equals(mode, Force, StringComparison.OrdinalIgnoreCase);
        }

        public sealed class MapZone {
            [Desc("Use the zone", "Использовать зону")]
            public bool Enabled = false;
            [Desc("Center, meters east of the map center (negative = west)", "Центр, метров к востоку от центра карты (минус = к западу)")]
            public float X = 0f;
            [Desc("Center, meters north of the map center (negative = south)", "Центр, метров к северу от центра карты (минус = к югу)")]
            public float Z = 0f;
            [Desc("Radius in meters. 0 = exactly at the point", "Радиус в метрах. 0 = ровно в точке")]
            [Schema(Min = 0)]
            public float Radius = 300f;
            [Desc("Strict = only where all the game's rules allow it. Relaxed = if the rules allow no spot in the zone, ignore the tier, the filter and the distances to other monuments, but not on water or steep ground. Force = if even that fails, at the center anyway, the ground under it is flattened",
                  "Strict = только там, где разрешают все правила игры. Relaxed = если по правилам места в зоне нет, игнорировать тир, фильтр и расстояния до других монументов, но не на воде и не на крутом склоне. Force = если и так нет, всё равно в центр, земля под ним выравнивается")]
            [Schema(Values = new[] { "Strict", "Relaxed", "Force" })]
            public string Mode = "Strict";
        }

        public sealed class MonumentPosition {
            [Desc("Use this position", "Использовать эту позицию")]
            public bool Enabled = true;
            [Desc("Part of the prefab name, e.g. \"launch_site_1\", \"harbor_2\", \"airfield\". The first prefab of its group that matches is placed in the zone, the group places the rest as usual",
                  "Часть имени префаба, например \"launch_site_1\", \"harbor_2\", \"airfield\". Первый подходящий префаб своей группы ставится в зону, остальное группа ставит как обычно")]
            [Schema(Suggest = "allPrefabs")]
            public string Prefab = "";
            [Desc("Center, meters east of the map center (negative = west)", "Центр, метров к востоку от центра карты (минус = к западу)")]
            public float X = 0f;
            [Desc("Center, meters north of the map center (negative = south)", "Центр, метров к северу от центра карты (минус = к югу)")]
            public float Z = 0f;
            [Desc("Radius in meters. 0 = exactly at the point", "Радиус в метрах. 0 = ровно в точке")]
            [Schema(Min = 0)]
            public float Radius = 300f;
            [Desc("Strict = only where all the game's rules allow it. Relaxed = if the rules allow no spot in the zone, ignore the tier, the filter and the distances to other monuments, but not on water or steep ground. Force = if even that fails, at the center anyway, the ground under it is flattened",
                  "Strict = только там, где разрешают все правила игры. Relaxed = если по правилам места в зоне нет, игнорировать тир, фильтр и расстояния до других монументов, но не на воде и не на крутом склоне. Force = если и так нет, всё равно в центр, земля под ним выравнивается")]
            [Schema(Values = new[] { "Strict", "Relaxed", "Force" })]
            public string Mode = "Strict";
        }

        public sealed class RequirementSettings {
            [Loc("Enabled", "Включить")]
            public bool Enabled = false;
            [Desc("\"part of name\": N - the map needs at least N such monuments. Prefab names like \"launch_site\", \"harbor\", \"airfield_1\" or a custom monument's Name",
                  "\"часть имени\": N - на карте должно быть не меньше N таких монументов. Имена префабов, например \"launch_site\", \"harbor\", \"airfield_1\", или Name кастомного монумента")]
            [Schema(Min = 1, Suggest = "monuments")]
            public Dictionary<string, int> Monuments = new Dictionary<string, int>();
            [Desc("Reroll: generate again with a random seed until the map has everything (only with the launcher). Warn: keep the map, list what's missing",
                  "Reroll: генерировать заново со случайным сидом, пока на карте не будет всего (только через лаунчер). Warn: оставить карту, перечислить чего нет")]
            [Schema(Values = new[] { "Reroll", "Warn" })]
            public string OnMissing = "Reroll";
            [Desc("Attempts in total, the first one included. After the last one the map is kept as it is",
                  "Всего попыток, вместе с первой. После последней карта остаётся как есть")]
            [Schema(Min = 1, Max = 100)]
            public int MaxAttempts = 10;
        }

        public sealed class SwapSettings {
            [Loc("Enabled", "Включить")]
            public bool Enabled = false;
            [Loc("Save both maps (with swap and without)", "Сохранить обе карты (с заменой и без)")]
            public bool SaveBothMaps = false;
        }

        public class MonumentSettings
        {
            [Loc("Enabled", "Включить")]
            public bool Enabled = false;
            [Loc("MonumentList", "Лист монументов")]
            [Schema(ItemTitle = "Description,Folder")]
            public List<Monument> monuments = new ();
            [Loc("Monument positions", "Позиции монументов")]
            [Desc("Put a monument in a zone or at a point picked on the map. Works even with Enabled off",
                  "Поставить монумент в зону или в точку, выбранную на карте. Работает и при выключенном Enabled")]
            [Schema(ItemTitle = "Prefab", Addable = true, Zone = true)]
            public List<MonumentPosition> Positions = new ();
        }

        public class Monument {
            [Desc("true = apply the settings below, false = keep the group vanilla", "true = применить настройки ниже, false = оставить группу стандартной")]
            public bool ShouldChange;
            [Desc("false = don't generate the group at all (needs ShouldChange: true)", "false = не генерировать группу вообще (нужен ShouldChange: true)")]
            public bool Generate;
            [Desc("Group name (for the log)", "Название группы (для лога)")]
            public string Description;
            [Desc("Group path in the bundles, the group is found by it. Don't change, use OverrideFolder",
                  "Путь группы в бандлах, по нему ищется группа. Не изменяйте, используйте OverrideFolder")]
            [Schema(ReadOnly = true)]
            public string Folder;

            [Desc("Min map size for the group to appear, 0 = any", "Мин. размер карты, на котором появляется группа, 0 = любой")]
            [Schema(Min = 0)]
            public int MinWorldSize = 0;
            [Desc("How many monuments to place, 0 = every prefab of the group", "Сколько монументов разместить, 0 = все префабы группы")]
            [Schema(Min = 0)]
            public int TargetCount = 0;

            [JsonConverter(typeof(StringEnumConverter))]
            [Desc("Placement preference relative to the same group: Max = far, Min = close, Any = no preference",
                  "Предпочтение размещения относительно своей группы: Max = подальше, Min = поближе, Any = без разницы")]
            public PlaceMonuments.DistanceMode distanceSame = PlaceMonuments.DistanceMode.Max;
            [Desc("Min distance to monuments of the same group, meters", "Мин. расстояние до монументов своей группы, в метрах")]
            [Schema(Min = 0)]
            public int MinDistanceSameType = 500;

            [JsonConverter(typeof(StringEnumConverter))]
            [Desc("Placement preference relative to other groups: Max = far, Min = close, Any = no preference",
                  "Предпочтение размещения относительно других групп: Max = подальше, Min = поближе, Any = без разницы")]
            public PlaceMonuments.DistanceMode distanceDifferent = PlaceMonuments.DistanceMode.Any;
            [Desc("Min distance to monuments of other groups, meters", "Мин. расстояние до монументов других групп, в метрах")]
            [Schema(Min = 0)]
            public int MinDistanceDifferentType = 0;

            [Desc("Where the monument may stand", "Где может стоять монумент")]
            public SpawnFilterCfg Filter = new SpawnFilterCfg();

            [Desc("Different path inside the game bundles (not on disk), relative to assets/bundled/prefabs/autospawn/, comma separated. Empty = vanilla",
                  "Другой путь в бандлах игры (не на диске), относительно assets/bundled/prefabs/autospawn/, через запятую. Пусто = стандартный")]
            public string OverrideFolder = "";
            [Desc("Keep only prefabs whose name (without folder) contains one of these strings, e.g. \"harbor_1\". Empty = all",
                  "Оставить только префабы, в имени которых (без папки) есть одна из строк, например \"harbor_1\". Пусто = все")]
            [Schema(Suggest = "prefabs")]
            public List<string> IncludePrefabs = new List<string>();
            [Desc("Remove prefabs whose name contains one of these strings", "Убрать префабы, в имени которых есть одна из строк")]
            [Schema(Suggest = "prefabs")]
            public List<string> ExcludePrefabs = new List<string>();
            [Desc("\"part of name\": N - how many copies of the prefab go to the candidate pool, 0 = none",
                  "\"часть имени\": N - сколько копий префаба попадёт в пул кандидатов, 0 = ни одной")]
            [Schema(Min = 0, Suggest = "prefabs")]
            public Dictionary<string, int> PrefabCopies = new Dictionary<string, int>();
            [Desc("true = place exactly TargetCount (vanilla scales it by map size, curve defined only up to 6000)",
                  "true = ставить ровно TargetCount (игра умножает его на коэффициент размера карты, заданный только до 6000)")]
            public bool IgnoreWorldSizeMultiplier = false;

            [JsonIgnore]
            public bool HasPrefabRules => IncludePrefabs.Count > 0 || ExcludePrefabs.Count > 0 || PrefabCopies.Count > 0;
        }
        //private struct DistanceInfo {
        //    public float minDistanceSameType;
        //    public float maxDistanceSameType;
        //    public float minDistanceDifferentType;
        //    public float maxDistanceDifferentType;
        //    public float minDistanceDungeonEntrance;
        //    public float maxDistanceDungeonEntrance;
        //}
        public class SpawnFilterCfg
        {
            [Desc("true = use this filter instead of the vanilla one", "true = использовать этот фильтр вместо стандартного")]
            public bool Enabled = false;
            [Desc("Allowed ground textures, empty = any", "Разрешённые текстуры земли, пусто = любые")]
            [Schema(Enum = typeof(TerrainSplat.Enum))]
            public List<string> SplatType = new List<string>();
            [Desc("Allowed biomes, empty = any", "Разрешённые биомы, пусто = любые")]
            [Schema(Enum = typeof(TerrainBiome.Enum))]
            public List<string> BiomeType = new List<string>();
            [Desc("At least one of these topologies, empty = any", "Хотя бы одна из этих топологий, пусто = любая")]
            [Schema(Enum = typeof(TerrainTopology.Enum))]
            public List<string> TopologyAny = new List<string>();
            [Desc("All of these topologies, empty = no condition", "Все эти топологии, пусто = без условия")]
            [Schema(Enum = typeof(TerrainTopology.Enum))]
            public List<string> TopologyAll = new List<string>();
            [Desc("None of these topologies, empty = no condition", "Ни одной из этих топологий, пусто = без условия")]
            [Schema(Enum = typeof(TerrainTopology.Enum))]
            public List<string> TopologyNot = new List<string>();
        }
        public class SimplePath {
            [Desc("Master switch: false = vanilla, other fields are ignored", "Главный переключатель: false = как в игре, остальные поля игнорируются")]
            public bool ShouldChange = true;
            [Desc("The ring. false = no ring on any map size", "Кольцо. false = без кольца на любом размере карты")]
            public bool Enabled = true;
            [Desc("Generate the ring on any map size (vanilla: large maps only)", "Генерировать кольцо на любом размере карты (в игре - только на больших)")]
            public bool GenerateRing = true;
            [Desc("Roadside/railside monuments: gas stations, supermarkets, stations, etc.", "Монументы у дороги/железной дороги: заправки, супермаркеты, станции и т.д.")]
            public bool GenerateSideMonuments = true;
            [Desc("Road only: roadside objects. Does nothing for Rail", "Только для Road: придорожные объекты. Для Rail ни на что не влияет")]
            public bool GenerateSideObjects = false;
        }
        public class UniqueEnviroment {
            [Desc("Master switch: false = vanilla (only on maps 4000-4500+)", "Главный переключатель: false = как в игре (только на картах от 4000-4500)")]
            public bool ShouldChange = true;
            public bool GenerateOasis = true;
            public bool GenerateCanyons = true;
            public bool GenerateLakes = true;
        }

        public sealed class LandShapeSettings {
            [Loc("Land level (m)", "Уровень суши (м)")]
            [Desc("Raises (+) or lowers (-) the whole terrain against the sea. +10 turns shallow water into land: bigger islands, fewer straits. -10 floods lowlands: smaller islands, more of them. The map edge stays ocean",
                  "Поднимает (+) или опускает (-) весь рельеф относительно моря. +10 превращает мелководье в сушу: острова больше, проливов меньше. -10 топит низины: острова меньше и их больше. Край карты остаётся океаном")]
            [Schema(Min = -60, Max = 60)]
            public float LandLevel = 0f;
            [Loc("Mountain height (1 = default)", "Высота гор (1 = по умолчанию)")]
            [Desc("Multiplies the height of everything above sea level. 0.5 = low hills, 1.5 = tall mountains",
                  "Умножает высоту всего, что выше уровня моря. 0.5 = низкие холмы, 1.5 = высокие горы")]
            [Schema(Min = 0.2, Max = 3)]
            public float MountainHeight = 1f;
            [Loc("Flat beaches (m)", "Плоские пляжи (м)")]
            [Desc("Land up to this height above the sea gets flatter, so coasts become wide beaches instead of slopes. 0 = off, 5-15 is a good range",
                  "Суша до этой высоты над морем становится площе, и берега превращаются в широкие пляжи вместо склонов. 0 = выкл, хорошо 5-15")]
            [Schema(Min = 0, Max = 40)]
            public float BeachHeight = 0f;
            [Loc("Shallow shelf (m)", "Мелководье (м)")]
            [Desc("Water down to this depth gets shallower, so there's a wide strip of shallow water along the coasts. 0 = off",
                  "Вода до этой глубины становится мельче, и вдоль берегов появляется широкая полоса мелководья. 0 = выкл")]
            [Schema(Min = 0, Max = 40)]
            public float ShelfDepth = 0f;
            [Loc("Fill inland sea", "Засыпать внутренние моря")]
            [Desc("Land below sea level that isn't connected to the ocean (salt water lakes inside islands) is raised just above the sea",
                  "Суша ниже уровня моря, не связанная с океаном (солёные озёра внутри островов), поднимается чуть выше моря")]
            public bool FillInlandSea = false;
            [Loc("Volcano height (m, 0 = none)", "Высота вулкана (м, 0 = нет)")]
            [Desc("A lone cone with a crater on the land point furthest from the water. 150-250 looks right",
                  "Одинокий конус с кратером в точке суши, дальше всего от воды. Хорошо смотрится 150-250")]
            [Schema(Min = 0, Max = 400)]
            public float VolcanoHeight = 0f;
            [Loc("Volcano radius (m)", "Радиус вулкана (м)")]
            [Desc("Smaller on a narrow island, so the cone stays on land", "Меньше на узком острове, чтобы конус остался на суше")]
            [Schema(Min = 100, Max = 1500)]
            public float VolcanoRadius = 450f;
            [Loc("Islands near the coast", "Острова у берега")]
            [Desc("How many small islands to add in the sea along the coasts, away from the map edge. 0 = none",
                  "Сколько маленьких островов добавить в море вдоль берегов, вдали от края карты. 0 = нет")]
            [Schema(Min = 0, Max = 40)]
            public int IslandCount = 0;
            [Loc("Island size (m)", "Размер островов (м)")]
            [Desc("Radius of an island; each one is 70-130% of it. 120-250 gives room for a base or a small monument",
                  "Радиус острова, каждый получается 70-130% от него. 120-250 — место под базу или небольшой монумент")]
            [Schema(Min = 50, Max = 500)]
            public float IslandSize = 180f;
            [Loc("Island distance from the coast (m)", "Расстояние островов от берега (м)")]
            [Desc("Islands stand at most this far from the coast, and always at least 40 m away from it",
                  "Острова стоят не дальше этого от берега и всегда хотя бы в 40 м от него")]
            [Schema(Min = 50, Max = 1500)]
            public float IslandDistance = 300f;
            [Loc("Heightmap file", "Файл карты высот")]
            [Desc("Your own terrain instead of Rust's: a grayscale PNG (8 or 16 bit) or RAW (16 bit) from heightmaps/. Black = the lowest point, white = the highest. Leave empty for a normal map. Everything above still applies on top",
                  "Свой рельеф вместо рельефа Rust: серая PNG (8 или 16 бит) или RAW (16 бит) из папки heightmaps/. Чёрный = самая низкая точка, белый = самая высокая. Пусто = обычная карта. Всё, что выше, применяется поверх")]
            [Schema(Suggest = "heightmaps")]
            public string Heightmap = "";
            [Loc("Heightmap: black is (m)", "Карта высот: чёрный это (м)")]
            [Desc("Height of black in the heightmap. Sea level is 0, the deepest Rust goes is -500",
                  "Высота чёрного цвета на карте высот. Уровень моря 0, глубже -500 в Rust не бывает")]
            [Schema(Min = -500, Max = 500)]
            public float HeightmapMin = -60f;
            [Loc("Heightmap: white is (m)", "Карта высот: белый это (м)")]
            [Desc("Height of white in the heightmap. Rust maps usually top out at 150-300",
                  "Высота белого цвета на карте высот. Горы на картах Rust обычно до 150-300")]
            [Schema(Min = -500, Max = 500)]
            public float HeightmapMax = 240f;

            public bool HasChanges() => LandLevel != 0f || MountainHeight != 1f || BeachHeight > 0f || ShelfDepth > 0f || FillInlandSea || VolcanoHeight > 0f
                || IslandCount > 0 || !string.IsNullOrWhiteSpace(Heightmap);

            public Shared.ShapeOptions Options(uint seed) => new Shared.ShapeOptions {
                LandLevel = LandLevel, MountainHeight = MountainHeight, BeachHeight = BeachHeight, ShelfDepth = ShelfDepth, FillInlandSea = FillInlandSea,
                IslandCount = IslandCount, IslandSize = IslandSize, IslandDistance = IslandDistance,
                VolcanoHeight = VolcanoHeight, VolcanoRadius = VolcanoRadius, Seed = seed,
            };
        }

        public sealed class TierSettings {
            [Schema(Min = 0)] public float Tier0 = 30f;
            [Schema(Min = 0)] public float Tier1 = 30f;
            [Schema(Min = 0)] public float Tier2 = 40f;
        }

        public sealed class BiomSettings {
            [Schema(Min = 0)] public float Arid = 40f;
            [Schema(Min = 0)] public float Temperate = 15f;
            [Schema(Min = 0)] public float Tundra = 15f;
            [Schema(Min = 0)] public float Arctic = 30f;
            [Desc("Separate from the others, 0-100", "Отдельно от остальных, 0-100")]
            [Schema(Min = 0, Max = 100)] public float Jungle = 50f;
        }

        public sealed class TempData {
            public uint mapsize = 0;
            public uint mapseed = 0;
            public bool mapGenerated = false;
            public TerrainTexturing terrainTexturing;
            public TerrainMeta terrainMeta;
            public TerrainPath terrainPath;
            public List<KeyValuePair<string, Vector3>> customMonuments = new();
        }

        private static JsonSerializerSettings SerializerSettings(string language) => new() {
            ContractResolver = new LocalizedContractResolver(language),
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            Formatting = Formatting.Indented,
        };

        private static string DetectLanguage() =>
            CultureInfo.CurrentCulture.TwoLetterISOLanguageName == "ru" ? "ru" : "en";

        private static void LoadConfig() {
            tempData = new TempData();

            // The folders people put their files into, so they're easy to find
            foreach (var folder in new[] { Paths.Get("HarmonyConfig"), Paths.Get("maps", "custom"), Paths.Get("maps", "prefabs"), Paths.Get("heightmaps") })
                Directory.CreateDirectory(folder);

            if (!File.Exists(Location)) {
                Logging.Info("Config file not found, creating the default one");
                LoadDefaultConfig();
            } else try {
                string raw = File.ReadAllText(Location);
                Config = Deserialize(raw);

                if (Config.Version != CurrentVersion) {
                    string backupPath = Location + $".{Config.Version}.backup";
                    File.WriteAllText(backupPath, raw);
                    Logging.Config($"Config version {Config.Version} -> {CurrentVersion}, backup saved to {backupPath}");
                    Config.Version = CurrentVersion;
                }

                // Rewrites the file with new options and keys in the selected language
                SaveConfig();
                Logging.Config("Configuration loaded successfully");
            } catch (Exception ex) {
                Logging.Error("Failed to load configuration", ex);
                string brokenPath = Location + $".broken-{DateTime.Now:yyyyMMdd-HHmmss}";
                File.Copy(Location, brokenPath, true);
                Logging.Config($"Broken config saved to {brokenPath}, loading default configuration...");
                LoadDefaultConfig();
            }

            Validate();
        }

        // Keys in either language are accepted, missing keys keep their defaults
        private static ConfigData Deserialize(string raw) {
            string language = JObject.Parse(raw).Value<string>("Language (en/ru)") ?? DetectLanguage();
            return JsonConvert.DeserializeObject<ConfigData>(raw, SerializerSettings(language));
        }

        private static void LoadDefaultConfig() {
            try
            {
                Config = new ConfigData();
                SaveConfig();
                Logging.Config("Default configuration created successfully");
            }
            catch (Exception ex)
            {
                Logging.Error("Failed to create default configuration", ex);
            }
        }

        public static void SaveConfig() => SaveConfig(Config);

        private static void SaveConfig(ConfigData data) {
            string json = null;
            try
            {
                json = JsonConvert.SerializeObject(data, SerializerSettings(data.Language));
                File.WriteAllText(Location, json);
                Logging.Config("Configuration saved successfully");
            }
            catch (Exception ex)
            {
                Logging.Error("Failed to save configuration", ex);
            }
            SaveSchema(data, json);
        }

        // Adds the monument groups of this Rust version that the config doesn't have yet: all of them on the first run,
        // new ones after a game update. Existing groups keep their settings, the list follows the game's order.
        public static void MergeMonumentGroups(List<Monument> found) {
            var added = MergeGroups(Config.Monuments.monuments, found, out var missing);
            foreach (var group in missing)
                Logging.Warning($"Monument group '{group.Description}' ({group.Folder}) is not in this Rust version, kept in the config but has no effect");
            if (added.Count == 0) return;
            Logging.Config($"Added {added.Count} monument groups to the config: {string.Join(", ", added.Select(x => x.Description))}");

            // Merge into the file as the user wrote it, so runtime fixes from Validate don't end up in it
            ConfigData file;
            try { file = Deserialize(File.ReadAllText(Location)); }
            catch (Exception ex) { Logging.Error("Failed to re-read the config, monument groups not saved", ex); return; }
            MergeGroups(file.Monuments.monuments, found.Select(x => JsonConvert.DeserializeObject<Monument>(JsonConvert.SerializeObject(x))).ToList(), out _);
            SaveConfig(file);
        }

        private static List<Monument> MergeGroups(List<Monument> list, List<Monument> found, out List<Monument> missing) {
            // Match by Folder, each config entry is used once (the game may have several groups with one folder)
            missing = new List<Monument>(list);
            var added = new List<Monument>();
            var result = new List<Monument>();
            foreach (var group in found) {
                var existing = missing.FirstOrDefault(x => x.Folder == group.Folder);
                if (existing != null) { missing.Remove(existing); result.Add(existing); }
                else { added.Add(group); result.Add(group); }
            }
            result.AddRange(missing);
            list.Clear();
            list.AddRange(result);
            return added;
        }

        // Regenerated on every save, so they always match the mod version and the config's language
        private static void SaveSchema(ConfigData data, string json) {
            try {
                var schema = ConfigSchema.Build(typeof(ConfigData), new LocalizedContractResolver(data.Language), data.Language == "ru");
                File.WriteAllText(SchemaLocation, schema.ToString(Formatting.Indented));
                if (json != null) ConfigEditor.Write(EditorLocation, schema, json, data.CustomMonuments?.Folder);
            } catch (Exception ex) {
                Logging.Error("Failed to save config schema or editor", ex);
            }
        }

        // Fixes values the generator can't use. Changes are runtime-only, the file keeps what the user wrote.
        private static void Validate() {
            var gen = Config.Generator;

            if (Config.Language != "en" && Config.Language != "ru") {
                Logging.Warning($"Unknown language '{Config.Language}', expected 'en' or 'ru'");
            }

            try { string.Format(Config.mapSettings.MapName, 0, 0); }
            catch (FormatException) {
                Logging.Warning($"Map name '{Config.mapSettings.MapName}' has invalid placeholders (only {{0}} and {{1}} allowed), using default");
                Config.mapSettings.MapName = new MapSettings().MapName;
            }

            var image = Config.MapImage ??= new MapImageSettings();
            if (image.Scale < 0.1f || image.Scale > 4f) {
                Logging.Warning($"Map image scale must be 0.1-4 (got {image.Scale}), using {Mathf.Clamp(image.Scale, 0.1f, 4f)}");
                image.Scale = Mathf.Clamp(image.Scale, 0.1f, 4f);
            }
            if (image.OceanMargin < 0) {
                Logging.Warning($"Map image ocean margin must be >= 0 (got {image.OceanMargin}), using 0");
                image.OceanMargin = 0;
            }

            var req = Config.Requirements ??= new RequirementSettings();
            req.Monuments ??= new Dictionary<string, int>();
            foreach (var key in req.Monuments.Keys.Where(x => string.IsNullOrWhiteSpace(x) || req.Monuments[x] < 1).ToList()) {
                Logging.Warning($"Map requirements: '{key}': {req.Monuments[key]} skipped, needs a name and a count of at least 1");
                req.Monuments.Remove(key);
            }
            if (req.OnMissing != "Reroll" && req.OnMissing != "Warn") {
                Logging.Warning($"Map requirements: OnMissing must be Reroll or Warn (got '{req.OnMissing}'), using Reroll");
                req.OnMissing = "Reroll";
            }
            if (req.MaxAttempts < 1 || req.MaxAttempts > 100) {
                Logging.Warning($"Map requirements: MaxAttempts must be 1-100 (got {req.MaxAttempts}), using {Mathf.Clamp(req.MaxAttempts, 1, 100)}");
                req.MaxAttempts = Mathf.Clamp(req.MaxAttempts, 1, 100);
            }

            if (gen.MaxRivers < 0 || gen.MaxRivers > 50) {
                Logging.Warning($"Max rivers must be 0-50 (got {gen.MaxRivers}), using {Mathf.Clamp(gen.MaxRivers, 0, 50)}");
                gen.MaxRivers = Mathf.Clamp(gen.MaxRivers, 0, 50);
            }
            if (gen.RiverSpacing < 50f) {
                Logging.Warning($"Min distance between rivers must be at least 50 (got {gen.RiverSpacing}), using 50");
                gen.RiverSpacing = 50f;
            }
            gen.DecorDensity ??= new Dictionary<string, float>();
            gen.LandShape ??= new LandShapeSettings();
            var land = gen.LandShape;
            land.LandLevel = Mathf.Clamp(land.LandLevel, -60f, 60f);
            land.MountainHeight = Mathf.Clamp(land.MountainHeight, 0.2f, 3f);
            land.BeachHeight = Mathf.Clamp(land.BeachHeight, 0f, 40f);
            land.ShelfDepth = Mathf.Clamp(land.ShelfDepth, 0f, 40f);
            land.VolcanoHeight = Mathf.Clamp(land.VolcanoHeight, 0f, 400f);
            land.VolcanoRadius = Mathf.Clamp(land.VolcanoRadius, 100f, 1500f);
            land.IslandCount = Mathf.Clamp(land.IslandCount, 0, 40);
            land.IslandSize = Mathf.Clamp(land.IslandSize, 50f, 500f);
            land.IslandDistance = Mathf.Clamp(land.IslandDistance, 50f, 1500f);
            land.Heightmap = land.Heightmap?.Trim() ?? "";
            land.HeightmapMin = Mathf.Clamp(land.HeightmapMin, -500f, 500f);
            land.HeightmapMax = Mathf.Clamp(land.HeightmapMax, -500f, 500f);
            if (land.HeightmapMax <= land.HeightmapMin) {
                Logging.Warning($"Heightmap: white ({land.HeightmapMax}) must be higher than black ({land.HeightmapMin}), using {land.HeightmapMin + 100}");
                land.HeightmapMax = Mathf.Min(500f, land.HeightmapMin + 100f);
            }
            foreach (var key in gen.DecorDensity.Keys.Where(x => string.IsNullOrWhiteSpace(x) || gen.DecorDensity[x] < 0f).ToList()) {
                Logging.Warning($"Decor density '{key}': {gen.DecorDensity[key]} skipped, needs a folder and a multiplier of 0 or more");
                gen.DecorDensity.Remove(key);
            }

            if (gen.RiverWidthScale <= 0f) {
                Logging.Warning($"River width scale must be > 0 (got {gen.RiverWidthScale}), using 1");
                gen.RiverWidthScale = 1f;
            }

            if (gen.ModifyPercentages) {
                float tiers = gen.Tier.Tier0 + gen.Tier.Tier1 + gen.Tier.Tier2;
                float biomes = gen.Biom.Arid + gen.Biom.Temperate + gen.Biom.Tundra + gen.Biom.Arctic;
                bool negative = new[] { gen.Tier.Tier0, gen.Tier.Tier1, gen.Tier.Tier2, gen.Biom.Arid, gen.Biom.Temperate, gen.Biom.Tundra, gen.Biom.Arctic, gen.Biom.Jungle }.Any(x => x < 0f);

                if (negative || tiers <= 0f || biomes <= 0f) {
                    Logging.Warning("Tier/biome percentages contain negative values or sum to 0, keeping vanilla percentages");
                    gen.ModifyPercentages = false;
                } else {
                    if (Mathf.Abs(tiers - 100f) > 0.01f)
                        Logging.Warning($"Tier percentages sum to {tiers}, not 100 - they will be scaled proportionally");
                    if (Mathf.Abs(biomes - 100f) > 0.01f)
                        Logging.Warning($"Biome percentages (without Jungle) sum to {biomes}, not 100 - they will be scaled proportionally");
                    if (gen.Biom.Jungle > 100f) {
                        Logging.Warning($"Jungle percentage {gen.Biom.Jungle} is over 100, using 100");
                        gen.Biom.Jungle = 100f;
                    }
                }
            }

            foreach (var monument in Config.Monuments.monuments) {
                string name = string.IsNullOrEmpty(monument.Description) ? monument.Folder : monument.Description;

                if (monument.TargetCount < 0 || monument.MinWorldSize < 0 || monument.MinDistanceSameType < 0 || monument.MinDistanceDifferentType < 0) {
                    Logging.Warning($"Monument '{name}': negative count/size/distance replaced with 0");
                    monument.TargetCount = Math.Max(0, monument.TargetCount);
                    monument.MinWorldSize = Math.Max(0, monument.MinWorldSize);
                    monument.MinDistanceSameType = Math.Max(0, monument.MinDistanceSameType);
                    monument.MinDistanceDifferentType = Math.Max(0, monument.MinDistanceDifferentType);
                }

                monument.OverrideFolder = (monument.OverrideFolder ?? "").Trim();
                monument.IncludePrefabs = (monument.IncludePrefabs ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToLowerInvariant()).ToList();
                monument.ExcludePrefabs = (monument.ExcludePrefabs ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim().ToLowerInvariant()).ToList();
                var copies = new Dictionary<string, int>();
                foreach (var pair in monument.PrefabCopies ?? new Dictionary<string, int>()) {
                    if (string.IsNullOrWhiteSpace(pair.Key)) continue;
                    if (pair.Value < 0) Logging.Warning($"Monument '{name}': negative copies for '{pair.Key}' replaced with 0");
                    copies[pair.Key.Trim().ToLowerInvariant()] = Math.Max(0, pair.Value);
                }
                monument.PrefabCopies = copies;

                var filter = monument.Filter ??= new SpawnFilterCfg();
                filter.SplatType = ValidEnumNames<TerrainSplat.Enum>(filter.SplatType, name, "SplatType");
                filter.BiomeType = ValidEnumNames<TerrainBiome.Enum>(filter.BiomeType, name, "BiomeType");
                filter.TopologyAny = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyAny, name, "TopologyAny");
                filter.TopologyAll = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyAll, name, "TopologyAll");
                filter.TopologyNot = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyNot, name, "TopologyNot");
            }

            var custom = Config.CustomMonuments ??= new CustomMonumentSettings();
            custom.List ??= new List<CustomMonument>();
            if (string.IsNullOrWhiteSpace(custom.Folder)) custom.Folder = new CustomMonumentSettings().Folder;
            foreach (var monument in custom.List) {
                string name = string.IsNullOrEmpty(monument.Name) ? monument.File : monument.Name;

                if (string.IsNullOrWhiteSpace(monument.File)) {
                    Logging.Warning($"Custom monument '{name}': File is empty, disabled");
                    monument.Enabled = false;
                } else if (custom.Enabled && monument.Enabled && !File.Exists(Path.Combine(Paths.Resolve(custom.Folder), monument.File))) {
                    Logging.Warning($"Custom monument '{name}': file {Path.Combine(Paths.Resolve(custom.Folder), monument.File)} not found, disabled");
                    monument.Enabled = false;
                }

                var modes = new[] { "Stamp", "Flatten", "None" };
                string mode = modes.FirstOrDefault(x => string.Equals(x, monument.HeightMode?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (mode == null) Logging.Warning($"Custom monument '{name}': unknown HeightMode '{monument.HeightMode}' (valid: {string.Join(", ", modes)}), using Stamp");
                monument.HeightMode = mode ?? "Stamp";

                if (monument.Count < 0 || monument.Radius < 0 || monument.Blend < 0 || monument.MaxHeightDifference < 0 || monument.MinDistanceToMonuments < 0 || monument.MinDistanceSameType < 0) {
                    Logging.Warning($"Custom monument '{name}': negative values replaced with 0");
                    monument.Count = Math.Max(0, monument.Count);
                    monument.Radius = Math.Max(0, monument.Radius);
                    monument.Blend = Math.Max(0, monument.Blend);
                    monument.MaxHeightDifference = Math.Max(0, monument.MaxHeightDifference);
                    monument.MinDistanceToMonuments = Math.Max(0, monument.MinDistanceToMonuments);
                    monument.MinDistanceSameType = Math.Max(0, monument.MinDistanceSameType);
                }
                if (monument.MinHeight > monument.MaxHeight) {
                    Logging.Warning($"Custom monument '{name}': MinHeight > MaxHeight, values swapped");
                    (monument.MinHeight, monument.MaxHeight) = (monument.MaxHeight, monument.MinHeight);
                }

                var filter = monument.Filter ??= new SpawnFilterCfg();
                filter.SplatType = ValidEnumNames<TerrainSplat.Enum>(filter.SplatType, name, "SplatType");
                filter.BiomeType = ValidEnumNames<TerrainBiome.Enum>(filter.BiomeType, name, "BiomeType");
                filter.TopologyAny = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyAny, name, "TopologyAny");
                filter.TopologyAll = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyAll, name, "TopologyAll");
                filter.TopologyNot = ValidEnumNames<TerrainTopology.Enum>(filter.TopologyNot, name, "TopologyNot");
            }
        }

        private static List<string> ValidEnumNames<T>(List<string> values, string monument, string field) where T : struct, Enum {
            if (values == null) return new List<string>();
            var valid = new List<string>();
            foreach (var value in values) {
                if (Enum.TryParse(value?.Trim(), out T _)) valid.Add(value.Trim());
                else Logging.Warning($"Monument '{monument}': unknown {field} value '{value}' ignored (valid: {string.Join(", ", Enum.GetNames(typeof(T)))})");
            }
            return valid;
        }
    }

    // Localized JSON key: written in the config's language, read in either
    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public sealed class LocAttribute : Attribute {
        public readonly string En, Ru;
        public LocAttribute(string en, string ru) { En = en; Ru = ru; }
    }

    internal sealed class LocalizedContractResolver : Newtonsoft.Json.Serialization.DefaultContractResolver {
        private readonly bool _ru;
        public LocalizedContractResolver(string language) { _ru = language == "ru"; }

        protected override IList<Newtonsoft.Json.Serialization.JsonProperty> CreateProperties(Type type, MemberSerialization memberSerialization) {
            var properties = base.CreateProperties(type, memberSerialization);
            var aliases = new List<Newtonsoft.Json.Serialization.JsonProperty>();

            foreach (var property in properties) {
                var loc = property.AttributeProvider?.GetAttributes(typeof(LocAttribute), true).OfType<LocAttribute>().FirstOrDefault();
                if (loc == null) continue;

                property.PropertyName = _ru ? loc.Ru : loc.En;

                var alias = CreateProperty(type.GetMember(property.UnderlyingName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)[0], memberSerialization);
                alias.PropertyName = _ru ? loc.En : loc.Ru;
                alias.ShouldSerialize = _ => false;
                aliases.Add(alias);
            }

            foreach (var alias in aliases) properties.Add(alias);
            return properties;
        }
    }
}
