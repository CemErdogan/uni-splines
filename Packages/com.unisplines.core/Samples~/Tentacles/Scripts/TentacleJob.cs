using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Samples.Tentacles
{
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct TentacleJob : IJob
    {
        const float EpsilonSq = 1e-10f;
        const float GoldenAngle = 2.39996323f;
        const float Turn = 2f * math.PI;

        [ReadOnly] public NativeArray<float3> Holds;
        [ReadOnly] public NativeArray<byte> Held;
        public NativeArray<float3> Feet;
        public NativeArray<float3> From;
        public NativeArray<float> Stride;
        public NativeArray<ControlPoint> Points;
        public float3 Body;
        public quaternion Rotation;
        public float3 Velocity;
        public float Time;
        public float DeltaTime;
        public int Legs;
        public int Fronds;
        public int PointsPerTentacle;
        public float Reach;
        public float Arch;
        public float StepDistance;
        public float StepTime;
        public float StepHeight;
        public float Lead;
        public float FrondLength;
        public float Wave;
        public float TipSize;

        public void Execute()
        {
            for (var i = 0; i < Legs; i++) Leg(i);
            var first = Feet.Length - Fronds;
            for (var i = 0; i < Fronds; i++) Frond(first + i, i);
        }

        void Leg(int index)
        {
            var share = Share(index);
            var angle = Turn * index / Legs;
            var spoke = math.mul(Rotation, new float3(math.cos(angle), 0f, math.sin(angle)));
            var home = Body + spoke * (Reach * (0.8f + 0.4f * share)) + Velocity * Lead;
            home.y = 0f;

            if (Held[index] != 0)
            {
                Feet[index] = Holds[index];
                Stride[index] = 1f;
            }
            else
            {
                var stride = Stride[index];
                if (stride >= 1f)
                {
                    var gap = math.distance(Feet[index], home);
                    var free = Stride[(index + Legs - 1) % Legs] >= 1f && Stride[(index + 1) % Legs] >= 1f;
                    if (gap > 2f * StepDistance || (gap > StepDistance && free))
                    {
                        From[index] = Feet[index];
                        stride = 0f;
                    }
                }
                if (stride < 1f)
                {
                    stride = math.min(stride + DeltaTime / StepTime, 1f);
                    Feet[index] = math.lerp(From[index], home, math.smoothstep(0f, 1f, stride)) + math.up() * (StepHeight * math.sin(math.PI * stride));
                }
                Stride[index] = stride;
            }

            var tip = Feet[index];
            var flat = tip - Body;
            flat.y = 0f;
            var length = math.length(flat);
            var outward = length > 1e-4f ? flat / length : spoke;
            var rise = Body + math.up() * Arch + outward * (0.3f * length);
            var land = tip - outward * (0.35f * length) + math.up() * (0.15f * Arch);
            Write(index, Body, rise, land, tip, Wave * length, 0f, share * Turn);
        }

        void Frond(int index, int order)
        {
            var share = Share(index);
            var height = 1f - 0.8f * (order + 0.5f) / Fronds;
            var ring = math.sqrt(1f - height * height);
            var angle = order * GoldenAngle;
            var direction = math.mul(Rotation, new float3(ring * math.cos(angle), height, ring * math.sin(angle)));
            var length = FrondLength * (0.75f + 0.5f * share) * (1f + 0.08f * math.sin(1.6f * Time - 4f * height));
            var drag = -0.25f * Velocity;
            var tip = Body + direction * length - math.up() * (0.3f * length * (1f - height)) + drag;
            var rise = Body + direction * (0.4f * length) + math.up() * (0.2f * length);
            var land = Body + direction * (0.8f * length) + math.up() * (0.1f * length) + 0.5f * drag;
            Feet[index] = tip;
            Write(index, Body, rise, land, tip, 0f, Wave * length, share * Turn);
        }

        void Write(int index, float3 b0, float3 b1, float3 b2, float3 b3, float middle, float end, float phase)
        {
            var first = index * PointsPerTentacle;
            var last = first + PointsPerTentacle - 1;
            var chord = b3 - b0;
            var side = math.normalizesafe(math.cross(math.up(), chord), math.right());
            var lift = math.normalizesafe(math.cross(chord, side), math.up());
            for (var i = first; i <= last; i++)
            {
                var t = (i - first) / (float)(PointsPerTentacle - 1);
                var u = 1f - t;
                var sway = side * math.sin(2.2f * Time - 5f * t + phase) + lift * math.cos(1.7f * Time - 4f * t + 1.3f * phase);
                var point = Points[i];
                point.Position = u * u * u * b0 + 3f * u * u * t * b1 + 3f * u * t * t * b2 + t * t * t * b3 + sway * (middle * 4f * t * u + end * t);
                point.Size = math.lerp(1f, TipSize, t * math.sqrt(t));
                Points[i] = point;
            }
            var normal = lift;
            for (var i = first; i <= last; i++)
            {
                var point = Points[i];
                normal = Perpendicular(normal, Points[math.min(i + 1, last)].Position - Points[math.max(i - 1, first)].Position);
                point.Normal = normal;
                Points[i] = point;
            }
        }

        static float Share(int index)
        {
            return (math.hash(new int2(index, 17)) & 0xFFFF) / 65535f;
        }

        static float3 Perpendicular(float3 normal, float3 along)
        {
            var lengthSq = math.lengthsq(along);
            if (lengthSq < EpsilonSq) return normal;
            var flat = normal - along * (math.dot(normal, along) / lengthSq);
            var flatSq = math.lengthsq(flat);
            if (flatSq > EpsilonSq) return flat * math.rsqrt(flatSq);
            var size = math.abs(along);
            var axis = size.x <= size.y && size.x <= size.z ? math.right() : size.y <= size.z ? math.up() : math.forward();
            return math.normalize(math.cross(along, axis));
        }
    }
}
