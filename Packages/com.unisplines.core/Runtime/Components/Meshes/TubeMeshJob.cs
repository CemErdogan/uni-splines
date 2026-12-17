using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct TubeMeshJob : IJob, IJobFor
    {
        public const int ChunkSize = 16;

        [NativeDisableUnsafePtrRestriction] public SweepRing* Rings;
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

        public int Columns => Sides + 1;

        public int ItemCount => RingCount + CapCount;

        public int ChunkCount => (ItemCount + ChunkSize - 1) / ChunkSize;

        [BurstCompile]
        public static void RunDirect([NoAlias] TubeMeshJob* job)
        {
            job->Execute();
        }

        public void Execute()
        {
            var min = new float3(float.MaxValue);
            var max = new float3(float.MinValue);
            Write(0, ItemCount, ref min, ref max);
            Target.Result->Min = min;
            Target.Result->Max = max;
        }

        public void Execute(int chunk)
        {
            var from = chunk * ChunkSize;
            var min = float3.zero;
            var max = float3.zero;
            Write(from, math.min(from + ChunkSize, ItemCount), ref min, ref max);
        }

        void Write(int from, int to, ref float3 min, ref float3 max)
        {
            var columns = Columns;
            var angles = stackalloc float3[columns];
            var step = Revolve / Sides;
            for (var j = 0; j < columns; j++)
            {
                math.sincos(StartAngle + j * step, out var sin, out var cos);
                angles[j] = new float3(cos, sin, (float)j / Sides);
            }
            for (var i = from; i < to; i++)
            {
                if (i < RingCount) WriteRing(i, angles, ref min, ref max);
                else WriteCap(i - RingCount, angles, ref min, ref max);
            }
        }

        void WriteRing(int index, [NoAlias] float3* angles, ref float3 boundsMin, ref float3 boundsMax)
        {
            var min = boundsMin;
            var max = boundsMax;
            var ring = Rings[index];
            var columns = Columns;
            var first = index * columns;
            var color = MeshVertex.PackColor(ring.Color);
            var twist = UVTwist * ring.Percent;
            var direction = Target.Direction;
            var center = math.transform(Target.WorldToLocal, ring.Position);
            var radiusX = ring.Right * (ring.Scale.x * ring.Radius);
            var radiusY = ring.Up * (ring.Scale.y * ring.Radius);
            var miterX = math.dot(radiusX, ring.Miter);
            var miterY = math.dot(radiusY, ring.Miter);
            var localX = math.mul(direction, radiusX);
            var localY = math.mul(direction, radiusY);
            var localForward = math.mul(direction, ring.Forward);
            var normalX = math.mul(Target.NormalToLocal, ring.Right * ring.Scale.y);
            var normalY = math.mul(Target.NormalToLocal, ring.Up * ring.Scale.x);
            var weightX = ring.Scale.y * ring.Scale.y;
            var weightY = ring.Scale.x * ring.Scale.x;
            var miterLimit = ring.MiterLimit;
            var uv = Target.Uv;
            var tangents = Target.SkipTangents == 0;
            var aligned = false;
            var ringTangent = float4.zero;
            var tangentU = float3.zero;
            var tangentX = float3.zero;
            var tangentY = float3.zero;
            var bitangentU = float3.zero;
            var bitangentX = float3.zero;
            var bitangentY = float3.zero;
            if (tangents)
            {
                var inverse = math.select(1f / uv.Scale, 0f, math.abs(uv.Scale) < 1e-12f);
                var rotation = uv.Rotation;
                var alongU = math.mul(direction, ring.Forward * ring.SpeedU);
                var span = ring.Radius * Revolve;
                var alongX = math.mul(direction, ring.Up * (ring.Scale.y * span));
                var alongY = math.mul(direction, ring.Right * (ring.Scale.x * span));
                tangentU = alongU * (rotation.x * inverse.x);
                tangentX = alongX * -(rotation.y * inverse.y);
                tangentY = alongY * (rotation.y * inverse.y);
                bitangentU = alongU * (rotation.y * inverse.x);
                bitangentX = alongX * (rotation.x * inverse.y);
                bitangentY = alongY * -(rotation.x * inverse.y);
                var alongSqU = math.dot(tangentU, tangentU);
                aligned = rotation.y == 0f && alongSqU >= SplineMath.DirectionEpsilonSq;
                var handedness = math.dot(math.cross(ring.Right, ring.Up), ring.Forward) * math.determinant(direction);
                var sign = ring.SpeedU * inverse.x * inverse.y * span * handedness > 0f ? -1f : 1f;
                ringTangent = new float4(tangentU * math.rsqrt(alongSqU), sign);
            }
            var vertices = Target.Vertices + first;
            for (var j = 0; j < columns; j++)
            {
                var angle = angles[j];
                var cos = angle.x;
                var sin = angle.y;
                var position = center + localX * cos + localY * sin - localForward * math.clamp(miterX * cos + miterY * sin, -miterLimit, miterLimit);
                min = math.min(min, position);
                max = math.max(max, position);
                var normal = normalX * cos + normalY * sin;
                var lengthSq = math.dot(normal, normal);
                var weight = weightX * cos * cos + weightY * sin * sin;
                var regular = weight >= SplineMath.DirectionEpsilonSq && lengthSq >= SplineMath.DirectionEpsilonSq * weight;
                normal = regular ? normal * math.rsqrt(lengthSq) : SurfaceNormal(ring, cos, sin);
                var tangent = float4.zero;
                if (tangents)
                {
                    if (aligned && regular)
                    {
                        tangent = ringTangent;
                    }
                    else
                    {
                        var along = tangentU + tangentX * cos + tangentY * sin;
                        var across = bitangentU + bitangentX * cos + bitangentY * sin;
                        var alongSq = math.dot(along, along);
                        tangent = regular && alongSq >= SplineMath.DirectionEpsilonSq ? new float4(along * math.rsqrt(alongSq), math.dot(math.cross(normal, along), across) < 0f ? -1f : 1f) : MeshTarget.Tangent(normal, along, across);
                    }
                }
                vertices[j] = new MeshVertex
                {
                    Position = position,
                    Normal = normal,
                    Tangent = tangent,
                    Color = color,
                    Uv = uv.Apply(new float2(ring.U, angle.z + twist))
                };
            }
            boundsMin = min;
            boundsMax = max;
            if (ring.Strip < 0) return;
            var previous = first - columns;
            var output = ring.Strip * Sides * 6;
            for (var j = 0; j < Sides; j++) Target.Quad(output + j * 6, previous + j, previous + j + 1, first + j, first + j + 1);
        }

        float3 SurfaceNormal(in SweepRing ring, float cos, float sin)
        {
            return Target.LocalNormal(SplineMath.UnitOr(ring.Right * (cos * ring.Scale.y) + ring.Up * (sin * ring.Scale.x), ring.Right * cos + ring.Up * sin));
        }

        void WriteCap(int cap, [NoAlias] float3* angles, ref float3 min, ref float3 max)
        {
            var ring = Rings[CapRings[cap]];
            var columns = Columns;
            var end = (cap & 1) == 1;
            var axis = end ? ring.Forward : -ring.Forward;
            var firstRow = (RingCount + cap * CapRows) * columns;
            var single = (RingCount + CapCount * CapRows) * columns + cap;
            var color = MeshVertex.PackColor(ring.Color);
            var axial = ring.Radius * 0.5f * (math.abs(ring.Scale.x) + math.abs(ring.Scale.y));
            var round = CapMode == TubeCapMode.Round;
            var direction = Target.Direction;
            var center = math.transform(Target.WorldToLocal, ring.Position);
            var localX = math.mul(direction, ring.Right * (ring.Scale.x * ring.Radius));
            var localY = math.mul(direction, ring.Up * (ring.Scale.y * ring.Radius));
            var localAxis = math.mul(direction, axis);
            var localRight = math.mul(direction, ring.Right);
            var localUp = math.mul(direction, ring.Up);
            var capNormal = Target.LocalNormal(axis);
            var tangents = Target.SkipTangents == 0;
            var capTangent = tangents ? MeshTarget.Tangent(capNormal, localRight, localUp) : float4.zero;
            var normalX = math.mul(Target.NormalToLocal, ring.Right * ring.Scale.y);
            var normalY = math.mul(Target.NormalToLocal, ring.Up * ring.Scale.x);
            var normalAxis = math.mul(Target.NormalToLocal, axis);
            var weightX = ring.Scale.y * ring.Scale.y;
            var weightY = ring.Scale.x * ring.Scale.x;
            for (var k = 0; k < CapRows; k++)
            {
                var latitude = round ? 0.5f * math.PI * k / CapRows : 0f;
                math.sincos(latitude, out var sinLatitude, out var cosLatitude);
                var vertices = Target.Vertices + firstRow + k * columns;
                var lift = localAxis * (axial * sinLatitude);
                for (var j = 0; j < columns; j++)
                {
                    var angle = angles[j];
                    var cos = angle.x;
                    var sin = angle.y;
                    var normal = capNormal;
                    var tangent = capTangent;
                    if (round)
                    {
                        var weight = weightX * cos * cos + weightY * sin * sin;
                        var blended = (normalX * cos + normalY * sin) * (cosLatitude * math.rsqrt(math.max(weight, SplineMath.DirectionEpsilonSq))) + normalAxis * sinLatitude;
                        var lengthSq = math.dot(blended, blended);
                        normal = weight >= SplineMath.DirectionEpsilonSq && lengthSq >= SplineMath.DirectionEpsilonSq ? blended * math.rsqrt(lengthSq) : RoundNormal(ring, axis, cos, sin, cosLatitude, sinLatitude);
                        if (tangents) tangent = MeshTarget.Tangent(normal, localRight, localUp);
                    }
                    var position = center + (localX * cos + localY * sin) * cosLatitude + lift;
                    min = math.min(min, position);
                    max = math.max(max, position);
                    vertices[j] = new MeshVertex
                    {
                        Position = position,
                        Normal = normal,
                        Tangent = tangent,
                        Color = color,
                        Uv = 0.5f + 0.5f * CapUVScale * cosLatitude * new float2(cos, sin)
                    };
                }
            }
            var apex = round ? center + localAxis * axial : center;
            min = math.min(min, apex);
            max = math.max(max, apex);
            Target.Vertices[single] = new MeshVertex
            {
                Position = apex,
                Normal = capNormal,
                Tangent = capTangent,
                Color = color,
                Uv = new float2(0.5f)
            };
            var output = BodyIndexCount + cap * CapIndexCount;
            for (var k = 0; k + 1 < CapRows; k++)
            {
                var row = firstRow + k * columns;
                var next = row + columns;
                for (var j = 0; j < Sides; j++)
                {
                    if (end) Target.Quad(output, row + j, row + j + 1, next + j, next + j + 1);
                    else Target.Quad(output, row + j, next + j, row + j + 1, next + j + 1);
                    output += 6;
                }
            }
            var last = firstRow + (CapRows - 1) * columns;
            for (var j = 0; j < Sides; j++)
            {
                if (end) Target.Triangle(output, last + j, last + j + 1, single);
                else Target.Triangle(output, last + j, single, last + j + 1);
                output += 3;
            }
        }

        float3 RoundNormal(in SweepRing ring, float3 axis, float cos, float sin, float cosLatitude, float sinLatitude)
        {
            var surface = SplineMath.UnitOr(ring.Right * (cos * ring.Scale.y) + ring.Up * (sin * ring.Scale.x), ring.Right * cos + ring.Up * sin);
            return Target.LocalNormal(math.normalize(surface * cosLatitude + axis * sinLatitude));
        }
    }
}
