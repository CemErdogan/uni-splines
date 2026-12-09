using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class TerrainLevel
    {
        const int BatchSize = 64;
        const int TileSize = 32;
        const float MinHeightScale = 1e-6f;

        public static RectInt Compute(in TerrainGrid grid, NativeArray<float> original, LevelPaths paths, TerrainLevelSettings settings, NativeArray<float> heights, NativeArray<float> mask)
        {
            var count = grid.Count;
            NativeArray<float>.Copy(original, heights, count);
            for (var i = 0; i < count; i++) mask[i] = 0f;
            var rect = AffectedRect(grid, paths, settings);
            if (rect.width <= 0 || rect.height <= 0 || paths.SegmentCount == 0) return rect;
            var radius = math.max(settings.BrushRadius, 0f);
            var feather = math.max(settings.Feather, 0f);
            var tilesX = (rect.width + TileSize - 1) / TileSize;
            var tilesZ = (rect.height + TileSize - 1) / TileSize;
            var tileStarts = new NativeArray<int>(tilesX * tilesZ + 1, Allocator.TempJob);
            var tileSegments = BuildTiles(grid, paths, rect, radius, feather, tilesX, tilesZ, tileStarts);
            var job = new TerrainLevelJob
            {
                Points = paths.Points,
                Segments = paths.Segments,
                TileStarts = tileStarts,
                TileSegments = tileSegments,
                Original = original,
                Heights = heights,
                Mask = mask,
                Width = grid.Width,
                RectMin = new int2(rect.xMin, rect.yMin),
                RectWidth = rect.width,
                TileSize = TileSize,
                TilesX = tilesX,
                Origin = grid.Origin.xz,
                Cell = grid.Cell,
                BaseHeight = grid.Origin.y,
                InverseHeightScale = 1f / math.max(grid.Size.y, MinHeightScale),
                Radius = radius,
                Feather = feather,
                Offset = settings.HeightOffset
            };
            job.Schedule(rect.width * rect.height, BatchSize).Complete();
            tileStarts.Dispose();
            tileSegments.Dispose();
            return rect;
        }

        static NativeArray<int> BuildTiles(in TerrainGrid grid, LevelPaths paths, RectInt rect, float radius, float feather, int tilesX, int tilesZ, NativeArray<int> tileStarts)
        {
            var points = paths.Points;
            var segments = paths.Segments;
            var ranges = new NativeArray<int4>(segments.Length, Allocator.Temp);
            var cell = grid.Cell;
            var rectMin = new int2(rect.xMin, rect.yMin);
            var lastTile = new int2(tilesX - 1, tilesZ - 1);
            for (var s = 0; s < segments.Length; s++)
            {
                var a = points[segments[s].x];
                var b = points[segments[s].y];
                var reach = radius * math.max(math.max(a.w, b.w), 0f) + feather;
                var low = (int2)math.floor((math.min(a.xz, b.xz) - reach - grid.Origin.xz) / cell) - rectMin;
                var high = (int2)math.ceil((math.max(a.xz, b.xz) + reach - grid.Origin.xz) / cell) - rectMin;
                var range = new int4(math.clamp(low / TileSize, 0, lastTile), math.clamp(high / TileSize, 0, lastTile));
                if (math.any(high < 0) || math.any(low >= new int2(rect.width, rect.height))) range = new int4(1, 1, 0, 0);
                ranges[s] = range;
                for (var z = range.y; z <= range.w; z++)
                {
                    for (var x = range.x; x <= range.z; x++) tileStarts[z * tilesX + x + 1]++;
                }
            }
            for (var t = 1; t < tileStarts.Length; t++) tileStarts[t] += tileStarts[t - 1];
            var tileSegments = new NativeArray<int>(math.max(tileStarts[tileStarts.Length - 1], 1), Allocator.TempJob);
            var fill = new NativeArray<int>(tileStarts.Length, Allocator.Temp);
            NativeArray<int>.Copy(tileStarts, fill);
            for (var s = 0; s < segments.Length; s++)
            {
                var range = ranges[s];
                for (var z = range.y; z <= range.w; z++)
                {
                    for (var x = range.x; x <= range.z; x++) tileSegments[fill[z * tilesX + x]++] = s;
                }
            }
            fill.Dispose();
            ranges.Dispose();
            return tileSegments;
        }

        public static RectInt AffectedRect(in TerrainGrid grid, LevelPaths paths, TerrainLevelSettings settings)
        {
            var points = paths.Points;
            if (points.Length == 0 || grid.Width < 1 || grid.Depth < 1) return new RectInt(0, 0, 0, 0);
            var min = new float2(float.MaxValue);
            var max = new float2(float.MinValue);
            var maxSize = 0f;
            for (var i = 0; i < points.Length; i++)
            {
                min = math.min(min, points[i].xz);
                max = math.max(max, points[i].xz);
                maxSize = math.max(maxSize, points[i].w);
            }
            var reach = math.max(settings.BrushRadius, 0f) * maxSize + math.max(settings.Feather, 0f);
            var cell = grid.Cell;
            var low = (int2)math.floor((min - reach - grid.Origin.xz) / cell);
            var high = (int2)math.ceil((max + reach - grid.Origin.xz) / cell);
            low = math.max(low, 0);
            high = math.min(high, new int2(grid.Width - 1, grid.Depth - 1));
            if (high.x < low.x || high.y < low.y) return new RectInt(0, 0, 0, 0);
            return new RectInt(low.x, low.y, high.x - low.x + 1, high.y - low.y + 1);
        }

        public static void FeatherProfile(TerrainLevelSettings settings, float size, Span<float> weights)
        {
            var radius = math.max(settings.BrushRadius, 0f) * math.max(size, 0f);
            var feather = math.max(settings.Feather, 0f);
            var reach = math.max(radius + feather, 1e-4f);
            var last = math.max(weights.Length - 1, 1);
            for (var i = 0; i < weights.Length; i++) weights[i] = TerrainLevelJob.Weight(reach * i / last, radius, feather);
        }

        public static void ToFlat(float[,] heights, NativeArray<float> flat)
        {
            var depth = heights.GetLength(0);
            var width = heights.GetLength(1);
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++) flat[z * width + x] = heights[z, x];
            }
        }

        public static void FromFlat(NativeArray<float> flat, float[,] heights)
        {
            var depth = heights.GetLength(0);
            var width = heights.GetLength(1);
            for (var z = 0; z < depth; z++)
            {
                for (var x = 0; x < width; x++) heights[z, x] = flat[z * width + x];
            }
        }
    }
}
