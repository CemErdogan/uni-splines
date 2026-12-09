using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class ParticlePath
    {
        [BurstCompile]
        public static void Fill([NoAlias] CurveSample* samples, int count, [NoAlias] ParticlePathPoint* path, out float length)
        {
            var distance = 0f;
            for (var i = 0; i < count; i++)
            {
                var sample = samples[i];
                if (i > 0) distance += math.distance(samples[i - 1].Position, sample.Position);
                path[i] = new ParticlePathPoint
                {
                    Position = sample.Position,
                    Distance = distance,
                    Forward = sample.Forward,
                    Size = sample.Size,
                    Up = sample.Up,
                    Color = new float4(sample.Color.r, sample.Color.g, sample.Color.b, sample.Color.a)
                };
            }
            length = distance;
        }

        public static ParticlePathPoint At(ParticlePathPoint* path, int count, float length, float percent)
        {
            if (count == 1) return path[0];
            percent = math.saturate(percent);
            if (length <= 0f)
            {
                var position = percent * (count - 1);
                var index = math.min((int)position, count - 2);
                return Lerp(path[index], path[index + 1], position - index);
            }
            var target = percent * length;
            var low = 0;
            var high = count - 2;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (path[middle].Distance <= target) low = middle;
                else high = middle - 1;
            }
            var a = path[low];
            var b = path[low + 1];
            var span = b.Distance - a.Distance;
            return Lerp(a, b, span > 0f ? math.saturate((target - a.Distance) / span) : 0f);
        }

        static ParticlePathPoint Lerp(in ParticlePathPoint a, in ParticlePathPoint b, float t)
        {
            return new ParticlePathPoint
            {
                Position = math.lerp(a.Position, b.Position, t),
                Distance = math.lerp(a.Distance, b.Distance, t),
                Forward = math.normalizesafe(math.lerp(a.Forward, b.Forward, t), a.Forward),
                Size = math.lerp(a.Size, b.Size, t),
                Up = math.normalizesafe(math.lerp(a.Up, b.Up, t), a.Up),
                Color = math.lerp(a.Color, b.Color, t)
            };
        }
    }
}
