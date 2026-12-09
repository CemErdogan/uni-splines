using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public static class SplinePrimitives
    {
        public readonly struct Shape
        {
            public readonly SplineType Type;
            public readonly bool Closed;

            public Shape(SplineType type, bool closed)
            {
                Type = type;
                Closed = closed;
            }
        }

        const float Kappa = 0.5522847498f;
        const int SpiralPointsPerTurn = 8;
        const float CoincidentRatio = 1e-5f;
        const float MinSpiralCurve = 0.01f;

        public static Shape Line(float length, int segments, bool centered, NativeList<ControlPoint> output)
        {
            output.Clear();
            segments = math.max(segments, 1);
            var start = centered ? -0.5f * length : 0f;
            for (var i = 0; i <= segments; i++) output.Add(FlatPoint(new float3(start + length * i / segments, 0f, 0f), float3.zero, TangentMode.Mirrored));
            return new Shape(SplineType.Linear, false);
        }

        public static Shape Ellipse(float2 radius, NativeList<ControlPoint> output)
        {
            output.Clear();
            for (var i = 0; i < 4; i++)
            {
                var angle = i * 0.5f * math.PI;
                math.sincos(angle, out var sin, out var cos);
                var handle = new float3(-radius.x * sin, radius.y * cos, 0f) * Kappa;
                output.Add(FlatPoint(new float3(radius.x * cos, radius.y * sin, 0f), handle, TangentMode.Mirrored));
            }
            return new Shape(SplineType.Bezier, true);
        }

        public static Shape Rectangle(float2 size, NativeList<ControlPoint> output)
        {
            output.Clear();
            var half = 0.5f * math.abs(size);
            output.Add(FlatPoint(new float3(half.x, -half.y, 0f), float3.zero, TangentMode.Mirrored));
            output.Add(FlatPoint(new float3(half.x, half.y, 0f), float3.zero, TangentMode.Mirrored));
            output.Add(FlatPoint(new float3(-half.x, half.y, 0f), float3.zero, TangentMode.Mirrored));
            output.Add(FlatPoint(new float3(-half.x, -half.y, 0f), float3.zero, TangentMode.Mirrored));
            return new Shape(SplineType.Linear, true);
        }

        public static Shape RoundedRectangle(float2 size, float2 radius, NativeList<ControlPoint> output)
        {
            output.Clear();
            var half = 0.5f * math.abs(size);
            radius = math.clamp(radius, 0f, half);
            var inner = half - radius;
            var coincident = CoincidentRatio * math.max(math.cmax(half), 1e-6f);
            for (var corner = 0; corner < 4; corner++)
            {
                var center = new float3(corner == 0 || corner == 3 ? inner.x : -inner.x, corner < 2 ? inner.y : -inner.y, 0f);
                var startAngle = corner * 0.5f * math.PI;
                math.sincos(startAngle, out var sin, out var cos);
                var arcStart = FlatPoint(center + new float3(radius.x * cos, radius.y * sin, 0f), float3.zero, TangentMode.Free);
                arcStart.TangentOut = new float3(-radius.x * sin, radius.y * cos, 0f) * Kappa;
                math.sincos(startAngle + 0.5f * math.PI, out sin, out cos);
                var arcEnd = FlatPoint(center + new float3(radius.x * cos, radius.y * sin, 0f), float3.zero, TangentMode.Free);
                arcEnd.TangentIn = -new float3(-radius.x * sin, radius.y * cos, 0f) * Kappa;
                AddMerged(output, arcStart, coincident);
                AddMerged(output, arcEnd, coincident);
            }
            var count = output.Length;
            if (count > 1 && math.distance(output[0].Position, output[count - 1].Position) <= coincident)
            {
                ref var first = ref output.ElementAt(0);
                first.TangentIn = output[count - 1].TangentIn;
                first.Mode = SplineOps.Relax(TangentMode.Mirrored, first.TangentIn, first.TangentOut);
                output.Resize(count - 1, NativeArrayOptions.UninitializedMemory);
            }
            return new Shape(SplineType.Bezier, true);
        }

        public static Shape Capsule(float radius, float height, NativeList<ControlPoint> output)
        {
            radius = math.abs(radius);
            return RoundedRectangle(new float2(2f * radius, math.max(math.abs(height), 2f * radius)), new float2(radius), output);
        }

        public static Shape Polygon(float radius, int sides, NativeList<ControlPoint> output)
        {
            output.Clear();
            sides = math.max(sides, 3);
            for (var i = 0; i < sides; i++) output.Add(FlatPoint(OnCircle(radius, i, sides), float3.zero, TangentMode.Mirrored));
            return new Shape(SplineType.Linear, true);
        }

        public static Shape Star(float radius, float depth, int sides, NativeList<ControlPoint> output)
        {
            output.Clear();
            sides = math.max(sides, 3);
            var innerRadius = radius * (1f - math.saturate(depth));
            for (var i = 0; i < 2 * sides; i++) output.Add(FlatPoint(OnCircle((i & 1) == 0 ? radius : innerRadius, i, 2 * sides), float3.zero, TangentMode.Mirrored));
            return new Shape(SplineType.Linear, true);
        }

        public static Shape Spiral(float startRadius, float endRadius, float stretch, float turns, bool clockwise, float curve, NativeList<ControlPoint> output)
        {
            output.Clear();
            turns = math.max(turns, 0f);
            curve = math.max(curve, MinSpiralCurve);
            var segments = math.max((int)math.ceil(turns * SpiralPointsPerTurn), 1);
            var step = 1f / segments;
            var sweep = (clockwise ? -2f : 2f) * math.PI * turns;
            for (var i = 0; i <= segments; i++)
            {
                var t = i * step;
                var radius = SpiralRadius(startRadius, endRadius, curve, t);
                var growth = i == 0 && curve < 1f
                    ? (SpiralRadius(startRadius, endRadius, curve, step) - radius) / step
                    : (endRadius - startRadius) * curve * math.pow(t, curve - 1f);
                math.sincos(sweep * t, out var sin, out var cos);
                var position = new float3(radius * cos, radius * sin, -stretch * t);
                var derivative = new float3(growth * cos - radius * sweep * sin, growth * sin + radius * sweep * cos, -stretch);
                output.Add(FlatPoint(position, derivative * (step / 3f), TangentMode.Mirrored));
            }
            return new Shape(SplineType.Bezier, false);
        }

        public static void Orient(Span<ControlPoint> points, quaternion rotation)
        {
            for (var i = 0; i < points.Length; i++)
            {
                ref var point = ref points[i];
                point.Position = math.mul(rotation, point.Position);
                point.TangentIn = math.mul(rotation, point.TangentIn);
                point.TangentOut = math.mul(rotation, point.TangentOut);
                point.Normal = math.mul(rotation, point.Normal);
            }
        }

        static float SpiralRadius(float startRadius, float endRadius, float curve, float t)
        {
            return math.lerp(startRadius, endRadius, math.pow(t, curve));
        }

        static float3 OnCircle(float radius, int index, int count)
        {
            math.sincos(0.5f * math.PI + 2f * math.PI * index / count, out var sin, out var cos);
            return new float3(radius * cos, radius * sin, 0f);
        }

        static void AddMerged(NativeList<ControlPoint> output, in ControlPoint point, float coincident)
        {
            var count = output.Length;
            if (count > 0 && math.distance(output[count - 1].Position, point.Position) <= coincident)
            {
                ref var previous = ref output.ElementAt(count - 1);
                previous.TangentOut = point.TangentOut;
                previous.Mode = SplineOps.Relax(TangentMode.Mirrored, previous.TangentIn, previous.TangentOut);
                return;
            }
            output.Add(point);
        }

        static ControlPoint FlatPoint(float3 position, float3 tangentOut, TangentMode mode)
        {
            return new ControlPoint
            {
                Position = position,
                TangentIn = -tangentOut,
                TangentOut = tangentOut,
                Normal = new float3(0f, 0f, -1f),
                Size = 1f,
                Color = Color.white,
                Mode = mode
            };
        }
    }
}
