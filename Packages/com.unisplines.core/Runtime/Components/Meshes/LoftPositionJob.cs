using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct LoftPositionJob : IJob, IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public CurveSample* Rails;
        [NativeDisableUnsafePtrRestriction] public float3* Positions;
        [NativeDisableUnsafePtrRestriction] public float3* Ups;
        [NativeDisableUnsafePtrRestriction] public float4* Colors;
        [NativeDisableUnsafePtrRestriction] public float* Across;
        public int RailCount;
        public int Columns;
        public int Rows;
        public int Subdivisions;
        public LoftInterpolation Interpolation;

        public void Execute()
        {
            for (var j = 0; j < Columns; j++) Execute(j);
        }

        public void Execute(int column)
        {
            var span = Subdivisions + 1;
            var last = RailCount - 1;
            var distance = 0f;
            for (var row = 0; row < Rows; row++)
            {
                var strip = math.min(row / span, last - 1);
                var t = (float)(row - strip * span) / span;
                var p1 = Rails[strip * Columns + column];
                var p2 = Rails[(strip + 1) * Columns + column];
                var p0 = strip > 0 ? Rails[(strip - 1) * Columns + column].Position : 2f * p1.Position - p2.Position;
                var p3 = strip + 2 <= last ? Rails[(strip + 2) * Columns + column].Position : 2f * p2.Position - p1.Position;
                var u0 = strip > 0 ? Rails[(strip - 1) * Columns + column].Up : p1.Up;
                var u3 = strip + 2 <= last ? Rails[(strip + 2) * Columns + column].Up : p2.Up;
                var weights = Weights(t);
                var index = row * Columns + column;
                Positions[index] = weights.x * p0 + weights.y * p1.Position + weights.z * p2.Position + weights.w * p3;
                Ups[index] = SplineMath.UnitOr(weights.x * u0 + weights.y * p1.Up + weights.z * p2.Up + weights.w * u3, p1.Up);
                Colors[index] = math.lerp(new float4(p1.Color.r, p1.Color.g, p1.Color.b, p1.Color.a), new float4(p2.Color.r, p2.Color.g, p2.Color.b, p2.Color.a), t);
                if (row > 0) distance += math.distance(Positions[index], Positions[index - Columns]);
                Across[index] = distance;
            }
        }

        float4 Weights(float t)
        {
            var t2 = t * t;
            var t3 = t2 * t;
            switch (Interpolation)
            {
                case LoftInterpolation.CatmullRom:
                    return 0.5f * new float4(-t3 + 2f * t2 - t, 3f * t3 - 5f * t2 + 2f, -3f * t3 + 4f * t2 + t, t3 - t2);
                case LoftInterpolation.BSpline:
                    var s = 1f - t;
                    return new float4(s * s * s, 3f * t3 - 6f * t2 + 4f, -3f * t3 + 3f * t2 + 3f * t + 1f, t3) * (1f / 6f);
                default:
                    return new float4(0f, 1f - t, t, 0f);
            }
        }
    }
}
