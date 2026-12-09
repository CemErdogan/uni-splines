using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    static class TestSplines
    {
        public static ControlPoint[] RandomPoints(uint seed, int count)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var point = new ControlPoint(random.NextFloat3(-10f, 10f))
                {
                    Normal = random.NextFloat3Direction(),
                    Size = random.NextFloat(0.1f, 3f),
                    Color = new Color(random.NextFloat(), random.NextFloat(), random.NextFloat(), random.NextFloat()),
                    Mode = TangentMode.Broken
                };
                point.TangentIn = random.NextFloat3(-3f, 3f);
                point.TangentOut = random.NextFloat3(-3f, 3f);
                points[i] = point;
            }
            return points;
        }

        public static NativeSpline Create(ControlPoint[] points, SplineType type, bool closed, float alpha = 0.5f)
        {
            var spline = new NativeSpline(Allocator.Persistent)
            {
                Type = type,
                Closed = closed,
                KnotParameterization = alpha
            };
            spline.SetPoints(points);
            spline.Rebuild();
            return spline;
        }

        public const int MatrixKinds = 4;

        public static float4x4 Matrix(int kind)
        {
            switch (kind)
            {
                case 0:
                    return float4x4.TRS(new float3(3f, -2f, 5f), quaternion.Euler(0.3f, 1.1f, -0.7f), new float3(2.5f));
                case 1:
                    return float4x4.TRS(new float3(-4f, 1f, 2f), quaternion.Euler(-0.9f, 0.4f, 1.3f), new float3(0.5f, 2f, 3.5f));
                case 2:
                    var shear = new float4x4(new float3x3(1f, 0.6f, 0f, 0f, 1f, 0.3f, 0.2f, 0f, 1f), float3.zero);
                    return math.mul(float4x4.TRS(new float3(1f, 2f, 3f), quaternion.Euler(0.2f, -0.5f, 0.8f), new float3(1.5f, 1f, 0.75f)), shear);
                default:
                    return float4x4.TRS(new float3(0.5f, 0f, -1f), quaternion.Euler(1f, 0.2f, 0.3f), new float3(-1.5f, 1f, 2f));
            }
        }

        public static double3 TransformPoint(in float4x4 matrix, float3 point)
        {
            return TransformVector(matrix, point) + ToDouble(matrix.c3.xyz);
        }

        public static double3 TransformVector(in float4x4 matrix, float3 vector)
        {
            return ToDouble(matrix.c0.xyz) * vector.x + ToDouble(matrix.c1.xyz) * vector.y + ToDouble(matrix.c2.xyz) * vector.z;
        }

        public static ControlPoint[] TransformPoints(ControlPoint[] points, in float4x4 matrix)
        {
            var result = new ControlPoint[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                result[i] = points[i];
                result[i].Position = (float3)TransformPoint(matrix, points[i].Position);
                result[i].TangentIn = (float3)TransformVector(matrix, points[i].TangentIn);
                result[i].TangentOut = (float3)TransformVector(matrix, points[i].TangentOut);
            }
            return result;
        }

        public static double3 ToDouble(float3 value)
        {
            return new double3(value.x, value.y, value.z);
        }

        public static float Extent(ControlPoint[] points)
        {
            var min = new float3(float.MaxValue);
            var max = new float3(float.MinValue);
            for (var i = 0; i < points.Length; i++)
            {
                var p = points[i];
                min = math.min(min, math.min(p.Position, math.min(p.Position + p.TangentIn, p.Position + p.TangentOut)));
                max = math.max(max, math.max(p.Position, math.max(p.Position + p.TangentIn, p.Position + p.TangentOut)));
            }
            return math.cmax(max - min);
        }

        public static bool IsFinite(in CurveSample sample)
        {
            return math.all(math.isfinite(sample.Position))
                && math.all(math.isfinite(sample.Forward))
                && math.all(math.isfinite(sample.Up))
                && math.isfinite(sample.Size)
                && math.isfinite(sample.Color.r) && math.isfinite(sample.Color.g)
                && math.isfinite(sample.Color.b) && math.isfinite(sample.Color.a)
                && math.isfinite(sample.Percent);
        }
    }
}
