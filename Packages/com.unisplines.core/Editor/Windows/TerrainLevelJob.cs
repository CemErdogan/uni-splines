using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    struct TerrainLevelJob : IJobParallelFor
    {
        const float SegmentEpsilonSq = 1e-12f;
        const float FeatherEpsilon = 1e-6f;

        [ReadOnly] public NativeArray<float4> Points;
        [ReadOnly] public NativeArray<int2> Segments;
        [ReadOnly] public NativeArray<int> TileStarts;
        [ReadOnly] public NativeArray<int> TileSegments;
        [ReadOnly] public NativeArray<float> Original;
        [NativeDisableParallelForRestriction] public NativeArray<float> Heights;
        [NativeDisableParallelForRestriction] public NativeArray<float> Mask;
        public int Width;
        public int2 RectMin;
        public int RectWidth;
        public int TileSize;
        public int TilesX;
        public float2 Origin;
        public float2 Cell;
        public float BaseHeight;
        public float InverseHeightScale;
        public float Radius;
        public float Feather;
        public float Offset;

        public void Execute(int index)
        {
            var localX = index % RectWidth;
            var localZ = index / RectWidth;
            var x = RectMin.x + localX;
            var z = RectMin.y + localZ;
            var tile = localZ / TileSize * TilesX + localX / TileSize;
            var position = Origin + new float2(x, z) * Cell;
            var bestWeight = 0f;
            var bestDistance = float.MaxValue;
            var bestHeight = 0f;
            var end = TileStarts[tile + 1];
            for (var k = TileStarts[tile]; k < end; k++)
            {
                var segment = Segments[TileSegments[k]];
                var a = Points[segment.x];
                var b = Points[segment.y];
                var along = b.xz - a.xz;
                var lengthSq = math.dot(along, along);
                var t = lengthSq > SegmentEpsilonSq ? math.saturate(math.dot(position - a.xz, along) / lengthSq) : 0f;
                var distance = math.distance(position, a.xz + along * t);
                var radius = Radius * math.max(math.lerp(a.w, b.w, t), 0f);
                if (distance > radius + Feather) continue;
                var weight = Weight(distance, radius, Feather);
                if (weight < bestWeight || (weight == bestWeight && distance >= bestDistance)) continue;
                bestWeight = weight;
                bestDistance = distance;
                bestHeight = math.lerp(a.y, b.y, t);
            }
            var cell = z * Width + x;
            if (bestWeight <= 0f) return;
            var target = math.saturate((bestHeight + Offset - BaseHeight) * InverseHeightScale);
            Heights[cell] = bestWeight >= 1f ? target : math.lerp(Original[cell], target, bestWeight);
            Mask[cell] = bestWeight;
        }

        public static float Weight(float distance, float radius, float feather)
        {
            if (distance <= radius) return 1f;
            if (feather <= FeatherEpsilon) return 0f;
            var t = math.saturate((distance - radius) / feather);
            return 1f - t * t * (3f - 2f * t);
        }
    }
}
