using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public struct SpawnPose
    {
        public float3 Position;
        public quaternion Rotation;
        public float3 Scale;
        public int Prefab;
    }

    public static class SpawnLayout
    {
        public const int MaxInstances = 10000;
        const float MinSpacing = 1e-3f;

        public static void Compute(NativeSpline spline, SpawnSettings settings, int prefabCount, List<SpawnPose> poses)
        {
            poses.Clear();
            if (!spline.IsCreated || spline.PointCount == 0 || prefabCount < 1) return;
            var length = spline.Length;
            var closed = spline.Closed;
            var count = InstanceCount(length, closed, settings);
            if (count == 0) return;
            var distances = new NativeArray<double>(count, Allocator.Temp);
            var samples = new NativeArray<CurveSample>(count, Allocator.Temp);
            for (var i = 0; i < count; i++) distances[i] = Distance(i, count, length, closed, settings);
            spline.EvaluateAtDistance(distances, samples);
            var random = new Random(settings.Seed == 0u ? 1u : settings.Seed);
            for (var i = 0; i < count; i++)
            {
                var prefab = settings.Order == SpawnOrder.Random ? random.NextInt(prefabCount) : i % prefabCount;
                var offset = math.lerp((float3)settings.PositionMin, settings.PositionMax, random.NextFloat3());
                var euler = math.lerp((float3)settings.RotationMin, settings.RotationMax, random.NextFloat3());
                var scaleT = settings.UniformScale ? new float3(random.NextFloat()) : random.NextFloat3();
                var frame = Frame(samples[i], settings.Alignment);
                poses.Add(new SpawnPose
                {
                    Position = samples[i].Position + math.mul(frame, offset),
                    Rotation = math.mul(frame, quaternion.Euler(math.radians(euler))),
                    Scale = math.lerp((float3)settings.ScaleMin, settings.ScaleMax, scaleT),
                    Prefab = prefab
                });
            }
            distances.Dispose();
            samples.Dispose();
        }

        public static int InstanceCount(float length, bool closed, SpawnSettings settings)
        {
            if (settings.Distribution == SpawnDistribution.Count) return math.clamp(settings.Count, 0, MaxInstances);
            var spacing = math.max(settings.Spacing, MinSpacing);
            var steps = (int)math.min(math.floor(length / spacing + 1e-4f), MaxInstances);
            return math.clamp(closed ? steps : steps + 1, 1, MaxInstances);
        }

        static double Distance(int index, int count, float length, bool closed, SpawnSettings settings)
        {
            if (settings.Distribution == SpawnDistribution.Spacing) return math.min(index * (double)math.max(settings.Spacing, MinSpacing), length);
            if (closed) return length * (double)index / count;
            return count == 1 ? 0.0 : length * (double)index / (count - 1);
        }

        static quaternion Frame(in CurveSample sample, SpawnAlignment alignment)
        {
            if (alignment == SpawnAlignment.AlignToSpline) return quaternion.LookRotationSafe(sample.Forward, sample.Up);
            var up = new float3(0f, 1f, 0f);
            var forward = math.normalizesafe(new float3(sample.Forward.x, 0f, sample.Forward.z), new float3(0f, 0f, 1f));
            return quaternion.LookRotationSafe(forward, up);
        }
    }
}
