using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public static partial class SplineOps
    {
        const float MinKnotIntervalSq = 1e-12f;
        const float SplitEndTolerance = 1e-5f;

        public static int Insert(ReadOnlySpan<ControlPoint> points, SplineType type, bool closed, float knotParameterization, int segment, float u, NativeList<ControlPoint> output)
        {
            output.Clear();
            var count = points.Length;
            if (count < 2)
            {
                for (var i = 0; i < count; i++) output.Add(points[i]);
                return -1;
            }
            var segmentCount = closed ? count : count - 1;
            segment = math.clamp(segment, 0, segmentCount - 1);
            var end = SplineMath.Wrap(segment + 1, count);
            var inserted = Subdivide(points, type, closed, knotParameterization, segment, math.saturate(u), out var startOut, out var endIn);
            for (var i = 0; i < count; i++)
            {
                var point = points[i];
                if (type == SplineType.Bezier && i == segment)
                {
                    point.TangentOut = startOut;
                    point.Mode = Relax(point.Mode, point.TangentIn, point.TangentOut);
                }
                if (type == SplineType.Bezier && i == end)
                {
                    point.TangentIn = endIn;
                    point.Mode = Relax(point.Mode, point.TangentIn, point.TangentOut);
                }
                output.Add(point);
                if (i == segment) output.Add(inserted);
            }
            return segment + 1;
        }

        public static void Split(ReadOnlySpan<ControlPoint> points, SplineType type, bool closed, float knotParameterization, int segment, float u, NativeList<ControlPoint> first, NativeList<ControlPoint> second)
        {
            first.Clear();
            second.Clear();
            var count = points.Length;
            if (count < 2)
            {
                for (var i = 0; i < count; i++) first.Add(points[i]);
                return;
            }
            var segmentCount = closed ? count : count - 1;
            segment = math.clamp(segment, 0, segmentCount - 1);
            int splitIndex;
            if (u <= SplitEndTolerance || u >= 1f - SplitEndTolerance)
            {
                for (var i = 0; i < count; i++) first.Add(points[i]);
                splitIndex = SplineMath.Wrap(u <= SplitEndTolerance ? segment : segment + 1, count);
            }
            else
            {
                splitIndex = Insert(points, type, closed, knotParameterization, segment, u, first);
            }
            if (closed)
            {
                Break(first.AsArray().AsReadOnlySpan(), splitIndex, second);
                first.Clear();
                for (var i = 0; i < second.Length; i++) first.Add(second[i]);
                second.Clear();
                return;
            }
            for (var i = splitIndex; i < first.Length; i++) second.Add(first[i]);
            first.Resize(splitIndex + 1, NativeArrayOptions.UninitializedMemory);
        }

        public static void CatmullRomToBezier(Span<ControlPoint> points, bool closed, float knotParameterization)
        {
            SetCatmullRomTangents(points, ReadOnlySpan<int>.Empty, closed, knotParameterization);
        }

        public static void SetCatmullRomTangents(Span<ControlPoint> points, ReadOnlySpan<int> selection, bool closed, float knotParameterization)
        {
            var count = points.Length;
            if (count < 2) return;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                CatmullRomTangents(points, closed, knotParameterization, index, out var tangentIn, out var tangentOut);
                ref var point = ref points[index];
                point.TangentIn = tangentIn;
                point.TangentOut = tangentOut;
                point.Mode = Relax(TangentMode.Mirrored, tangentIn, tangentOut);
            }
        }

        static ControlPoint Subdivide(ReadOnlySpan<ControlPoint> points, SplineType type, bool closed, float knotParameterization, int segment, float u, out float3 startOut, out float3 endIn)
        {
            var start = points[segment];
            var end = points[SplineMath.Wrap(segment + 1, points.Length)];
            startOut = start.TangentOut;
            endIn = end.TangentIn;
            var point = ControlPoint.Lerp(start, end, u);
            point.Normal = SplineMath.UnitOr(point.Normal, start.Normal);
            point.TangentIn = float3.zero;
            point.TangentOut = float3.zero;
            switch (type)
            {
                case SplineType.Bezier:
                    SubdivideBezier(start.Position, end.Position, u, ref point, ref startOut, ref endIn);
                    break;
                case SplineType.CatmullRom:
                    CatmullRomTangents(points, closed, knotParameterization, segment, out _, out var handleOut);
                    CatmullRomTangents(points, closed, knotParameterization, segment + 1, out var handleIn, out _);
                    var b0 = start.Position;
                    var b3 = end.Position;
                    point.Position = Bezier(b0, b0 + handleOut, b3 + handleIn, b3, u);
                    break;
                case SplineType.BSpline:
                    point.Position = BSpline(points, closed, segment, u);
                    break;
                default:
                    point.Position = math.lerp(start.Position, end.Position, u);
                    break;
            }
            return point;
        }

        static void SubdivideBezier(float3 b0, float3 b3, float u, ref ControlPoint point, ref float3 startOut, ref float3 endIn)
        {
            if (math.lengthsq(startOut) < ZeroTangentLengthSq && math.lengthsq(endIn) < ZeroTangentLengthSq)
            {
                point.Position = math.lerp(b0, b3, u);
                return;
            }
            var b1 = b0 + startOut;
            var b2 = b3 + endIn;
            var a0 = math.lerp(b0, b1, u);
            var a1 = math.lerp(b1, b2, u);
            var a2 = math.lerp(b2, b3, u);
            var c0 = math.lerp(a0, a1, u);
            var c1 = math.lerp(a1, a2, u);
            var middle = math.lerp(c0, c1, u);
            point.Position = middle;
            point.TangentIn = c0 - middle;
            point.TangentOut = c1 - middle;
            point.Mode = Relax(TangentMode.Mirrored, point.TangentIn, point.TangentOut);
            startOut = a0 - b0;
            endIn = a2 - b3;
        }

        static float3 Bezier(float3 b0, float3 b1, float3 b2, float3 b3, float u)
        {
            var a0 = math.lerp(b0, b1, u);
            var a1 = math.lerp(b1, b2, u);
            var a2 = math.lerp(b2, b3, u);
            return math.lerp(math.lerp(a0, a1, u), math.lerp(a1, a2, u), u);
        }

        static float3 BSpline(ReadOnlySpan<ControlPoint> points, bool closed, int segment, float u)
        {
            var p0 = ControlPosition(points, closed, segment - 1);
            var p1 = ControlPosition(points, closed, segment);
            var p2 = ControlPosition(points, closed, segment + 1);
            var p3 = ControlPosition(points, closed, segment + 2);
            const float sixth = 1f / 6f;
            var b0 = (p0 + 4f * p1 + p2) * sixth;
            var b1 = (4f * p1 + 2f * p2) * sixth;
            var b2 = (2f * p1 + 4f * p2) * sixth;
            var b3 = (p1 + 4f * p2 + p3) * sixth;
            return Bezier(b0, b1, b2, b3, u);
        }

        static void CatmullRomTangents(ReadOnlySpan<ControlPoint> points, bool closed, float knotParameterization, int index, out float3 tangentIn, out float3 tangentOut)
        {
            var x0 = ControlPosition(points, closed, index - 1);
            var x1 = ControlPosition(points, closed, index);
            var x2 = ControlPosition(points, closed, index + 1);
            var halfAlpha = math.saturate(knotParameterization) * 0.5f;
            var d0 = KnotInterval(x0, x1, halfAlpha);
            var d1 = KnotInterval(x1, x2, halfAlpha);
            var v0 = (x1 - x0) / d0;
            var v1 = (x2 - x1) / d1;
            var tangent = (d1 * v0 + d0 * v1) / (d0 + d1);
            tangentIn = -tangent * (d0 / 3f);
            tangentOut = tangent * (d1 / 3f);
        }

        static float KnotInterval(float3 a, float3 b, float halfAlpha)
        {
            return math.pow(math.max(math.distancesq(a, b), MinKnotIntervalSq), halfAlpha);
        }

        static float3 ControlPosition(ReadOnlySpan<ControlPoint> points, bool closed, int index)
        {
            var count = points.Length;
            if (closed) return points[SplineMath.Wrap(index, count)].Position;
            if (index < 0) return 2f * points[0].Position - points[1].Position;
            if (index >= count) return 2f * points[count - 1].Position - points[count - 2].Position;
            return points[index].Position;
        }
    }
}
