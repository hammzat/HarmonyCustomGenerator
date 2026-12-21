using CustomGenerator.Shared;
using System;
using System.Runtime.Loader;
using System.Text.Json;
using Ferrite.Procedural;
using Ferrite.Mathematics;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace CustomGenerator.Launcher
{
    internal static partial class Preview
    {
        // The parent process selects the same server for generation and preview.
        static int Main() {
            try {
                string bin = Environment.GetEnvironmentVariable("CGEN_FERRITE_BIN");
                AssemblyLoadContext.Default.Resolving += (context, name) => {
                    if (!name.Name.StartsWith("Ferrite.", StringComparison.Ordinal)) return null;
                    string path = Path.Combine(bin, name.Name + ".dll");
                    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
                };
                var request = JsonSerializer.Deserialize<Request>(Console.OpenStandardInput(), new JsonSerializerOptions { IncludeFields = true });
                if (request == null || request.Size < 1000 || request.Size > 9000 ||
                    request.Tiers?.Length != 3 || request.Biomes?.Length != 4)
                    throw new InvalidDataException("Invalid preview parameters.");
                JsonSerializer.Serialize(Console.OpenStandardOutput(), Render(Environment.CurrentDirectory, request));
                return 0;
            } catch (Exception ex) {
                Console.Error.WriteLine(ex.GetBaseException().Message);
                return 1;
            }
        }

        // Positions of GenerateHeight and GenerateBiome in Rust's list of steps: each step gets World.Seed + its index
        private const uint HeightStep = 1, BiomeStep = 2, TopologyStep = 3;
        // Rust's terrain: 1000 m tall from -500, so sea level is at 0.5
        private const float Bottom = -500f, Top = 1000f;
        private const int MaxRes = 1025, BiomeRes = 512;

        private static unsafe Dictionary<string, object> Render(string root, Request r) {
            var watch = Stopwatch.StartNew();
            int res = Math.Min(MaxRes, ClosestPowerOfTwo(r.Size) + 1);
            float cell = r.Size / (float)res;
            var pos = new float3(-r.Size / 2f, Bottom, -r.Size / 2f);
            var size = new float3(r.Size, Top, r.Size);
            // TerrainMeta: loot and biome axes from the world seed
            uint s = r.Seed;
            float loot = (int)(Xorshift(ref s) % 4u) * 90;
            int tilt = -45 + (int)(Xorshift(ref s) % 91u);
            int sign = Xorshift(ref s) % 2 != 0 ? -1 : 1;
            float biomeAngle = loot + tilt + sign * 90;

            float[] h;
            string heightmapNote = null;
            var raw = new short[res * res];
            h = new float[raw.Length];
            if (!string.IsNullOrWhiteSpace(r.Heightmap)) {
                string path = HeightmapPath(root, r.Heightmap);
                if (path == null || !File.Exists(path)) throw new FileNotFoundException("Heightmap not found: " + r.Heightmap);
                var file = HeightmapFile.Read(File.ReadAllBytes(path), path);
                file.Fill(h, res, r.HeightmapMin, r.HeightmapMax);
                heightmapNote = $"{file.Width}x{file.Height}, {file.Bits} bit";
            } else {
                fixed (short* heights = raw)
                    TerrainGenerators.GenerateHeight(heights, res, pos, size, r.Seed + HeightStep, loot, r.Tiers[0], r.Tiers[1], r.Tiers[2],
                        biomeAngle, r.Biomes[0], r.Biomes[1], r.Biomes[2], r.Biomes[3]);
                for (int i = 0; i < raw.Length; i++) h[i] = Bottom + raw[i] * 3.051944E-05f * Top;
            }

            var shape = r.HasShape ? HeightShape.Apply(h, res, cell, r.Shape) : null;
            var biomes = new byte[5 * BiomeRes * BiomeRes];
            int topologyRes = Math.Min(1024, res - 1);
            int[] topology = r.Grids ? new int[topologyRes * topologyRes] : null;
            for (int i = 0; i < h.Length; i++) raw[i] = (short)(Clamp01((h[i] - Bottom) / Top) * 32766f + 0.5f);
            fixed (short* heights = raw)
            fixed (byte* map = biomes)
            fixed (int* topo = topology) {
                TerrainGenerators.GenerateBiome(map, BiomeRes, pos, size, r.Seed + BiomeStep, loot, r.Tiers[0], r.Tiers[1], r.Tiers[2],
                    biomeAngle, r.Biomes[0], r.Biomes[1], r.Biomes[2], r.Biomes[3], r.Jungle, heights, res);
                if (r.Grids)
                    TerrainGenerators.GenerateTopology(topo, topologyRes, pos, size, r.Seed + TopologyStep, loot, r.Tiers[0], r.Tiers[1], r.Tiers[2],
                        biomeAngle, r.Biomes[0], r.Biomes[1], r.Biomes[2], r.Biomes[3], heights, res, map, BiomeRes);
            }

            int land = 0;
            foreach (float v in h) if (v > 0f) land++;
            var result = new Dictionary<string, object> {
                ["image"] = "data:image/png;base64," + Convert.ToBase64String(Draw(h, res, cell, biomes, shape)),
                ["land"] = Math.Round(100.0 * land / h.Length, 1),
                ["res"] = res,
                ["ms"] = watch.ElapsedMilliseconds,
                ["heightmap"] = heightmapNote,
            };
            if (r.Grids) {
                // Heights in decimeters (int16), topology bits (int32), biome with the most weight (byte); little endian, gzip, base64; row 0 = south
                var dm = new byte[h.Length * 2];
                for (int i = 0; i < h.Length; i++) { short v = (short)Math.Round(Clamp(h[i] * 10f, -32000f, 32000f)); dm[i * 2] = (byte)v; dm[i * 2 + 1] = (byte)(v >> 8); }
                var grids = new Dictionary<string, object> { ["res"] = res, ["height"] = Pack(dm) };
                if (topology != null) {
                    var bytes = new byte[topology.Length * 4];
                    Buffer.BlockCopy(topology, 0, bytes, 0, bytes.Length);
                    grids["topologyRes"] = topologyRes;
                    grids["topology"] = Pack(bytes);
                }
                if (biomes != null) {
                    var max = new byte[BiomeRes * BiomeRes];
                    for (int i = 0; i < max.Length; i++) {
                        int best = 0, weight = -1;
                        for (int k = 0; k < 5; k++) { int w = biomes[k * max.Length + i]; if (w > weight) { weight = w; best = k; } }
                        max[i] = (byte)best;
                    }
                    grids["biomeRes"] = BiomeRes;
                    grids["biome"] = Pack(max);
                }
                result["grids"] = grids;
            }
            if (shape != null) {
                result["landBefore"] = Math.Round(shape.LandBefore, 1);
                result["islands"] = shape.Islands;
                if (shape.Volcano) result["volcano"] = new Dictionary<string, object> {
                    ["x"] = Math.Round(shape.VolcanoX * r.Size - r.Size / 2f), ["z"] = Math.Round(shape.VolcanoZ * r.Size - r.Size / 2f), ["radius"] = Math.Round(shape.VolcanoRadius),
                };
            }
            return result;
        }

        private static string Pack(byte[] data) {
            using (var output = new MemoryStream()) {
                using (var gzip = new GZipStream(output, CompressionLevel.Fastest)) gzip.Write(data, 0, data.Length);
                return Convert.ToBase64String(output.ToArray());
            }
        }

        public static string HeightmapPath(string root, string value) {
            string full;
            try { full = Path.GetFullPath(value.IndexOfAny(new[] { '/', '\\' }) >= 0 || Path.IsPathRooted(value) ? Path.Combine(root, value) : Path.Combine(root, "heightmaps", value)); }
            catch { return null; }
            return full.StartsWith(root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        // Rust map colors, roughly: sea by depth, land by biome and height, lit from the north-west
        private static readonly Color[] BiomeColors = {
            Color.FromArgb(206, 182, 120),  // Arid
            Color.FromArgb(118, 150, 82),   // Temperate
            Color.FromArgb(132, 128, 88),   // Tundra
            Color.FromArgb(226, 233, 238),  // Arctic
            Color.FromArgb(62, 120, 70),    // Jungle
        };

        private static byte[] Draw(float[] h, int res, float cell, byte[] biomes, ShapeResult shape) {
            int side = res - 1;
            // The mod paints the volcano with gravel and bare rock, blended into the ground from 70% of its radius
            bool volcano = shape != null && shape.Volcano;
            float vx = volcano ? shape.VolcanoX * res : 0f, vz = volcano ? shape.VolcanoZ * res : 0f, vr = volcano ? shape.VolcanoRadius / cell : 0f;
            using (var bitmap = new Bitmap(side, side, PixelFormat.Format24bppRgb)) {
                var data = bitmap.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.WriteOnly, PixelFormat.Format24bppRgb);
                var row = new byte[data.Stride];
                for (int py = 0; py < side; py++) {
                    int z = side - 1 - py;  // north up
                    for (int x = 0; x < side; x++) {
                        int i = z * res + x;
                        float v = h[i];
                        Color c;
                        if (v <= 0f) {
                            float t = Clamp01(-v / 60f);
                            c = Mix(Color.FromArgb(96, 170, 190), Color.FromArgb(28, 62, 98), (float)Math.Sqrt(t));
                        } else {
                            c = BiomeColors[1];
                            if (biomes != null) {
                                int bx = Math.Min(BiomeRes - 1, x * BiomeRes / res), bz = Math.Min(BiomeRes - 1, z * BiomeRes / res), best = 0, max = -1;
                                for (int k = 0; k < 5; k++) {
                                    int w = biomes[(k * BiomeRes + bz) * BiomeRes + bx];
                                    if (w > max) { max = w; best = k; }
                                }
                                c = BiomeColors[best];
                            }
                            if (volcano) {
                                float d = (float)Math.Sqrt((x + 0.5f - vx) * (x + 0.5f - vx) + (z + 0.5f - vz) * (z + 0.5f - vz));
                                if (d < vr) c = Mix(c, d < vr * 0.18f ? Color.FromArgb(92, 86, 82) : Color.FromArgb(128, 118, 106), 1f - SmoothStep((d / vr - 0.7f) / 0.3f));
                            }
                            if (v < 2.5f) c = Mix(Color.FromArgb(222, 205, 160), c, v / 2.5f);
                            if (v > 120f) c = Mix(c, Color.FromArgb(140, 134, 124), Clamp01((v - 120f) / 160f) * 0.7f);
                            // Slope towards the light (north-west) brightens, away darkens
                            float dx = h[i + 1] - h[i], dz = h[i + res] - h[i];
                            float light = 1f + Clamp((-dx + dz) / cell * 0.9f, -0.45f, 0.35f);
                            c = Color.FromArgb(Byte(c.R * light), Byte(c.G * light), Byte(c.B * light));
                        }
                        row[x * 3] = c.B; row[x * 3 + 1] = c.G; row[x * 3 + 2] = c.R;
                    }
                    Marshal.Copy(row, 0, data.Scan0 + py * data.Stride, data.Stride);
                }
                bitmap.UnlockBits(data);
                using (var stream = new MemoryStream()) {
                    bitmap.Save(stream, ImageFormat.Png);
                    return stream.ToArray();
                }
            }
        }

        private static Color Mix(Color a, Color b, float t) =>
            Color.FromArgb(Byte(a.R + (b.R - a.R) * t), Byte(a.G + (b.G - a.G) * t), Byte(a.B + (b.B - a.B) * t));
        private static int Byte(float v) => v < 0f ? 0 : v > 255f ? 255 : (int)v;
        private static float SmoothStep(float t) { t = Clamp01(t); return t * t * (3f - 2f * t); }
        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
        private static uint Xorshift(ref uint x) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return x; }

        // Mathf.ClosestPowerOfTwo, as TerrainGenerator.GetHeightMapRes uses it
        private static int ClosestPowerOfTwo(int v) {
            int lower = 1;
            while (lower * 2 <= v) lower *= 2;
            return v - lower < lower * 2 - v ? lower : lower * 2;
        }
    }
}
