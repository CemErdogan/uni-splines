using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class SampleTrack
    {
        const float MinSpan = 1e-8f;
        const float MinLengthSq = 1e-16f;

        public static float BuildKeys(CurveSample* samples, int count, bool byDistance, float* keys)
        {
            if (count == 0) return 0f;
            if (!byDistance)
            {
                for (var i = 0; i < count; i++) keys[i] = (float)samples[i].Percent;
                return keys[count - 1];
            }
            var total = 0.0;
            keys[0] = 0f;
            for (var i = 1; i < count; i++)
            {
                total += math.distance(samples[i - 1].Position, samples[i].Position);
                keys[i] = (float)total;
            }
            return (float)total;
        }

        public static int Locate(float* keys, int count, float key)
        {
            var low = 0;
            var high = count - 2;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (keys[middle] <= key) low = middle;
                else high = middle - 1;
            }
            return low;
        }

        public static void Evaluate(CurveSample* samples, float* keys, int count, float key, out TrackFrame frame)
        {
            var index = Locate(keys, count, key);
            var a = samples[index];
            var b = samples[index + 1];
            var span = keys[index + 1] - keys[index];
            var valid = span > MinSpan;
            var inverse = valid ? 1f / span : 0f;
            var t = valid ? math.saturate((key - keys[index]) * inverse) : 0f;
            var chord = math.distance(a.Position, b.Position);
            var t2 = t * t;
            var t3 = t2 * t;
            var h00 = 2f * t3 - 3f * t2 + 1f;
            var h10 = t3 - 2f * t2 + t;
            var h01 = 3f * t2 - 2f * t3;
            var h11 = t3 - t2;
            var d00 = 6f * t2 - 6f * t;
            var d10 = 3f * t2 - 4f * t + 1f;
            var d11 = 3f * t2 - 2f * t;
            var tangentA = a.Forward * chord;
            var tangentB = b.Forward * chord;
            frame.Position = h00 * a.Position + h10 * tangentA + h01 * b.Position + h11 * tangentB;
            frame.PositionRate = (d00 * (a.Position - b.Position) + d10 * tangentA + d11 * tangentB) * inverse;
            Blend(math.cross(a.Up, a.Forward), math.cross(b.Up, b.Forward), t, inverse, out frame.Right, out frame.RightRate);
            Blend(a.Up, b.Up, t, inverse, out frame.Up, out frame.UpRate);
            frame.Size = math.lerp(a.Size, b.Size, t);
            frame.SizeRate = (b.Size - a.Size) * inverse;
        }

        static void Blend(float3 a, float3 b, float t, float inverse, out float3 value, out float3 rate)
        {
            var delta = b - a;
            var blended = a + delta * t;
            var lengthSq = math.dot(blended, blended);
            if (lengthSq < MinLengthSq)
            {
                value = a;
                rate = float3.zero;
                return;
            }
            var inverseLength = math.rsqrt(lengthSq);
            value = blended * inverseLength;
            rate = (delta - value * math.dot(value, delta)) * (inverseLength * inverse);
        }
    }
}
