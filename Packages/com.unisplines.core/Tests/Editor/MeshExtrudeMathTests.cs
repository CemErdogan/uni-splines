using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class MeshExtrudeMathTests
    {
        static NativeArray<ExtrudeFrame> Frames(int count, NativeArray<MeshScaleKey> keys)
        {
            var samples = new NativeArray<CurveSample>(count, Allocator.Temp);
            for (var i = 0; i < count; i++)
            {
                var t = i * 0.05f;
                var position = new float3(3f * math.cos(t), 0.8f * t, 3f * math.sin(t));
                var forward = math.normalize(new float3(-3f * math.sin(t), 0.8f, 3f * math.cos(t)));
                var roll = 1.3f * t;
                var up = math.mul(quaternion.AxisAngle(forward, roll), SplineMath.OrthonormalUp(forward, new float3(0f, 1f, 0f)));
                samples[i] = new CurveSample { Position = position, Forward = forward, Up = up, Size = 1f + 0.4f * math.sin(2f * t), Color = Color.white, Percent = (double)i / (count - 1) };
            }
            var frames = new NativeArray<ExtrudeFrame>(count, Allocator.Temp);
            var settings = new ExtrudeFrameSettings
            {
                Color = new float4(1f),
                Offset = new float3(0.1f, -0.2f, 0f),
                Size = 1.5f,
                Rotation = 0.3f,
                ScaleKeys = (MeshScaleKey*)keys.GetUnsafeReadOnlyPtr(),
                ScaleKeyCount = keys.Length,
                ScaleBlend = 1f
            };
            ExtrudeDeform.BuildFrames((CurveSample*)samples.GetUnsafeReadOnlyPtr(), count, settings, (ExtrudeFrame*)frames.GetUnsafePtr());
            samples.Dispose();
            return frames;
        }

        static float3 Deform(ExtrudeFrame* frames, int count, float3 local, float start, float stretch)
        {
            ExtrudeDeform.Bend(frames, count, start + local.z * stretch, local.xy, stretch, out var position, out _, out _, out _);
            return position;
        }

        [Test]
        public void BendJacobianMatchesFiniteDifferences()
        {
            var keys = new NativeArray<MeshScaleKey>(1, Allocator.Temp);
            keys[0] = new MeshScaleKey(new ModifierRegion(0.2, 0.7), new float3(1.8f, 0.6f, 1f));
            var frames = Frames(120, keys);
            var pointer = (ExtrudeFrame*)frames.GetUnsafeReadOnlyPtr();
            const float stretch = 1.7f;
            const float step = 1e-3f;
            var random = new Unity.Mathematics.Random(12345u);
            var worstColumn = 0f;
            var worstNormal = 0f;
            for (var trial = 0; trial < 200; trial++)
            {
                var index = random.NextInt(1, frames.Length - 2);
                var distance = math.lerp(frames[index].Distance, frames[index + 1].Distance, random.NextFloat(0.2f, 0.8f));
                var local = new float3(random.NextFloat(-0.6f, 0.6f), random.NextFloat(-0.6f, 0.6f), 0f);
                ExtrudeDeform.Bend(pointer, frames.Length, distance, local.xy, stretch, out _, out var jacobian, out _, out _);
                var start = distance;
                var columns = new float3x3(
                    (Deform(pointer, frames.Length, local + new float3(step, 0f, 0f), start, stretch) - Deform(pointer, frames.Length, local - new float3(step, 0f, 0f), start, stretch)) / (2f * step),
                    (Deform(pointer, frames.Length, local + new float3(0f, step, 0f), start, stretch) - Deform(pointer, frames.Length, local - new float3(0f, step, 0f), start, stretch)) / (2f * step),
                    (Deform(pointer, frames.Length, local + new float3(0f, 0f, step), start, stretch) - Deform(pointer, frames.Length, local - new float3(0f, 0f, step), start, stretch)) / (2f * step));
                var scale = math.max(math.length(jacobian.c2), 1f);
                worstColumn = math.max(worstColumn, math.length(columns.c0 - jacobian.c0) / scale);
                worstColumn = math.max(worstColumn, math.length(columns.c1 - jacobian.c1) / scale);
                worstColumn = math.max(worstColumn, math.length(columns.c2 - jacobian.c2) / scale);
                var normal = math.normalize(random.NextFloat3Direction());
                var expected = math.normalize(math.mul(math.transpose(math.inverse(columns)), normal));
                var actual = math.normalize(ExtrudeDeform.TransformNormal(jacobian, normal));
                worstNormal = math.max(worstNormal, math.distance(expected, actual));
            }
            frames.Dispose();
            keys.Dispose();
            Debug.Log($"[accuracy] extrude-jacobian column {worstColumn} normal {worstNormal}");
            Assert.That(worstColumn, Is.LessThan(5e-3f));
            Assert.That(worstNormal, Is.LessThan(5e-3f));
        }

        [Test]
        public void TransformNormalKeepsOrientationUnderMirroring()
        {
            var mirror = new float3x3(new float3(-1f, 0f, 0f), new float3(0f, 1f, 0f), new float3(0f, 0f, 2f));
            var normal = math.normalize(new float3(1f, 1f, 0f));
            var transformed = math.normalize(ExtrudeDeform.TransformNormal(mirror, normal));
            Assert.That(math.distance(transformed, math.normalize(new float3(-1f, 1f, 0f))), Is.LessThan(1e-5f));
        }
    }
}
