using System;
using Unity.Mathematics;

namespace UniSplines
{
    public static partial class SplineOps
    {
        public enum Axis
        {
            X,
            Y,
            Z
        }

        public enum FlattenTarget
        {
            Positions,
            Tangents,
            Both
        }

        public static float3 Center(ReadOnlySpan<ControlPoint> points, ReadOnlySpan<int> selection)
        {
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            var sum = float3.zero;
            var used = 0;
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                sum += points[index].Position;
                used++;
            }
            return used == 0 ? float3.zero : sum / used;
        }

        public static void MoveCenterTo(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 target)
        {
            var offset = target - Center(points, selection);
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (TrySelected(selection, k, count, out var index)) points[index].Position += offset;
            }
        }

        public static void Flatten(Span<ControlPoint> points, ReadOnlySpan<int> selection, Axis axis, FlattenTarget target)
        {
            var a = (int)axis;
            var plane = Center(points, selection)[a];
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                ref var point = ref points[index];
                if (target != FlattenTarget.Tangents) point.Position[a] = plane;
                if (target == FlattenTarget.Positions) continue;
                point.TangentIn[a] = 0f;
                point.TangentOut[a] = 0f;
            }
        }

        public static void Mirror(Span<ControlPoint> points, ReadOnlySpan<int> selection, Axis axis)
        {
            var a = (int)axis;
            var plane = Center(points, selection)[a];
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (TrySelected(selection, k, count, out var index)) points[index] = Reflected(points[index], a, plane);
            }
        }

        public static void DistributeEvenly(Span<ControlPoint> points, ReadOnlySpan<int> selection, NativeSpline spline)
        {
            var count = points.Length;
            if (count < 3 || !Matches(points, spline)) return;
            var first = count;
            var last = -1;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                first = math.min(first, index);
                last = math.max(last, index);
            }
            if (last - first < 2) return;
            var distances = spline.SegmentDistances;
            var startDistance = distances[first];
            var spacing = (distances[last] - startDistance) / (last - first);
            var localToWorld = spline.LocalToWorld;
            var worldToLocal = math.inverse(localToWorld);
            var bezier = spline.Type == SplineType.Bezier;
            var handle = (float)spacing / 3f;
            for (var i = first + 1; i < last; i++)
            {
                spline.Evaluate(spline.GetPercent(startDistance + spacing * (i - first)), out var sample);
                ref var point = ref points[i];
                point.Position = math.transform(worldToLocal, sample.Position);
                if (!bezier) continue;
                var tangent = math.rotate(worldToLocal, sample.Forward) * handle;
                point.TangentIn = -tangent;
                point.TangentOut = tangent;
                point.Mode = Relax(point.Mode, point.TangentIn, point.TangentOut);
            }
            if (!bezier) return;
            ref var firstPoint = ref points[first];
            firstPoint.TangentOut = Resized(firstPoint.TangentOut, handle, localToWorld, worldToLocal);
            firstPoint.Mode = Relax(firstPoint.Mode, firstPoint.TangentIn, firstPoint.TangentOut);
            ref var lastPoint = ref points[last];
            lastPoint.TangentIn = Resized(lastPoint.TangentIn, handle, localToWorld, worldToLocal);
            lastPoint.Mode = Relax(lastPoint.Mode, lastPoint.TangentIn, lastPoint.TangentOut);
        }

        static float3 Resized(float3 tangent, float worldLength, in float4x4 localToWorld, in float4x4 worldToLocal)
        {
            if (!SplineMath.TryNormalize(math.rotate(localToWorld, tangent), out var direction)) return tangent;
            return math.rotate(worldToLocal, direction) * worldLength;
        }

        static ControlPoint Reflected(in ControlPoint point, int axis, float plane)
        {
            var reflected = point;
            reflected.Position[axis] = 2f * plane - point.Position[axis];
            reflected.TangentIn[axis] = -point.TangentIn[axis];
            reflected.TangentOut[axis] = -point.TangentOut[axis];
            reflected.Normal[axis] = -point.Normal[axis];
            return reflected;
        }
    }
}
