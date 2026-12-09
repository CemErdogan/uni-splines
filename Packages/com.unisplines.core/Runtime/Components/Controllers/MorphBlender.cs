using Unity.Burst;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class MorphBlender
    {
        const float MinLengthSq = 1e-12f;
        const float MinSine = 1e-4f;

        [BurstCompile]
        public static void Blend([NoAlias] ControlPoint* points, int pointCount, int channelCount, [NoAlias] float* weights, [NoAlias] int* modes, [NoAlias] ControlPoint* output)
        {
            var active = 0;
            var single = -1;
            var spherical = false;
            for (var k = 0; k < channelCount; k++)
            {
                if (weights[k] <= 0f) continue;
                active++;
                single = k;
                spherical |= modes[k] == (int)MorphInterpolation.Spherical;
            }
            if (active == 0)
            {
                UnsafeUtility.MemCpy(output, points, (long)pointCount * sizeof(ControlPoint));
                return;
            }
            var center = spherical ? Centroid(points, pointCount) : float3.zero;
            if (active == 1)
            {
                var channel = points + (long)(single + 1) * pointCount;
                var weight = weights[single];
                var mode = (MorphInterpolation)modes[single];
                for (var p = 0; p < pointCount; p++) output[p] = Mix(points[p], channel[p], weight, mode, center);
                return;
            }
            for (var p = 0; p < pointCount; p++)
            {
                var basePoint = points[p];
                var position = float3.zero;
                var tangentIn = float3.zero;
                var tangentOut = float3.zero;
                var normal = float3.zero;
                var size = 0f;
                var color = float4.zero;
                var mode = basePoint.Mode;
                for (var k = 0; k < channelCount; k++)
                {
                    var weight = weights[k];
                    if (weight <= 0f) continue;
                    var mixed = Mix(basePoint, points[(long)(k + 1) * pointCount + p], weight, (MorphInterpolation)modes[k], center);
                    position += mixed.Position - basePoint.Position;
                    tangentIn += mixed.TangentIn - basePoint.TangentIn;
                    tangentOut += mixed.TangentOut - basePoint.TangentOut;
                    normal += mixed.Normal - basePoint.Normal;
                    size += mixed.Size - basePoint.Size;
                    color += ToFloat4(mixed.Color) - ToFloat4(basePoint.Color);
                    if (weight >= 0.5f) mode = mixed.Mode;
                }
                var result = basePoint;
                result.Position += position;
                result.TangentIn += tangentIn;
                result.TangentOut += tangentOut;
                result.Normal = math.normalizesafe(basePoint.Normal + normal, basePoint.Normal);
                result.Size += size;
                result.Color = ToColor(ToFloat4(basePoint.Color) + color);
                result.Mode = mode;
                output[p] = result;
            }
        }

        static float3 Centroid(ControlPoint* points, int count)
        {
            var sum = float3.zero;
            for (var p = 0; p < count; p++) sum += points[p].Position;
            return count > 0 ? sum / count : sum;
        }

        static ControlPoint Mix(in ControlPoint from, in ControlPoint to, float weight, MorphInterpolation mode, float3 center)
        {
            if (weight >= 1f) return to;
            ControlPoint result;
            if (mode == MorphInterpolation.Spherical)
            {
                result.Position = center + Slerp(from.Position - center, to.Position - center, weight);
                result.TangentIn = Slerp(from.TangentIn, to.TangentIn, weight);
                result.TangentOut = Slerp(from.TangentOut, to.TangentOut, weight);
                result.Normal = math.normalizesafe(Slerp(from.Normal, to.Normal, weight), from.Normal);
            }
            else
            {
                result.Position = math.lerp(from.Position, to.Position, weight);
                result.TangentIn = math.lerp(from.TangentIn, to.TangentIn, weight);
                result.TangentOut = math.lerp(from.TangentOut, to.TangentOut, weight);
                result.Normal = math.normalizesafe(math.lerp(from.Normal, to.Normal, weight), from.Normal);
            }
            result.Size = math.lerp(from.Size, to.Size, weight);
            result.Color = ToColor(math.lerp(ToFloat4(from.Color), ToFloat4(to.Color), weight));
            result.Mode = weight < 0.5f ? from.Mode : to.Mode;
            return result;
        }

        static float3 Slerp(float3 from, float3 to, float t)
        {
            var fromLengthSq = math.lengthsq(from);
            var toLengthSq = math.lengthsq(to);
            if (fromLengthSq < MinLengthSq || toLengthSq < MinLengthSq) return math.lerp(from, to, t);
            var fromLength = math.sqrt(fromLengthSq);
            var toLength = math.sqrt(toLengthSq);
            var a = from / fromLength;
            var b = to / toLength;
            var angle = math.acos(math.clamp(math.dot(a, b), -1f, 1f));
            var sine = math.sin(angle);
            var direction = sine < MinSine ? math.normalizesafe(math.lerp(a, b, t), a) : (math.sin((1f - t) * angle) * a + math.sin(t * angle) * b) / sine;
            return direction * math.lerp(fromLength, toLength, t);
        }

        static float4 ToFloat4(Color color)
        {
            return new float4(color.r, color.g, color.b, color.a);
        }

        static Color ToColor(float4 value)
        {
            return new Color(value.x, value.y, value.z, value.w);
        }
    }
}
