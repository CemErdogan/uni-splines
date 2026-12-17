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
            var centers = new NativeArray<float>(glyphs, Allocator.Temp);
            var frames = new NativeArray<float3x4>(glyphs, Allocator.Temp);
            for (var g = 0; g < glyphs; g++)
            {
                glyphStarts[g] = g * 4;
                centers[g] = (straight[g * 4].x + straight[g * 4 + 3].x) * 0.5f;
            }
            var left = 0.1f;
            var right = glyphs * 0.8f - 0.1f;
            var placement = new TextPlacement { WorldToLocal = float4x4.identity, Scale = scale, Baseline = 0f };
            TextLayout.Anchor(alignment, left, right, total, startOffset, ref placement);
            TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, (int*)glyphStarts.GetUnsafePtr(), (float*)centers.GetUnsafePtr(), glyphs, (float3*)straight.GetUnsafePtr(), (float3*)output.GetUnsafePtr(), (float3x4*)frames.GetUnsafePtr());
            for (var g = 0; g < glyphs; g++)
            {
                for (var v = 0; v < 4; v++) Assert.That(math.distance(math.mul(frames[g], new float4(straight[g * 4 + v], 1f)), output[g * 4 + v]), Is.LessThan(1e-5f));
            }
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
            centers.Dispose();
            frames.Dispose();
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

        [Test]
        public void UnplaceRecoversBentEditsKeepsStraightWritesAndSkipsTheRest()
        {
            const int glyphs = 5;
            var samples = Arc(6f, 2f, 257);
            var keys = new NativeArray<float>(samples.Length, Allocator.Temp);
            BendKernel.BuildKeys((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (float*)keys.GetUnsafePtr());
            var straight = Quads(glyphs, 0.8f, 0.6f, -0.2f, 0.7f);
            var output = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var live = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var recovered = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var glyphStarts = new NativeArray<int>(glyphs, Allocator.Temp);
            var centers = new NativeArray<float>(glyphs, Allocator.Temp);
            var anchors = new NativeArray<float4>(glyphs, Allocator.Temp);
            var frames = new NativeArray<float3x4>(glyphs, Allocator.Temp);
            for (var g = 0; g < glyphs; g++)
            {
                glyphStarts[g] = g * 4;
                centers[g] = g * 0.8f + 0.4f;
                anchors[g] = new float4((straight[g * 4] + straight[g * 4 + 1] + straight[g * 4 + 2] + straight[g * 4 + 3]) * 0.25f, math.distance(straight[g * 4], straight[g * 4 + 2]));
            }
            var placement = new TextPlacement { WorldToLocal = float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.3f, 0.2f, 0.1f), new float3(0.5f)), Scale = 1.5f, Origin = 0f, Start = 0.5f, VerticalOffset = 0.25f };
            TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, (int*)glyphStarts.GetUnsafePtr(), (float*)centers.GetUnsafePtr(), glyphs, (float3*)straight.GetUnsafePtr(), (float3*)output.GetUnsafePtr(), (float3x4*)frames.GetUnsafePtr());
            live.CopyFrom(output);
            var middle = (output[4] + output[6]) * 0.5f;
            for (var v = 4; v < 8; v++) live[v] = middle;
            live[8] += new float3(0.1f, 0f, 0f);
            for (var v = 12; v < 16; v++) live[v] = math.lerp(anchors[3].xyz, straight[v], 0.5f);
            for (var v = 16; v < 20; v++) live[v] = straight[v];
            recovered.CopyFrom(straight);
            TextLayout.Unplace(placement.WorldToLocal, (int*)glyphStarts.GetUnsafePtr(), (float4*)anchors.GetUnsafePtr(), glyphs, (float3x4*)frames.GetUnsafePtr(), (float3*)live.GetUnsafePtr(), (float3*)output.GetUnsafePtr(), (float3*)recovered.GetUnsafePtr());
            for (var v = 0; v < 4; v++) Assert.That(recovered[v], Is.EqualTo(straight[v]));
            var center = (straight[4] + straight[6]) * 0.5f;
            for (var v = 4; v < 8; v++) Assert.That(math.distance(recovered[v], center), Is.LessThan(1e-4f));
            for (var v = 5; v < 8; v++) Assert.That(recovered[v], Is.EqualTo(recovered[4]));
            for (var v = 9; v < 12; v++) Assert.That(math.distance(recovered[v], straight[v]), Is.LessThan(1e-4f));
            Assert.That(math.distance(recovered[8], straight[8]), Is.GreaterThan(1e-2f));
            for (var v = 12; v < 20; v++) Assert.That(recovered[v], Is.EqualTo(live[v]));
            samples.Dispose();
            keys.Dispose();
            straight.Dispose();
            output.Dispose();
            live.Dispose();
            recovered.Dispose();
            glyphStarts.Dispose();
            centers.Dispose();
            anchors.Dispose();
            frames.Dispose();
        }

        [Test]
        public void PlaceWithoutFramesWritesTheSameVertices()
        {
            var samples = Arc(6f, 2f, 257);
            var keys = new NativeArray<float>(samples.Length, Allocator.Temp);
            BendKernel.BuildKeys((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (float*)keys.GetUnsafePtr());
            var straight = Quads(4, 0.8f, 0.6f, -0.2f, 0.7f);
            var withFrames = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var withoutFrames = new NativeArray<float3>(straight.Length, Allocator.Temp);
            var glyphStarts = new NativeArray<int>(4, Allocator.Temp);
            var centers = new NativeArray<float>(4, Allocator.Temp);
            var frames = new NativeArray<float3x4>(4, Allocator.Temp);
            for (var g = 0; g < 4; g++)
            {
                glyphStarts[g] = g * 4;
                centers[g] = (straight[g * 4].x + straight[g * 4 + 3].x) * 0.5f;
            }
            var placement = new TextPlacement { WorldToLocal = float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.3f, 0.2f, 0.1f), new float3(0.5f)), Scale = 1.5f, Origin = 0f, Start = 0.5f, VerticalOffset = 0.25f };
            TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, (int*)glyphStarts.GetUnsafePtr(), (float*)centers.GetUnsafePtr(), 4, (float3*)straight.GetUnsafePtr(), (float3*)withFrames.GetUnsafePtr(), (float3x4*)frames.GetUnsafePtr());
            TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, (int*)glyphStarts.GetUnsafePtr(), (float*)centers.GetUnsafePtr(), 4, (float3*)straight.GetUnsafePtr(), (float3*)withoutFrames.GetUnsafePtr(), null);
            for (var i = 0; i < straight.Length; i++) Assert.That(math.asuint(withoutFrames[i]), Is.EqualTo(math.asuint(withFrames[i])));
            samples.Dispose();
            keys.Dispose();
            straight.Dispose();
            withFrames.Dispose();
            withoutFrames.Dispose();
            glyphStarts.Dispose();
            centers.Dispose();
            frames.Dispose();
        }
    }
}
