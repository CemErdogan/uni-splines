using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class TextLayoutTests
    {
        static NativeArray<CurveSample> Arc(float radius, float angle, int count)
        {
            var samples = new NativeArray<CurveSample>(count, Allocator.Temp);
            for (var i = 0; i < count; i++)
            {
                var f = i / (float)(count - 1);
                var theta = angle * f;
                samples[i] = new CurveSample
                {
                    Position = new float3(radius * math.sin(theta), radius * (1f - math.cos(theta)), 0f),
                    Forward = new float3(math.cos(theta), math.sin(theta), 0f),
                    Up = new float3(-math.sin(theta), math.cos(theta), 0f),
                    Size = 1f,
                    Color = Color.white,
                    Percent = f
                };
            }
            return samples;
        }

        static NativeArray<float3> Quads(int glyphs, float advance, float width, float bottom, float top)
        {
            var vertices = new NativeArray<float3>(glyphs * 4, Allocator.Temp);
            for (var g = 0; g < glyphs; g++)
            {
                var center = g * advance + advance * 0.5f;
                vertices[g * 4] = new float3(center - width * 0.5f, bottom, 0f);
                vertices[g * 4 + 1] = new float3(center - width * 0.5f, top, 0f);
                vertices[g * 4 + 2] = new float3(center + width * 0.5f, top, 0f);
                vertices[g * 4 + 3] = new float3(center + width * 0.5f, bottom, 0f);
            }
            return vertices;
        }

        static float ArcDistance(float3 point, float radius)
        {
            var center = new float3(0f, radius, 0f);
            return math.abs(math.distance(point, center) - radius);
        }

        static float ArcLengthAt(float3 point, float radius)
        {
            return radius * math.atan2(point.x, radius - point.y);
        }

        void Place(SplineTextAlignment alignment, float scale, float startOffset, out float[] distances, out float3[] baselines, out float total)
        {
            const float radius = 6f;
            const int glyphs = 6;
            var samples = Arc(radius, 2f, 257);
            var keys = new NativeArray<float>(samples.Length, Allocator.Temp);
            total = BendKernel.BuildKeys((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (float*)keys.GetUnsafePtr());
            var straight = Quads(glyphs, 0.8f, 0.6f, -0.2f, 0.7f);
            var output = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var glyphStarts = new NativeArray<int>(glyphs, Allocator.Temp);
            for (var g = 0; g < glyphs; g++) glyphStarts[g] = g * 4;
            var left = 0.1f;
            var right = glyphs * 0.8f - 0.1f;
            var placement = new TextPlacement { WorldToLocal = float4x4.identity, Scale = scale, Baseline = 0f };
            TextLayout.Anchor(alignment, left, right, total, startOffset, ref placement);
            TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, (int*)glyphStarts.GetUnsafePtr(), glyphs, (float3*)straight.GetUnsafePtr(), (float3*)output.GetUnsafePtr());
            distances = new float[glyphs];
            baselines = new float3[glyphs];
            for (var g = 0; g < glyphs; g++)
            {
                var bottomMid = (output[g * 4] + output[g * 4 + 3]) * 0.5f;
                var topMid = (output[g * 4 + 1] + output[g * 4 + 2]) * 0.5f;
                var up = math.normalize(topMid - bottomMid);
                baselines[g] = bottomMid + up * 0.2f * scale;
                distances[g] = ArcLengthAt(baselines[g], radius);
                Assert.That(ArcDistance(baselines[g], radius), Is.LessThan(1e-4f), $"glyph {g} baseline off the spline");
                Assert.That(math.distance(output[g * 4], output[g * 4 + 3]), Is.EqualTo(0.6f * scale).Within(1e-4f));
                Assert.That(math.distance(output[g * 4], output[g * 4 + 1]), Is.EqualTo(0.9f * scale).Within(1e-4f));
            }
            samples.Dispose();
            keys.Dispose();
            straight.Dispose();
            output.Dispose();
            glyphStarts.Dispose();
        }

        [Test]
        public void GlyphBaselinesSitOnTheSplineSpacedByAdvanceTimesScale([Values(1f, 0.5f, 2f)] float scale)
        {
            Place(SplineTextAlignment.Left, scale, 0.3f, out var distances, out _, out _);
            Assert.That(distances[0], Is.EqualTo(0.3f + 0.3f * scale).Within(1e-3f));
            for (var g = 1; g < distances.Length; g++) Assert.That(distances[g] - distances[g - 1], Is.EqualTo(0.8f * scale).Within(1e-3f));
        }

        [Test]
        public void AlignmentPlacesTextOverTheClipRange()
        {
            Place(SplineTextAlignment.Center, 1f, 0f, out var centered, out _, out var total);
            Assert.That((centered[0] + centered[centered.Length - 1]) * 0.5f, Is.EqualTo(total * 0.5f).Within(2e-3f));
            Place(SplineTextAlignment.Right, 1f, -0.5f, out var right, out _, out total);
            Assert.That(right[right.Length - 1], Is.EqualTo(total - 0.5f - 0.3f).Within(2e-3f));
        }
    }
}
