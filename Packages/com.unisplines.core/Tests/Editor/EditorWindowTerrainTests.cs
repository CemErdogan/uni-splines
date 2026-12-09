using NUnit.Framework;
using UniSplines.Editor;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Tests
{
    public class EditorWindowTerrainTests
    {
        const int Width = 41;
        const int Depth = 23;

        LevelPaths _paths;
        NativeArray<float> _original;
        NativeArray<float> _heights;
        NativeArray<float> _mask;

        [SetUp]
        public void SetUp()
        {
            _paths = new LevelPaths();
            _original = new NativeArray<float>(Width * Depth, Allocator.Persistent);
            _heights = new NativeArray<float>(Width * Depth, Allocator.Persistent);
            _mask = new NativeArray<float>(Width * Depth, Allocator.Persistent);
            var random = new Unity.Mathematics.Random(7);
            for (var i = 0; i < _original.Length; i++) _original[i] = random.NextFloat(0.05f, 0.2f);
        }

        [TearDown]
        public void TearDown()
        {
            _paths.Dispose();
            _original.Dispose();
            _heights.Dispose();
            _mask.Dispose();
        }

        static TerrainGrid Grid(float3 origin)
        {
            return new TerrainGrid(Width, Depth, origin, new float3(Width - 1, 50f, Depth - 1));
        }

        static TerrainLevelSettings Settings(float radius, float feather, float offset)
        {
            return new TerrainLevelSettings { BrushRadius = radius, Feather = feather, HeightOffset = offset };
        }

        void AddLine(float3 origin, float zCell, float height, float size)
        {
            var points = new NativeArray<float4>(2, Allocator.Temp);
            points[0] = new float4(origin.x + 5f, height, origin.z + zCell, size);
            points[1] = new float4(origin.x + 35f, height, origin.z + zCell, size);
            _paths.AddPolyline(points.AsReadOnlySpan(), false);
            points.Dispose();
        }

        [Test]
        public void HeightsUnderPathMatchSplineAndFeatherFallsMonotonically()
        {
            var origin = new float3(100f, -10f, -40f);
            var grid = Grid(origin);
            AddLine(origin, 11f, 10f, 1.5f);
            var settings = Settings(2f, 4f, 2.5f);
            TerrainLevel.Compute(grid, _original, _paths, settings, _heights, _mask);
            var target = (10f + 2.5f - origin.y) / 50f;
            var reach = 2f * 1.5f + 4f;
            for (var z = 0; z < Depth; z++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var cell = z * Width + x;
                    var distance = DistanceToLine(x, z, 5f, 35f, 11f);
                    if (distance <= 3f - 1e-3f)
                    {
                        Assert.That(_heights[cell], Is.EqualTo(target).Within(1e-5f), $"texel {x},{z}");
                        Assert.That(_mask[cell], Is.EqualTo(1f));
                    }
                    else if (distance > reach + 1e-3f)
                    {
                        Assert.That(_heights[cell], Is.EqualTo(_original[cell]), $"texel {x},{z}");
                        Assert.That(_mask[cell], Is.EqualTo(0f));
                    }
                }
            }
            var previous = 1f;
            for (var z = 11; z < Depth; z++)
            {
                var weight = _mask[z * Width + 20];
                Assert.That(weight, Is.LessThanOrEqualTo(previous + 1e-6f));
                previous = weight;
            }
            Assert.That(_mask[15 * Width + 20], Is.GreaterThan(0f).And.LessThan(1f));
        }

        static float DistanceToLine(float x, float z, float from, float to, float lineZ)
        {
            var dx = x < from ? from - x : x > to ? x - to : 0f;
            return math.sqrt(dx * dx + (z - lineZ) * (z - lineZ));
        }

        [Test]
        public void TranslatedTerrainGivesSameResult()
        {
            var settings = Settings(1.5f, 3f, 0f);
            AddLine(float3.zero, 9f, 20f, 1f);
            TerrainLevel.Compute(Grid(float3.zero), _original, _paths, settings, _heights, _mask);
            var expected = _heights.ToArray();
            var offset = new float3(-317.25f, 12f, 845.5f);
            _paths.Clear();
            AddLine(offset, 9f, 20f + offset.y, 1f);
            TerrainLevel.Compute(Grid(offset), _original, _paths, settings, _heights, _mask);
            for (var i = 0; i < expected.Length; i++) Assert.That(_heights[i], Is.EqualTo(expected[i]).Within(1e-5f));
        }

        [Test]
        public void NonSquareGridUsesItsOwnRowLength()
        {
            var settings = Settings(1f, 0f, 0f);
            var points = new NativeArray<float4>(2, Allocator.Temp);
            points[0] = new float4(39.5f, 25f, -1f, 1f);
            points[1] = new float4(39.5f, 25f, 30f, 1f);
            _paths.AddPolyline(points.AsReadOnlySpan(), false);
            points.Dispose();
            var rect = TerrainLevel.Compute(Grid(float3.zero), _original, _paths, settings, _heights, _mask);
            Assert.That(rect.xMin, Is.EqualTo(38));
            Assert.That(rect.xMax, Is.EqualTo(Width));
            Assert.That(rect.height, Is.EqualTo(Depth));
            for (var z = 0; z < Depth; z++)
            {
                for (var x = 0; x < Width; x++)
                {
                    var levelled = x >= 39;
                    Assert.That(_mask[z * Width + x], Is.EqualTo(levelled ? 1f : 0f), $"texel {x},{z}");
                }
            }
        }

        [Test]
        public void SeveralPathsAreLevelledAndNotJoined()
        {
            var settings = Settings(1f, 0f, 0f);
            AddLine(float3.zero, 4f, 10f, 1f);
            AddLine(float3.zero, 18f, 30f, 1f);
            TerrainLevel.Compute(Grid(float3.zero), _original, _paths, settings, _heights, _mask);
            Assert.That(_heights[4 * Width + 20], Is.EqualTo(10f / 50f).Within(1e-5f));
            Assert.That(_heights[18 * Width + 20], Is.EqualTo(30f / 50f).Within(1e-5f));
            Assert.That(_mask[11 * Width + 20], Is.EqualTo(0f));
            Assert.That(_mask[11 * Width + 35], Is.EqualTo(0f));
        }

        [Test]
        public void SplinePathsUseSizeAndCloseTheLoop()
        {
            var line = new[] { new ControlPoint(new float3(5f, 10f, 11f)) { Size = 2f }, new ControlPoint(new float3(35f, 10f, 11f)) { Size = 2f } };
            var spline = TestSplines.Create(line, SplineType.Linear, false);
            var square = new[]
            {
                new ControlPoint(new float3(5f, 20f, 2f)), new ControlPoint(new float3(35f, 20f, 2f)),
                new ControlPoint(new float3(35f, 20f, 20f)), new ControlPoint(new float3(5f, 20f, 20f))
            };
            var loop = TestSplines.Create(square, SplineType.Linear, true);
            try
            {
                _paths.AddSpline(spline, 0.5f);
                TerrainLevel.Compute(Grid(float3.zero), _original, _paths, Settings(1f, 0f, 0f), _heights, _mask);
                Assert.That(_mask[13 * Width + 20], Is.EqualTo(1f));
                Assert.That(_mask[9 * Width + 20], Is.EqualTo(1f));
                Assert.That(_mask[14 * Width + 20], Is.EqualTo(0f));
                Assert.That(_heights[12 * Width + 20], Is.EqualTo(10f / 50f).Within(1e-5f));
                _paths.Clear();
                _paths.AddSpline(loop, 0.5f);
                TerrainLevel.Compute(Grid(float3.zero), _original, _paths, Settings(0.5f, 0f, 0f), _heights, _mask);
                Assert.That(_mask[11 * Width + 5], Is.EqualTo(1f));
                Assert.That(_mask[11 * Width + 35], Is.EqualTo(1f));
                Assert.That(_mask[11 * Width + 20], Is.EqualTo(0f));
            }
            finally
            {
                spline.Dispose();
                loop.Dispose();
            }
        }

        [Test]
        public void FeatherProfileFallsFromOneToZero()
        {
            var weights = new float[64];
            TerrainLevel.FeatherProfile(Settings(2f, 5f, 0f), 1f, weights);
            Assert.That(weights[0], Is.EqualTo(1f));
            Assert.That(weights[63], Is.EqualTo(0f).Within(1e-6f));
            for (var i = 1; i < weights.Length; i++) Assert.That(weights[i], Is.LessThanOrEqualTo(weights[i - 1]));
        }

        [Test]
        public void PreviewPixelsDownsampleLargeGrids()
        {
            Assert.That(PreviewPixels.Step(1025, 1025, 256), Is.EqualTo(5));
            Assert.That(PreviewPixels.Downsampled(1025, 5), Is.EqualTo(205));
            var pixels = new Color32[Width * Depth];
            PreviewPixels.Grayscale(_original, Width, Depth, 256, pixels);
            Assert.That(pixels[3].r, Is.EqualTo((byte)(_original[3] * 255f + 0.5f)));
        }

        [Test]
        public void LevellerPreviewsAppliesWithUndoAndRevertsBitExact()
        {
            var data = new TerrainData { heightmapResolution = 33 };
            data.size = new Vector3(64f, 20f, 32f);
            var resolution = data.heightmapResolution;
            var random = new Unity.Mathematics.Random(3);
            var heights = new float[resolution, resolution];
            for (var z = 0; z < resolution; z++)
            {
                for (var x = 0; x < resolution; x++) heights[z, x] = random.NextFloat(0.1f, 0.3f);
            }
            data.SetHeights(0, 0, heights);
            var original = data.GetHeights(0, 0, resolution, resolution);
            var position = new Vector3(200f, 5f, -70f);
            var points = new NativeArray<float4>(2, Allocator.Temp);
            points[0] = new float4(position.x + 10f, position.y + 12f, position.z + 16f, 1f);
            points[1] = new float4(position.x + 50f, position.y + 12f, position.z + 16f, 1f);
            _paths.AddPolyline(points.AsReadOnlySpan(), false);
            points.Dispose();
            var leveller = new TerrainLeveler();
            try
            {
                Undo.ClearAll();
                var settings = Settings(3f, 4f, 0f);
                leveller.Level(data, position, _paths, settings);
                Assert.That(leveller.Previewing, Is.True);
                var x = 16;
                var z = 16;
                Assert.That(data.GetHeight(x, z), Is.EqualTo(12f).Within(20f / 32766f * 2f));
                Assert.That(data.GetHeights(0, 0, resolution, resolution)[0, 0], Is.EqualTo(original[0, 0]));
                Assert.That(data.GetHeight(8, 16), Is.EqualTo(12f).Within(20f / 32766f * 2f));
                Assert.That(data.GetHeights(0, 0, resolution, resolution)[8, 16], Is.EqualTo(original[8, 16]));
                settings.HeightOffset = 2f;
                leveller.Level(data, position, _paths, settings);
                Assert.That(data.GetHeight(x, z), Is.EqualTo(14f).Within(20f / 32766f * 2f));
                leveller.Revert();
                Assert.That(leveller.Previewing, Is.False);
                AssertHeights(original, data.GetHeights(0, 0, resolution, resolution));
                leveller.Level(data, position, _paths, settings);
                leveller.Apply();
                Assert.That(leveller.Previewing, Is.False);
                Assert.That(data.GetHeight(x, z), Is.EqualTo(14f).Within(20f / 32766f * 2f));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                AssertHeights(original, data.GetHeights(0, 0, resolution, resolution));
            }
            finally
            {
                leveller.Dispose();
                Undo.ClearAll();
                Object.DestroyImmediate(data);
            }
        }

        static void AssertHeights(float[,] expected, float[,] actual)
        {
            for (var z = 0; z < expected.GetLength(0); z++)
            {
                for (var x = 0; x < expected.GetLength(1); x++) Assert.That(actual[z, x], Is.EqualTo(expected[z, x]), $"texel {x},{z}");
            }
        }
    }
}
