using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public struct TerrainGrid
    {
        public int Width;
        public int Depth;
        public float3 Origin;
        public float3 Size;

        public TerrainGrid(int width, int depth, float3 origin, float3 size)
        {
            Width = width;
            Depth = depth;
            Origin = origin;
            Size = size;
        }

        public static TerrainGrid Of(TerrainData data, Vector3 position)
        {
            var resolution = data.heightmapResolution;
            return new TerrainGrid(resolution, resolution, position, data.size);
        }

        public int Count => Width * Depth;

        public float2 Cell => new float2(Size.x / math.max(Width - 1, 1), Size.z / math.max(Depth - 1, 1));
    }
}
