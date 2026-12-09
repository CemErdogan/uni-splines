using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Samples.Ropes
{
    [BurstCompile(FloatMode = FloatMode.Fast)]
    public struct RopeSolveJob : IJob
    {
        const float Epsilon = 1e-6f;
        const float ReachScale = 1.5f;

        public NativeArray<float3> Positions;
        public NativeArray<float3> Previous;
        public NativeArray<float> Lengths;
        [ReadOnly] public NativeArray<float3> PinsFrom;
        [ReadOnly] public NativeArray<float3> PinsTo;
        [ReadOnly] public NativeArray<float3> BarsFrom;
        [ReadOnly] public NativeArray<float3> BarsTo;
        [ReadOnly] public NativeArray<float> BarRadii;
        [ReadOnly] public NativeArray<float> Rest;
        public float4 Floor;
        public float3 Gravity;
        public float DeltaTime;
        public float Radius;
        public float Shrink;
        public float Bend;
        public float Damping;
        public int Count;
        public int Substeps;
        public int Iterations;

        public void Execute()
        {
            var strands = Positions.Length / Count;
            var bars = BarRadii.Length;
            var step = DeltaTime / Substeps;
            var fall = Gravity * (step * step);
            var keep = 1f - Damping;
            var rest = new NativeArray<float>(strands, Allocator.Temp);
            for (var sub = 1; sub <= Substeps; sub++)
            {
                var time = sub / (float)Substeps;
                for (var s = 0; s < strands; s++)
                {
                    var first = s * Count;
                    var last = first + Count - 1;
                    Pin(first, math.lerp(PinsFrom[2 * s], PinsTo[2 * s], time));
                    Pin(last, math.lerp(PinsFrom[2 * s + 1], PinsTo[2 * s + 1], time));
                    for (var i = first + 1; i < last; i++)
                    {
                        var position = Positions[i];
                        var velocity = (position - Previous[i]) * keep;
                        Previous[i] = position;
                        Positions[i] = position + velocity + fall;
                    }
                    Lengths[s] = Measure(first);
                    rest[s] = Shrink > 0f ? Lengths[s] * (1f - Shrink) / (Count - 1) : Rest[s];
                }
                for (var iteration = 0; iteration < Iterations; iteration++)
                {
                    for (var s = 0; s < strands; s++)
                    {
                        Tighten(s * Count, rest[s]);
                        if (Bend > 0f) Straighten(s * Count);
                    }
                    for (var s = 0; s < strands; s++)
                    {
                        for (var other = s + 1; other < strands; other++) Separate(s, other);
                        for (var bar = 0; bar < bars; bar++)
                        {
                            var from = math.lerp(BarsFrom[2 * bar], BarsTo[2 * bar], time);
                            var to = math.lerp(BarsFrom[2 * bar + 1], BarsTo[2 * bar + 1], time);
                            Avoid(s, from, to, Radius + BarRadii[bar]);
                        }
                    }
                    if (math.lengthsq(Floor.xyz) > 0f) Ground();
                }
            }
            for (var s = 0; s < strands; s++) Lengths[s] = Measure(s * Count);
            rest.Dispose();
        }

        void Pin(int index, float3 position)
        {
            Positions[index] = position;
            Previous[index] = position;
        }

        float Measure(int first)
        {
            var length = 0f;
            for (var i = first; i < first + Count - 1; i++) length += math.distance(Positions[i], Positions[i + 1]);
            return length;
        }

        void Tighten(int first, float rest)
        {
            var last = first + Count - 1;
            for (var i = first; i < last; i++)
            {
                var from = Positions[i];
                var to = Positions[i + 1];
                var offset = to - from;
                var length = math.length(offset);
                var fromFree = i == first ? 0f : 1f;
                var toFree = i + 1 == last ? 0f : 1f;
                if (length < Epsilon || fromFree + toFree == 0f) continue;
                var correction = offset * ((length - rest) / (length * (fromFree + toFree)));
                Positions[i] = from + correction * fromFree;
                Positions[i + 1] = to - correction * toFree;
            }
        }

        void Straighten(int first)
        {
            var last = first + Count - 1;
            for (var i = first + 1; i < last; i++)
            {
                var from = Positions[i - 1];
                var to = Positions[i + 1];
                var fromFree = i - 1 == first ? 0f : 1f;
                var toFree = i + 1 == last ? 0f : 1f;
                var correction = (0.5f * (from + to) - Positions[i]) * (Bend / (1f + 0.25f * (fromFree + toFree)));
                Positions[i] += correction;
                Positions[i - 1] = from - correction * (0.5f * fromFree);
                Positions[i + 1] = to - correction * (0.5f * toFree);
            }
        }

        void Separate(int strand, int other)
        {
            var first = strand * Count;
            var otherFirst = other * Count;
            var segments = Count - 1;
            var reach = ReachScale * (Lengths[strand] + Lengths[other]) / segments + 2f * Radius;
            var reachSq = reach * reach;
            var contactSq = 4f * Radius * Radius;
            for (var i = 0; i < segments; i++)
            {
                var a = first + i;
                for (var j = 0; j < segments; j++)
                {
                    var b = otherFirst + j;
                    var a0 = Positions[a];
                    var b0 = Positions[b];
                    if (math.distancesq(a0, b0) > reachSq) continue;
                    var a1 = Positions[a + 1];
                    var b1 = Positions[b + 1];
                    Closest(a0, a1, b0, b1, out var u, out var v);
                    var apart = math.lerp(a0, a1, u) - math.lerp(b0, b1, v);
                    var distanceSq = math.lengthsq(apart);
                    if (distanceSq >= contactSq) continue;
                    var distance = math.sqrt(distanceSq);
                    var normal = distance > Epsilon ? apart / distance : math.normalizesafe(math.cross(a1 - a0, b1 - b0), math.up());
                    var w0 = i == 0 ? 0f : 1f - u;
                    var w1 = i + 1 == segments ? 0f : u;
                    var w2 = j == 0 ? 0f : 1f - v;
                    var w3 = j + 1 == segments ? 0f : v;
                    var total = w0 * w0 + w1 * w1 + w2 * w2 + w3 * w3;
                    if (total < Epsilon) continue;
                    var push = normal * ((2f * Radius - distance) / total);
                    Positions[a] = a0 + push * w0;
                    Positions[a + 1] = a1 + push * w1;
                    Positions[b] = b0 - push * w2;
                    Positions[b + 1] = b1 - push * w3;
                }
            }
        }

        void Avoid(int strand, float3 from, float3 to, float clearance)
        {
            var first = strand * Count;
            var segments = Count - 1;
            for (var i = 0; i < segments; i++)
            {
                var a = first + i;
                var a0 = Positions[a];
                var a1 = Positions[a + 1];
                Closest(a0, a1, from, to, out var u, out var v);
                var apart = math.lerp(a0, a1, u) - math.lerp(from, to, v);
                var distanceSq = math.lengthsq(apart);
                if (distanceSq >= clearance * clearance) continue;
                var distance = math.sqrt(distanceSq);
                var normal = distance > Epsilon ? apart / distance : math.normalizesafe(math.cross(a1 - a0, to - from), math.up());
                var w0 = i == 0 ? 0f : 1f - u;
                var w1 = i + 1 == segments ? 0f : u;
                var total = w0 * w0 + w1 * w1;
                if (total < Epsilon) continue;
                var push = normal * ((clearance - distance) / total);
                Positions[a] = a0 + push * w0;
                Positions[a + 1] = a1 + push * w1;
            }
        }

        void Ground()
        {
            var strands = Positions.Length / Count;
            for (var s = 0; s < strands; s++)
            {
                var first = s * Count;
                for (var i = first + 1; i < first + Count - 1; i++)
                {
                    var position = Positions[i];
                    var depth = Radius - (math.dot(Floor.xyz, position) - Floor.w);
                    if (depth > 0f) Positions[i] = position + Floor.xyz * depth;
                }
            }
        }

        static void Closest(float3 a0, float3 a1, float3 b0, float3 b1, out float u, out float v)
        {
            var d1 = a1 - a0;
            var d2 = b1 - b0;
            var r = a0 - b0;
            var a = math.lengthsq(d1);
            var e = math.lengthsq(d2);
            var f = math.dot(d2, r);
            if (a <= Epsilon && e <= Epsilon)
            {
                u = 0f;
                v = 0f;
                return;
            }
            if (a <= Epsilon)
            {
                u = 0f;
                v = math.saturate(f / e);
                return;
            }
            var c = math.dot(d1, r);
            if (e <= Epsilon)
            {
                v = 0f;
                u = math.saturate(-c / a);
                return;
            }
            var b = math.dot(d1, d2);
            var denominator = a * e - b * b;
            u = denominator > Epsilon ? math.saturate((b * f - c * e) / denominator) : 0f;
            v = (b * u + f) / e;
            if (v < 0f)
            {
                v = 0f;
                u = math.saturate(-c / a);
            }
            else if (v > 1f)
            {
                v = 1f;
                u = math.saturate((b - c) / a);
            }
        }
    }
}
