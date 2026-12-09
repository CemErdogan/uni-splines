using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct LineMeshJob : IJob, IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
        public MeshTarget Target;
        public int RingCount;
        public int Slices;
        public bool AutoOrient;

        public void Execute()
        {
            for (var i = 0; i < RingCount; i++) Execute(i);
        }

        public void Execute(int index)
        {
            var ring = Rings[index];
            var columns = Slices + 1;
            var first = index * columns;
            var color = MeshVertex.PackColor(ring.Color);
            var center = Target.LocalPosition(ring.Position);
            var forward = SplineMath.UnitOr(Target.LocalDirection(ring.Forward), ring.Forward);
            var up = Target.LocalNormal(ring.Up);
            var halfWidth = ring.Radius * ring.Scale.x;
            var localHalfWidth = halfWidth * math.length(Target.LocalDirection(ring.Right));
            for (var k = 0; k <= Slices; k++)
            {
                var x = (float)k / Slices;
                var side = 2f * x - 1f;
                var position = AutoOrient ? center : Target.LocalPosition(ring.Position + ring.Right * (side * halfWidth));
                Target.Vertices[first + k] = new MeshVertex
                {
                    Position = position,
                    Normal = up,
                    Tangent = new float4(forward, AutoOrient ? side * localHalfWidth : 0f),
                    Color = color,
                    Uv = Target.Uv.Apply(new float2(ring.U, x))
                };
            }
            if (ring.Strip < 0) return;
            var previous = first - columns;
            var output = ring.Strip * Slices * 6;
            for (var k = 0; k < Slices; k++) Target.Quad(output + k * 6, previous + k, first + k, previous + k + 1, first + k + 1);
        }
    }
}
