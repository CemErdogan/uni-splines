using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ReferenceTubeMeshJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
        [NativeDisableUnsafePtrRestriction] public float* SignMargins;
        public MeshTarget Target;
        public int RingCount;
        public int Sides;
        public float StartAngle;
        public float Revolve;
        public float UVTwist;
        public float CapUVScale;
        public TubeCapMode CapMode;
        public int CapRows;
        public int CapIndexCount;
        public int BodyIndexCount;
        public int4 CapRings;
        public int CapCount;

        public static ReferenceTubeMeshJob From(in TubeMeshJob job, in MeshTarget target, float* signMargins)
        {
            return new ReferenceTubeMeshJob
            {
                Rings = job.Rings,
                SignMargins = signMargins,
                Target = target,
                RingCount = job.RingCount,
                Sides = job.Sides,
                StartAngle = job.StartAngle,
                Revolve = job.Revolve,
                UVTwist = job.UVTwist,
                CapUVScale = job.CapUVScale,
                CapMode = job.CapMode,
                CapRows = job.CapRows,
                CapIndexCount = job.CapIndexCount,
                BodyIndexCount = job.BodyIndexCount,
                CapRings = job.CapRings,
                CapCount = job.CapCount
            };
        }

        int Columns => Sides + 1;

        public void Execute()
        {
            for (var i = 0; i < RingCount + CapCount; i++)
            {
                if (i < RingCount) WriteRing(i);
                else WriteCap(i - RingCount);
            }
        }

        void WriteRing(int index)
        {
            var ring = Rings[index];
            var first = index * Columns;
            var step = Revolve / Sides;
            var color = MeshVertex.PackColor(ring.Color);
            var alongU = ring.Forward * ring.SpeedU;
            var twist = UVTwist * ring.Percent;
            var angles = stackalloc float2[Sides + 1];
            for (var j = 0; j <= Sides; j++)
            {
                math.sincos(StartAngle + j * step, out var sinAngle, out var cosAngle);
                angles[j] = new float2(cosAngle, sinAngle);
            }
            for (var j = 0; j <= Sides; j++)
            {
                var cos = angles[j].x;
                var sin = angles[j].y;
                var offset = (ring.Right * (cos * ring.Scale.x) + ring.Up * (sin * ring.Scale.y)) * ring.Radius;
                offset -= ring.Forward * math.clamp(math.dot(offset, ring.Miter), -ring.MiterLimit, ring.MiterLimit);
                var normal = SplineMath.UnitOr(ring.Right * (cos * ring.Scale.y) + ring.Up * (sin * ring.Scale.x), ring.Right * cos + ring.Up * sin);
                var alongV = (ring.Up * (cos * ring.Scale.y) - ring.Right * (sin * ring.Scale.x)) * (ring.Radius * Revolve);
                Write(first + j, ring.Position + offset, normal, alongU, alongV, color, new float2(ring.U, (float)j / Sides + twist));
            }
            if (ring.Strip < 0) return;
            var previous = first - Columns;
            var output = ring.Strip * Sides * 6;
            for (var j = 0; j < Sides; j++) Quad(output + j * 6, previous + j, previous + j + 1, first + j, first + j + 1);
        }

        void WriteCap(int cap)
        {
            var ring = Rings[CapRings[cap]];
            var end = (cap & 1) == 1;
            var direction = end ? ring.Forward : -ring.Forward;
            var firstRow = (RingCount + cap * CapRows) * Columns;
            var single = (RingCount + CapCount * CapRows) * Columns + cap;
            var step = Revolve / Sides;
            var color = MeshVertex.PackColor(ring.Color);
            var axial = ring.Radius * 0.5f * (math.abs(ring.Scale.x) + math.abs(ring.Scale.y));
            var round = CapMode == TubeCapMode.Round;
            for (var k = 0; k < CapRows; k++)
            {
                var latitude = round ? 0.5f * math.PI * k / CapRows : 0f;
                math.sincos(latitude, out var sinLatitude, out var cosLatitude);
                var row = firstRow + k * Columns;
                for (var j = 0; j <= Sides; j++)
                {
                    math.sincos(StartAngle + j * step, out var sin, out var cos);
                    var radial = (ring.Right * (cos * ring.Scale.x) + ring.Up * (sin * ring.Scale.y)) * ring.Radius;
                    var surface = SplineMath.UnitOr(ring.Right * (cos * ring.Scale.y) + ring.Up * (sin * ring.Scale.x), ring.Right * cos + ring.Up * sin);
                    var position = ring.Position + radial * cosLatitude + direction * (axial * sinLatitude);
                    var normal = round ? math.normalize(surface * cosLatitude + direction * sinLatitude) : direction;
                    var uv = 0.5f + 0.5f * CapUVScale * cosLatitude * new float2(cos, sin);
                    WriteRaw(row + j, position, normal, ring.Right, ring.Up, color, uv);
                }
            }
            var apex = round ? ring.Position + direction * axial : ring.Position;
            WriteRaw(single, apex, direction, ring.Right, ring.Up, color, new float2(0.5f));
            var output = BodyIndexCount + cap * CapIndexCount;
            for (var k = 0; k + 1 < CapRows; k++)
            {
                var row = firstRow + k * Columns;
                var next = row + Columns;
                for (var j = 0; j < Sides; j++)
                {
                    if (end) Quad(output, row + j, row + j + 1, next + j, next + j + 1);
                    else Quad(output, row + j, next + j, row + j + 1, next + j + 1);
                    output += 6;
                }
            }
            var last = firstRow + (CapRows - 1) * Columns;
            for (var j = 0; j < Sides; j++)
            {
                if (end) Triangle(output, last + j, last + j + 1, single);
                else Triangle(output, last + j, single, last + j + 1);
                output += 3;
            }
        }

        void Write(int index, float3 position, float3 normal, float3 alongU, float3 alongV, uint color, float2 uv)
        {
            var inverse = math.select(1f / Target.Uv.Scale, 0f, math.abs(Target.Uv.Scale) < 1e-12f);
            var rotation = Target.Uv.Rotation;
            var tangent = alongU * (rotation.x * inverse.x) - alongV * (rotation.y * inverse.y);
            var bitangent = alongU * (rotation.y * inverse.x) + alongV * (rotation.x * inverse.y);
            var scaled = uv * Target.Uv.Scale;
            var applied = new float2(scaled.x * rotation.x - scaled.y * rotation.y, scaled.x * rotation.y + scaled.y * rotation.x) + Target.Uv.Offset;
            WriteRaw(index, position, normal, tangent, bitangent, color, applied);
        }

        void WriteRaw(int index, float3 position, float3 normal, float3 tangent, float3 bitangent, uint color, float2 uv)
        {
            var localNormal = SplineMath.UnitOr(math.mul(Target.NormalToLocal, normal), normal);
            var direction = new float3x3(Target.WorldToLocal.c0.xyz, Target.WorldToLocal.c1.xyz, Target.WorldToLocal.c2.xyz);
            var localTangent = Tangent(localNormal, math.mul(direction, tangent), math.mul(direction, bitangent));
            var localBitangent = math.mul(direction, bitangent);
            SignMargins[index] = math.abs(math.dot(math.cross(localNormal, localTangent.xyz), localBitangent)) * math.rsqrt(math.max(math.lengthsq(localBitangent), 1e-30f));
            Target.Vertices[index] = new MeshVertex
            {
                Position = math.transform(Target.WorldToLocal, position),
                Normal = localNormal,
                Tangent = localTangent,
                Color = color,
                Uv = uv
            };
        }

        static float4 Tangent(float3 normal, float3 alongU, float3 alongV)
        {
            if (!SplineMath.TryNormalize(alongU - normal * math.dot(normal, alongU), math.max(SplineMath.DirectionEpsilonSq, 1e-8f * math.lengthsq(alongU)), out var tangent))
            {
                tangent = SplineMath.TryNormalize(math.cross(alongV, normal), out var fallback) ? fallback : SplineMath.PerpendicularUp(normal);
            }
            return new float4(tangent, math.dot(math.cross(normal, tangent), alongV) < 0f ? -1f : 1f);
        }

        void Quad(int index, int a, int b, int c, int d)
        {
            var output = Target.Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
            output[3] = b;
            output[4] = d;
            output[5] = c;
        }

        void Triangle(int index, int a, int b, int c)
        {
            var output = Target.Indices + index;
            output[0] = a;
            output[1] = b;
            output[2] = c;
        }
    }
}
