using CustomGenerator.Shared;

namespace CustomGenerator.Launcher
{
    internal static partial class Preview
    {
        public sealed class Request
        {
            public int Size { get; set; }
            public uint Seed { get; set; }
            public float[] Tiers = { 0.3f, 0.3f, 0.4f };
            public float[] Biomes = { 0.4f, 0.15f, 0.15f, 0.3f };
            public float Jungle = 0.5f;
            public ShapeOptions Shape = new ShapeOptions();
            public bool HasShape { get; set; }
            public string Heightmap { get; set; }
            public float HeightmapMin = -60f, HeightmapMax = 240f;
            // Also the grids the editor checks monument spots on: heights, topology (tiers, beach, ocean...) and biomes
            public bool Grids { get; set; }
        }
    }
}
