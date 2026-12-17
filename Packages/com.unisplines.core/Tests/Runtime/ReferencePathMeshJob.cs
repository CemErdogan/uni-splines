using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ReferencePathMeshJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
        [NativeDisableUnsafePtrRestriction] public float* Shape;
        public ReferenceMeshWriter Target;
        public int RingCount;
        public int Slices;
        public int ShapeLength;
        public float ShapeExposure;

        public static ReferencePathMeshJob From(in PathMeshJob job, in MeshTarget target, float* signMargins)
        {
            return new ReferencePathMeshJob
            {
                Rings = job.Rings,
                Shape = job.Shape,
                Target = new ReferenceMeshWriter(target, signMargins),
                RingCount = job.RingCount,
                Slices = job.Slices,
                ShapeLength = job.ShapeLength,
                ShapeExposure = job.ShapeExposure
            };
        }

        public void Execute()
        {
            for (var i = 0; i < RingCount; i++) Execute(i);
        }

        void Execute(int index)
        {
            var ring = Rings[index];
            var columns = Slices + 1;
            var first = index * columns;
            var width = ring.Radius * 2f;
            var color = MeshVertex.PackColor(ring.Color);
            var alongU = ring.Forward * ring.SpeedU;
            for (var k = 0; k <= Slices; k++)
            {
                var x = (float)k / Slices;
                ShapeAt(x, out var height, out var slope);
                var across = ring.Right * ((x - 0.5f) * width * ring.Scale.x) + ring.Up * (height * ring.Scale.y);
                across -= ring.Forward * math.clamp(math.dot(across, ring.Miter), -ring.MiterLimit, ring.MiterLimit);
                var normal = SplineMath.UnitOr(ring.Up * (width * ring.Scale.x) - ring.Right * (slope * ring.Scale.y), ring.Up);
                var alongV = ring.Right * (width * ring.Scale.x) + ring.Up * (slope * ring.Scale.y);
                Target.Write(first + k, ring.Position + across, normal, alongU, alongV, color, new float2(ring.U, x));
            }
            if (ring.Strip < 0) return;
            var previous = first - columns;
            var output = ring.Strip * Slices * 6;
            for (var k = 0; k < Slices; k++) Target.Quad(output + k * 6, previous + k, first + k, previous + k + 1, first + k + 1);
        }

        void ShapeAt(float x, out float height, out float slope)
        {
            if (ShapeLength < 2)
            {
                height = 0f;
                slope = 0f;
                return;
            }
            var last = ShapeLength - 1;
            var scaled = math.saturate(x) * last;
            var index = math.min((int)scaled, last - 1);
            var a = Shape[index];
            var b = Shape[index + 1];
            height = math.lerp(a, b, scaled - index) * ShapeExposure;
            slope = (b - a) * last * ShapeExposure;
        }
    }
}
