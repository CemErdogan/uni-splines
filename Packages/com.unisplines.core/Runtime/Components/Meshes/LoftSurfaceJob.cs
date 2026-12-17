using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct LoftSurfaceJob : IJob, IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public float3* Positions;
        [NativeDisableUnsafePtrRestriction] public float3* Ups;
        [NativeDisableUnsafePtrRestriction] public float4* Colors;
        [NativeDisableUnsafePtrRestriction] public float* Across;
        public MeshTarget Target;
        public float4 Color;
        public int Columns;
        public int Rows;
        public bool AutomaticNormals;
        public bool Uniform;

        public void Execute()
        {
            for (var row = 0; row < Rows; row++) Execute(row);
        }

        public void Execute(int row)
        {
            if (Target.SkipTangents != 0) Write(row, false);
            else Write(row, true);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Write(int row, bool tangents)
        {
            var first = row * Columns;
            var above = math.max(row - 1, 0) * Columns;
            var below = math.min(row + 1, Rows - 1) * Columns;
            var rowSpan = math.max(math.min(row + 1, Rows - 1) - math.max(row - 1, 0), 1);
            var distance = 0f;
            for (var j = 0; j < Columns; j++)
            {
                var index = first + j;
                var left = first + math.max(j - 1, 0);
                var right = first + math.min(j + 1, Columns - 1);
                if (j > 0) distance += math.distance(Positions[index], Positions[index - 1]);
                var alongU = (Positions[right] - Positions[left]) / math.max(math.min(j + 1, Columns - 1) - math.max(j - 1, 0), 1);
                var alongV = (Positions[below + j] - Positions[above + j]) / rowSpan;
                var normal = AutomaticNormals ? SplineMath.UnitOr(math.cross(alongU, alongV), Ups[index]) : Ups[index];
                float2 uv;
                if (Uniform)
                {
                    uv = new float2(distance, Across[index]);
                    alongU = SplineMath.UnitOr(alongU, alongU);
                    alongV = SplineMath.UnitOr(alongV, alongV);
                }
                else
                {
                    uv = new float2((float)j / (Columns - 1), (float)row / (Rows - 1));
                    alongU *= Columns - 1;
                    alongV *= Rows - 1;
                }
                if (tangents) Target.Write(index, Positions[index], normal, alongU, alongV, MeshVertex.PackColor(Colors[index] * Color), uv);
                else Target.WriteWithoutTangent(index, Positions[index], normal, MeshVertex.PackColor(Colors[index] * Color), uv);
            }
            if (row + 1 >= Rows) return;
            var output = row * (Columns - 1) * 6;
            for (var j = 0; j + 1 < Columns; j++)
            {
                var a = first + j;
                var b = a + 1;
                var c = a + Columns;
                var d = c + 1;
                var face = math.cross(Positions[d] - Positions[a], Positions[c] - Positions[b]);
                var reference = Ups[a] + Ups[b] + Ups[c] + Ups[d];
                if (AutomaticNormals || math.dot(face, reference) >= 0f) Target.Quad(output, a, b, c, d);
                else Target.Quad(output, a, c, b, d);
                output += 6;
            }
        }
    }
}
