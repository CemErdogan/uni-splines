using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct PathMeshJob : IJob, IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
        [NativeDisableUnsafePtrRestriction] public float* Shape;
        public MeshTarget Target;
        public int RingCount;
        public int Slices;
        public int ShapeLength;
        public float ShapeExposure;

        public void Execute()
        {
            for (var i = 0; i < RingCount; i++) Execute(i);
        }

        public void Execute(int index)
        {
            var ring = Rings[index];
            var columns = Slices + 1;
            var first = index * columns;
            var width = ring.Radius * 2f;
            var spanX = width * ring.Scale.x;
            var color = MeshVertex.PackColor(ring.Color);
            var direction = Target.Direction;
            var center = math.transform(Target.WorldToLocal, ring.Position);
            var localX = math.mul(direction, ring.Right * spanX);
            var localY = math.mul(direction, ring.Up * ring.Scale.y);
            var localForward = math.mul(direction, ring.Forward);
            var miterX = math.dot(ring.Right * spanX, ring.Miter);
            var miterY = math.dot(ring.Up * ring.Scale.y, ring.Miter);
            var normalUp = math.mul(Target.NormalToLocal, ring.Up * spanX);
            var normalRight = math.mul(Target.NormalToLocal, ring.Right * ring.Scale.y);
            var weightUp = spanX * spanX;
            var weightRight = ring.Scale.y * ring.Scale.y;
            var miterLimit = ring.MiterLimit;
            var uv = Target.Uv;
            var tangents = Target.SkipTangents == 0;
            var tangentBase = float3.zero;
            var tangentSlope = float3.zero;
            var bitangentBase = float3.zero;
            var bitangentSlope = float3.zero;
            if (tangents)
            {
                var inverse = math.select(1f / uv.Scale, 0f, math.abs(uv.Scale) < 1e-12f);
                var rotation = uv.Rotation;
                var alongU = math.mul(direction, ring.Forward * ring.SpeedU);
                tangentBase = alongU * (rotation.x * inverse.x) - localX * (rotation.y * inverse.y);
                tangentSlope = localY * -(rotation.y * inverse.y);
                bitangentBase = alongU * (rotation.y * inverse.x) + localX * (rotation.x * inverse.y);
                bitangentSlope = localY * (rotation.x * inverse.y);
            }
            var vertices = Target.Vertices + first;
            for (var k = 0; k <= Slices; k++)
            {
                var x = (float)k / Slices;
                ShapeAt(x, out var height, out var slope);
                var offset = x - 0.5f;
                var position = center + localX * offset + localY * height - localForward * math.clamp(miterX * offset + miterY * height, -miterLimit, miterLimit);
                var normal = normalUp - normalRight * slope;
                var lengthSq = math.dot(normal, normal);
                var weight = weightUp + weightRight * slope * slope;
                var regular = weight >= SplineMath.DirectionEpsilonSq && lengthSq >= SplineMath.DirectionEpsilonSq * weight;
                normal = regular ? normal * math.rsqrt(lengthSq) : Target.LocalNormal(SplineMath.UnitOr(ring.Up * spanX - ring.Right * (slope * ring.Scale.y), ring.Up));
                var tangent = float4.zero;
                if (tangents)
                {
                    var along = tangentBase + tangentSlope * slope;
                    var across = bitangentBase + bitangentSlope * slope;
                    var alongSq = math.dot(along, along);
                    tangent = regular && alongSq >= SplineMath.DirectionEpsilonSq ? new float4(along * math.rsqrt(alongSq), math.dot(math.cross(normal, along), across) < 0f ? -1f : 1f) : MeshTarget.Tangent(normal, along, across);
                }
                vertices[k] = new MeshVertex
                {
                    Position = position,
                    Normal = normal,
                    Tangent = tangent,
                    Color = color,
                    Uv = uv.Apply(new float2(ring.U, x))
                };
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
