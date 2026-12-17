using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct ReferenceSurfaceMeshJob : IJob
    {
        const float MinMiterCosine = 0.2f;
        const float SmoothCosine = 0.94f;
        const float MinLengthSq = 1e-14f;

        [NativeDisableUnsafePtrRestriction] public CurveSample* Outline;
        [NativeDisableUnsafePtrRestriction] public CurveSample* Path;
        [NativeDisableUnsafePtrRestriction] public double2* Points;
        [NativeDisableUnsafePtrRestriction] public int* Previous;
        [NativeDisableUnsafePtrRestriction] public int* Next;
        [NativeDisableUnsafePtrRestriction] public byte* Reflex;
        [NativeDisableUnsafePtrRestriction] public int* Triangles;
        [NativeDisableUnsafePtrRestriction] public float3* Positions;
        [NativeDisableUnsafePtrRestriction] public float3* EdgeNormals;
        [NativeDisableUnsafePtrRestriction] public float* Distances;
        [NativeDisableUnsafePtrRestriction] public SurfaceRing* Rings;
        public ReferenceMeshWriter Target;
        public UVTransform SideUv;
        public float4 Color;
        public float3 FixedNormal;
        public int Count;
        public int PathCount;
        public int RingCount;
        public float Expand;
        public float Extrude;
        public bool UseFixedNormal;

        public static ReferenceSurfaceMeshJob From(in SurfaceMeshJob job, in MeshTarget target, float* signMargins)
        {
            return new ReferenceSurfaceMeshJob
            {
                Outline = job.Outline,
                Path = job.Path,
                Points = job.Points,
                Previous = job.Previous,
                Next = job.Next,
                Reflex = job.Reflex,
                Triangles = job.Triangles,
                Positions = job.Positions,
                EdgeNormals = job.EdgeNormals,
                Distances = job.Distances,
                Rings = job.Rings,
                SideUv = job.SideUv,
                Color = job.Color,
                FixedNormal = job.FixedNormal,
                Count = job.Count,
                PathCount = job.PathCount,
                RingCount = job.RingCount,
                Expand = job.Expand,
                Extrude = job.Extrude,
                UseFixedNormal = job.UseFixedNormal,
                Target = new ReferenceMeshWriter(target, signMargins)
            };
        }

        public void Execute()
        {
            var n = Count;
            for (var i = 0; i < n; i++) Positions[i] = Outline[i].Position;
            var center = float3.zero;
            for (var i = 0; i < n; i++) center += Positions[i];
            center /= n;
            var newell = float3.zero;
            var upSum = float3.zero;
            for (var i = 0; i < n; i++)
            {
                newell += math.cross(Positions[i] - center, Positions[(i + 1) % n] - center);
                upSum += Outline[i].Up;
            }
            float3 normal;
            if (UseFixedNormal) normal = SplineMath.UnitOr(FixedNormal, new float3(0f, 1f, 0f));
            else if (!SplineMath.TryNormalize(newell, out normal)) normal = SplineMath.UnitOr(upSum, new float3(0f, 1f, 0f));
            if (math.dot(normal, upSum) < 0f) normal = -normal;
            var counterClockwise = math.dot(newell, normal) >= 0f;
            var axisU = math.right() - normal * normal.x;
            if (!SplineMath.TryNormalize(axisU, 1e-6f, out axisU)) axisU = SplineMath.UnitOr(new float3(0f, 0f, 1f) - normal * normal.z, SplineMath.PerpendicularUp(normal));
            var axisV = math.cross(normal, axisU);
            if (Expand != 0f) ExpandOutline(normal, counterClockwise);
            var uvMin = new float2(float.MaxValue);
            for (var i = 0; i < n; i++)
            {
                var offset = Positions[i] - center;
                var planar = new float2(math.dot(offset, axisU), math.dot(offset, axisV));
                Points[i] = planar;
                uvMin = math.min(uvMin, planar);
            }
            EarClipping.Triangulate(Points, n, Previous, Next, Reflex, Triangles, out var triangleCount);
            var walls = RingCount >= 2;
            if (walls) BuildRings(normal);
            var nearNormal = normal;
            if (walls && math.dot(Rings[1].Translation + math.mul(Rings[1].Rotation, center) - center, normal) > 0f) nearNormal = -normal;
            for (var i = 0; i < n; i++)
            {
                var uv = (float2)Points[i] - uvMin;
                Target.Write(i, Positions[i], nearNormal, axisU, axisV, VertexColor(i), uv);
            }
            var output = 0;
            var up = math.dot(nearNormal, normal) > 0f;
            for (var t = 0; t < triangleCount; t++)
            {
                var a = Triangles[t * 3];
                var b = Triangles[t * 3 + 1];
                var c = Triangles[t * 3 + 2];
                if (up) Target.Triangle(output, a, b, c);
                else Target.Triangle(output, a, c, b);
                output += 3;
            }
            if (walls)
            {
                var last = Rings[RingCount - 1];
                var farNormal = math.mul(last.Rotation, -nearNormal);
                var farU = math.mul(last.Rotation, axisU);
                var farV = math.mul(last.Rotation, axisV);
                for (var i = 0; i < n; i++)
                {
                    var uv = (float2)Points[i] - uvMin;
                    Target.Write(n + i, math.mul(last.Rotation, Positions[i]) + last.Translation, farNormal, farU, farV, VertexColor(i), uv);
                }
                for (var t = 0; t < triangleCount; t++)
                {
                    var a = Triangles[t * 3] + n;
                    var b = Triangles[t * 3 + 1] + n;
                    var c = Triangles[t * 3 + 2] + n;
                    if (up) Target.Triangle(output, a, c, b);
                    else Target.Triangle(output, a, b, c);
                    output += 3;
                }
                output = WriteWalls(normal, counterClockwise, output);
            }
            Target.Target.Result->IndexCount = output;
        }

        uint VertexColor(int index)
        {
            var sample = Outline[index].Color;
            return MeshVertex.PackColor(new float4(sample.r, sample.g, sample.b, sample.a) * Color);
        }

        void ExpandOutline(float3 normal, bool counterClockwise)
        {
            var n = Count;
            var side = counterClockwise ? 1f : -1f;
            for (var i = 0; i < n; i++)
            {
                var incoming = EdgeNormal(i, -1, normal, side);
                var outgoing = EdgeNormal(i, 1, normal, side);
                if (math.lengthsq(incoming) < 0.5f) incoming = outgoing;
                if (math.lengthsq(outgoing) < 0.5f) outgoing = incoming;
                if (!SplineMath.TryNormalize(incoming + outgoing, out var bisector)) bisector = outgoing;
                EdgeNormals[i] = bisector * (Expand / math.max(math.dot(bisector, outgoing), MinMiterCosine));
            }
            for (var i = 0; i < n; i++) Positions[i] += EdgeNormals[i];
        }

        float3 EdgeNormal(int i, int direction, float3 normal, float side)
        {
            var n = Count;
            var from = Positions[i];
            for (var step = 1; step < n; step++)
            {
                var edge = Positions[(i + direction * step + n * step) % n] - from;
                if (math.lengthsq(edge) <= MinLengthSq) continue;
                return SplineMath.UnitOr(math.cross(edge * direction, normal) * side, float3.zero);
            }
            return float3.zero;
        }

        void BuildRings(float3 normal)
        {
            if (PathCount < 2)
            {
                Rings[0] = new SurfaceRing { Rotation = float3x3.identity, Translation = float3.zero, V = 0f, Direction = -normal * math.sign(Extrude) };
                Rings[1] = new SurfaceRing { Rotation = float3x3.identity, Translation = -normal * Extrude, V = math.abs(Extrude), Direction = Rings[0].Direction };
                return;
            }
            var origin = Frame(Path[0]);
            var inverse = math.transpose(origin);
            var distance = 0f;
            for (var k = 0; k < RingCount; k++)
            {
                if (k > 0) distance += math.distance(Path[k].Position, Path[k - 1].Position);
                var rotation = math.mul(Frame(Path[k]), inverse);
                Rings[k] = new SurfaceRing
                {
                    Rotation = rotation,
                    Translation = Path[k].Position - math.mul(rotation, Path[0].Position),
                    V = distance,
                    Direction = SplineMath.UnitOr(Path[k].Forward, new float3(0f, 0f, 1f))
                };
            }
        }

        static float3x3 Frame(in CurveSample sample)
        {
            var forward = SplineMath.UnitOr(sample.Forward, new float3(0f, 0f, 1f));
            var up = SplineMath.OrthonormalUp(forward, sample.Up);
            return new float3x3(math.cross(up, forward), up, forward);
        }

        int WriteWalls(float3 normal, bool counterClockwise, int output)
        {
            var n = Count;
            var side = counterClockwise ? 1f : -1f;
            var previousNormal = float3.zero;
            for (var i = 0; i < n; i++)
            {
                var edge = Positions[(i + 1) % n] - Positions[i];
                var edgeNormal = math.lengthsq(edge) > MinLengthSq ? SplineMath.UnitOr(math.cross(edge, normal) * side, float3.zero) : float3.zero;
                EdgeNormals[i] = edgeNormal;
                if (math.lengthsq(edgeNormal) > 0.5f) previousNormal = edgeNormal;
            }
            for (var i = 0; i < n; i++)
            {
                if (math.lengthsq(EdgeNormals[i]) < 0.5f) EdgeNormals[i] = previousNormal;
                else previousNormal = EdgeNormals[i];
            }
            Distances[0] = 0f;
            for (var i = 1; i <= n; i++) Distances[i] = Distances[i - 1] + math.distance(Positions[i % n], Positions[i - 1]);
            var first = 2 * n;
            var sideTarget = Target;
            sideTarget.Target.Uv = SideUv;
            for (var k = 0; k < RingCount; k++)
            {
                var ring = Rings[k];
                var row = first + k * 2 * n;
                for (var i = 0; i < n; i++)
                {
                    var incoming = EdgeNormals[(i + n - 1) % n];
                    var outgoing = EdgeNormals[i];
                    var smooth = math.dot(incoming, outgoing) >= SmoothCosine;
                    var blended = SplineMath.UnitOr(incoming + outgoing, outgoing);
                    var position = math.mul(ring.Rotation, Positions[i]) + ring.Translation;
                    var vertexColor = VertexColor(i);
                    var alongIn = math.mul(ring.Rotation, SplineMath.UnitOr(Positions[i] - Positions[(i + n - 1) % n], incoming));
                    var alongOut = math.mul(ring.Rotation, SplineMath.UnitOr(Positions[(i + 1) % n] - Positions[i], outgoing));
                    var normalIn = math.mul(ring.Rotation, smooth ? blended : incoming);
                    var normalOut = math.mul(ring.Rotation, smooth ? blended : outgoing);
                    sideTarget.Write(row + 2 * i, position, normalIn, alongIn, ring.Direction, vertexColor, new float2(i == 0 ? Distances[n] : Distances[i], ring.V));
                    sideTarget.Write(row + 2 * i + 1, position, normalOut, alongOut, ring.Direction, vertexColor, new float2(Distances[i], ring.V));
                }
            }
            for (var k = 0; k + 1 < RingCount; k++)
            {
                var row = first + k * 2 * n;
                var nextRow = row + 2 * n;
                for (var i = 0; i < n; i++)
                {
                    var j = (i + 1) % n;
                    if (math.lengthsq(Positions[j] - Positions[i]) <= MinLengthSq) continue;
                    var a = row + 2 * i + 1;
                    var b = row + 2 * j;
                    var c = nextRow + 2 * i + 1;
                    var d = nextRow + 2 * j;
                    var pa = Target.Target.Vertices[a].Position;
                    if (math.lengthsq(Target.Target.Vertices[c].Position - pa) <= MinLengthSq) continue;
                    var face = math.cross(Target.Target.Vertices[b].Position - pa, Target.Target.Vertices[c].Position - pa);
                    if (math.dot(face, Target.Target.Vertices[a].Normal) >= 0f) Target.Quad(output, a, b, c, d);
                    else Target.Quad(output, a, c, b, d);
                    output += 6;
                }
            }
            return output;
        }
    }
}
