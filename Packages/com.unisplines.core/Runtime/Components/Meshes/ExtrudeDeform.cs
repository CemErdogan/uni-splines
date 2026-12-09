using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class ExtrudeDeform
    {
        const float MinStep = 1e-6f;
        const float HermiteCosine = 0.94f;

        [BurstCompile]
        public static void BuildFrames([NoAlias] CurveSample* samples, int count, in ExtrudeFrameSettings settings, [NoAlias] ExtrudeFrame* frames)
        {
            var distance = 0f;
            math.sincos(settings.Rotation, out var sin, out var cos);
            for (var i = 0; i < count; i++)
            {
                ref var sample = ref samples[i];
                if (i > 0) distance += math.distance(sample.Position, samples[i - 1].Position);
                var forward = SplineMath.UnitOr(sample.Forward, new float3(0f, 0f, 1f));
                var up = SplineMath.OrthonormalUp(forward, sample.Up);
                var right = math.cross(up, forward);
                var rolledRight = right * cos + up * sin;
                var rolledUp = up * cos - right * sin;
                var scale = sample.Size * settings.Size * MeshScaleKey.Blend(settings.ScaleKeys, settings.ScaleKeyCount, settings.ScaleBlend, sample.Percent);
                frames[i] = new ExtrudeFrame
                {
                    Position = sample.Position + rolledRight * settings.Offset.x + rolledUp * settings.Offset.y + forward * settings.Offset.z,
                    Right = rolledRight,
                    Up = rolledUp,
                    Forward = forward,
                    Scale = scale,
                    Color = new float4(sample.Color.r, sample.Color.g, sample.Color.b, sample.Color.a) * settings.Color,
                    Distance = distance
                };
            }
        }

        public static int Locate(ExtrudeFrame* frames, int count, float distance)
        {
            var low = 0;
            var high = count - 1;
            while (high - low > 1)
            {
                var middle = (low + high) >> 1;
                if (frames[middle].Distance <= distance) low = middle;
                else high = middle;
            }
            return low;
        }

        public static void Bend(ExtrudeFrame* frames, int count, float distance, float2 section, float stretch, out float3 position, out float3x3 jacobian, out float3 forward, out float4 color)
        {
            var index = count > 1 ? Locate(frames, count, distance) : 0;
            var next = math.min(index + 1, count - 1);
            ref var a = ref frames[index];
            ref var b = ref frames[next];
            var length = b.Distance - a.Distance;
            var inverse = length > MinStep ? 1f / length : 0f;
            var t = (distance - a.Distance) * inverse;
            var slope = inverse;
            var chord = b.Position - a.Position;
            var chordDirection = chord * inverse;
            var startTangent = (math.dot(a.Forward, chordDirection) >= HermiteCosine ? a.Forward : chordDirection) * length;
            var endTangent = (math.dot(b.Forward, chordDirection) >= HermiteCosine ? b.Forward : chordDirection) * length;
            var t2 = t * t;
            var t3 = t2 * t;
            var center = a.Position * (2f * t3 - 3f * t2 + 1f) + startTangent * (t3 - 2f * t2 + t) + b.Position * (3f * t2 - 2f * t3) + endTangent * (t3 - t2);
            var centerSlope = (chord * (6f * t - 6f * t2) + startTangent * (3f * t2 - 4f * t + 1f) + endTangent * (3f * t2 - 2f * t)) * slope;
            Normalized(math.lerp(a.Right, b.Right, t), (b.Right - a.Right) * slope, out var right, out var rightSlope);
            Normalized(math.lerp(a.Up, b.Up, t), (b.Up - a.Up) * slope, out var up, out var upSlope);
            var scale = math.lerp(a.Scale.xy, b.Scale.xy, t);
            var scaleSlope = (b.Scale.xy - a.Scale.xy) * slope;
            var x = section.x;
            var y = section.y;
            position = center + right * (scale.x * x) + up * (scale.y * y);
            var along = centerSlope + right * (scaleSlope.x * x) + rightSlope * (scale.x * x) + up * (scaleSlope.y * y) + upSlope * (scale.y * y);
            if (length <= MinStep) along = a.Forward;
            jacobian = new float3x3(right * scale.x, up * scale.y, along * stretch);
            forward = SplineMath.UnitOr(math.lerp(a.Forward, b.Forward, t), a.Forward);
            color = math.lerp(a.Color, b.Color, t);
        }

        static void Normalized(float3 vector, float3 slope, out float3 unit, out float3 unitSlope)
        {
            var lengthSq = math.lengthsq(vector);
            if (lengthSq < 1e-12f)
            {
                unit = vector;
                unitSlope = slope;
                return;
            }
            var inverse = math.rsqrt(lengthSq);
            unit = vector * inverse;
            unitSlope = (slope - unit * math.dot(unit, slope)) * inverse;
        }

        public static float3 TransformNormal(float3x3 jacobian, float3 normal)
        {
            var cofactor = new float3x3(math.cross(jacobian.c1, jacobian.c2), math.cross(jacobian.c2, jacobian.c0), math.cross(jacobian.c0, jacobian.c1));
            var transformed = math.mul(cofactor, normal);
            var determinant = math.dot(jacobian.c0, cofactor.c0);
            return determinant < 0f ? -transformed : transformed;
        }

        public static void Place(ExtrudeFrame* frames, int count, float distance, out float3 position, out float3x3 rotation, out float3 scale, out float4 color)
        {
            var index = count > 1 ? Locate(frames, count, distance) : 0;
            var next = math.min(index + 1, count - 1);
            ref var a = ref frames[index];
            ref var b = ref frames[next];
            var length = b.Distance - a.Distance;
            var t = length > MinStep ? math.saturate((distance - a.Distance) / length) : 0f;
            position = math.lerp(a.Position, b.Position, t);
            var forward = SplineMath.UnitOr(math.lerp(a.Forward, b.Forward, t), a.Forward);
            var up = SplineMath.OrthonormalUp(forward, math.lerp(a.Up, b.Up, t));
            rotation = new float3x3(math.cross(up, forward), up, forward);
            scale = math.lerp(a.Scale, b.Scale, t);
            color = math.lerp(a.Color, b.Color, t);
        }
    }
}
