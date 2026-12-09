using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.ParticleSystemJobs;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct SplineParticleJob : IJobParticleSystemParallelForBatch
    {
        const uint PercentSalt = 0x68E31DA4u;
        const uint AngleSalt = 0xB5297A4Du;
        const float HashScale = 1f / 16777216f;
        const float LatchedMarker = 0.5f;

        [ReadOnly] public NativeArray<ParticlePathPoint> Path;
        public float Length;
        public float4x4 WorldToSimulation;
        public EmitPoint EmitPoint;
        public MotionType MotionType;
        public byte ApplySize;
        public byte ApplyColor;
        public byte SecondStream;
        public int Capacity;

        public void Execute(ParticleSystemJobData particles, int startIndex, int count)
        {
            var colors = ApplyColor != 0 ? (byte*)particles.startColors.GetUnsafePtr() : null;
            var path = (ParticlePathPoint*)Path.GetUnsafeReadOnlyPtr();
            var pathCount = Path.Length;
            var positions = particles.positions;
            var velocities = particles.velocities;
            var sizes = particles.sizes;
            var sizesX = sizes.x;
            var sizesY = sizes.y;
            var sizesZ = sizes.z;
            var threeDimensionalSize = sizesY.IsCreated && sizesZ.IsCreated;
            var alive = particles.aliveTimePercent;
            var seeds = particles.randomSeeds;
            var custom = SecondStream != 0 ? particles.customData2 : particles.customData1;
            var births = custom.x;
            var markers = custom.y;
            var end = startIndex + count;
            for (var i = startIndex; i < end; i++)
            {
                var latched = markers[i] > LatchedMarker;
                float birth;
                if (latched)
                {
                    birth = births[i];
                }
                else
                {
                    birth = BirthPercent(i, seeds[i]);
                    births[i] = birth;
                    markers[i] = 1f;
                }
                var life = alive[i] * 0.01f;
                var percent = MotionType == MotionType.FollowForward ? birth + life * (1f - birth) : MotionType == MotionType.FollowBackward ? birth * (1f - life) : birth;
                var follows = MotionType == MotionType.FollowForward || MotionType == MotionType.FollowBackward;
                if (latched && !follows) continue;
                var point = ParticlePath.At(path, pathCount, Length, percent);
                var position = math.transform(WorldToSimulation, point.Position);
                positions.x[i] = position.x;
                positions.y[i] = position.y;
                positions.z[i] = position.z;
                var velocity = new float3(velocities.x[i], velocities.y[i], velocities.z[i]);
                var speed = math.length(velocity);
                if (follows)
                {
                    var direction = MotionType == MotionType.FollowForward ? point.Forward : -point.Forward;
                    WriteVelocity(velocities, i, Direction(direction) * speed);
                }
                else if (MotionType == MotionType.ByNormal)
                {
                    WriteVelocity(velocities, i, Direction(point.Up) * speed);
                }
                else if (MotionType == MotionType.ByNormalRandomized)
                {
                    var angle = Hash(seeds[i], AngleSalt) * 2f * math.PI;
                    var right = math.cross(point.Up, point.Forward);
                    WriteVelocity(velocities, i, Direction(point.Up * math.cos(angle) + right * math.sin(angle)) * speed);
                }
                if (latched) continue;
                if (ApplyColor != 0)
                {
                    var channels = colors + 4 * i;
                    channels[0] = (byte)(channels[0] * math.saturate(point.Color.x));
                    channels[1] = (byte)(channels[1] * math.saturate(point.Color.y));
                    channels[2] = (byte)(channels[2] * math.saturate(point.Color.z));
                    channels[3] = (byte)(channels[3] * math.saturate(point.Color.w));
                }
                if (ApplySize != 0)
                {
                    sizesX[i] *= point.Size;
                    if (threeDimensionalSize)
                    {
                        sizesY[i] *= point.Size;
                        sizesZ[i] *= point.Size;
                    }
                }
            }
        }

        float BirthPercent(int index, uint seed)
        {
            switch (EmitPoint)
            {
                case EmitPoint.Beginning:
                    return 0f;
                case EmitPoint.Ending:
                    return 1f;
                case EmitPoint.Ordered:
                    return Capacity > 1 ? math.saturate(index / (float)(Capacity - 1)) : 0f;
                default:
                    return Hash(seed, PercentSalt);
            }
        }

        float3 Direction(float3 world)
        {
            return math.normalizesafe(math.rotate(WorldToSimulation, world));
        }

        static void WriteVelocity(ParticleSystemNativeArray3 velocities, int index, float3 velocity)
        {
            velocities.x[index] = velocity.x;
            velocities.y[index] = velocity.y;
            velocities.z[index] = velocity.z;
        }

        static float Hash(uint seed, uint salt)
        {
            return (math.hash(new uint2(seed, salt)) >> 8) * HashScale;
        }
    }
}
