using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
    unsafe struct TubeMeshJob : IJob, IJobFor
    {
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

        public int Columns => Sides + 1;

        public int ItemCount => RingCount + (CapMode == TubeCapMode.None ? 0 : 2);

        public void Execute()
        {
            var count = ItemCount;
            for (var i = 0; i < count; i++) Execute(i);
        }

        public void Execute(int index)
        {
            if (index < RingCount) WriteRing(index);
            else WriteCap(index - RingCount);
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
                Target.Write(first + j, ring.Position + offset, normal, alongU, alongV, color, new float2(ring.U, (float)j / Sides + twist));
            }
            if (ring.Strip < 0) return;
            var previous = first - Columns;
            var output = ring.Strip * Sides * 6;
            for (var j = 0; j < Sides; j++) Target.Quad(output + j * 6, previous + j, previous + j + 1, first + j, first + j + 1);
        }

        void WriteCap(int cap)
        {
            var ring = Rings[cap == 0 ? 0 : RingCount - 1];
            var direction = cap == 0 ? -ring.Forward : ring.Forward;
            var firstRow = (RingCount + cap * CapRows) * Columns;
            var single = (RingCount + 2 * CapRows) * Columns + cap;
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
                    Target.WriteRaw(row + j, position, normal, ring.Right, ring.Up, color, uv);
                }
            }
            var apex = round ? ring.Position + direction * axial : ring.Position;
            Target.WriteRaw(single, apex, direction, ring.Right, ring.Up, color, new float2(0.5f));
            var output = BodyIndexCount + cap * CapIndexCount;
            var end = cap == 1;
            for (var k = 0; k + 1 < CapRows; k++)
            {
                var row = firstRow + k * Columns;
                var next = row + Columns;
                for (var j = 0; j < Sides; j++)
                {
                    if (end) Target.Quad(output, row + j, row + j + 1, next + j, next + j + 1);
                    else Target.Quad(output, row + j, next + j, row + j + 1, next + j + 1);
                    output += 6;
                }
            }
            var last = firstRow + (CapRows - 1) * Columns;
            for (var j = 0; j < Sides; j++)
            {
                if (end) Target.Triangle(output, last + j, last + j + 1, single);
                else Target.Triangle(output, last + j, single, last + j + 1);
                output += 3;
            }
        }
    }
}
