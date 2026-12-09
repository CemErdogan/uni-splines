using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct WaveformMeshJob : IJob
    {
        const float MinSine = 1e-6f;

        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
        public MeshTarget Target;
        public float3 Origin;
        public float3 Axis;
        public int Count;
        public int Slices;
        public WaveformUVWrap Wrap;
        public bool Symmetry;

        int Emit(int output, int a, int b, int c)
        {
            var pa = Target.Vertices[a].Position;
            var first = Target.Vertices[b].Position - pa;
            var second = Target.Vertices[c].Position - pa;
            var cross = math.lengthsq(math.cross(first, second));
            if (cross <= MinSine * MinSine * math.lengthsq(first) * math.lengthsq(second) || cross == 0f) return output;
            Target.Triangle(output, a, b, c);
            return output + 3;
        }

        public void Execute()
        {
            var length = 0f;
            for (var i = 1; i < Count; i++) length += math.distance(Rings[i].Position, Rings[i - 1].Position);
            var uniformU = Wrap == WaveformUVWrap.UniformX || Wrap == WaveformUVWrap.Uniform;
            var uniformV = Wrap == WaveformUVWrap.UniformY || Wrap == WaveformUVWrap.Uniform;
            var columns = Slices + 1;
            var distance = 0f;
            var fallback = SplineMath.PerpendicularUp(Axis);
            var chord = Rings[Count - 1].Position - Rings[0].Position;
            if (!SplineMath.TryNormalize(math.cross(Axis, chord - Axis * math.dot(chord, Axis)), 1e-10f, out var flat)) flat = math.cross(Axis, fallback);
            for (var i = 0; i < Count; i++)
            {
                ref var ring = ref Rings[i];
                if (i > 0) distance += math.distance(ring.Position, Rings[i - 1].Position);
                var top = ring.Position;
                var height = math.dot(top - Origin, Axis);
                var bottom = top - Axis * (height * (Symmetry ? 2f : 1f));
                var forward = SplineMath.UnitOr(ring.Forward, fallback);
                var normal = SplineMath.UnitOr(math.cross(Axis, forward), flat);
                var axial = Axis * math.dot(forward, Axis);
                var bottomForward = Symmetry ? forward - 2f * axial : forward - axial;
                var across = bottom - top;
                var span = math.length(across);
                var uScale = uniformU ? 1f : length;
                var alongV = uniformV ? SplineMath.UnitOr(across, -Axis) : across;
                var u = uniformU ? distance : ring.Percent;
                var color = MeshVertex.PackColor(ring.Color);
                for (var r = 0; r <= Slices; r++)
                {
                    var fraction = (float)r / Slices;
                    var v = uniformV ? span * fraction : fraction;
                    var alongU = math.lerp(forward, bottomForward, fraction) * uScale;
                    Target.Write(i * columns + r, math.lerp(top, bottom, fraction), normal, alongU, alongV, color, new float2(u, v));
                }
            }
            var output = 0;
            for (var i = 1; i < Count; i++)
            {
                if (Rings[i].Strip < 0) continue;
                for (var r = 0; r < Slices; r++)
                {
                    var a = (i - 1) * columns + r;
                    var b = a + columns;
                    var c = a + 1;
                    var d = b + 1;
                    var face = math.cross(Target.Vertices[d].Position - Target.Vertices[a].Position, Target.Vertices[c].Position - Target.Vertices[b].Position);
                    var reference = Target.Vertices[a].Normal + Target.Vertices[b].Normal;
                    var flip = math.dot(face, reference) < 0f;
                    output = Emit(output, a, flip ? c : b, flip ? b : c);
                    output = Emit(output, flip ? c : b, d, flip ? b : c);
                }
            }
            Target.Result->IndexCount = output;
        }
    }
}
