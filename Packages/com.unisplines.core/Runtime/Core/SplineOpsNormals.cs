using System;
using Unity.Mathematics;

namespace UniSplines
{
    public static partial class SplineOps
    {
        public static void FlipNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection)
        {
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (TrySelected(selection, k, count, out var index)) points[index].Normal = -points[index].Normal;
            }
        }

        public static void SetNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 direction)
        {
            if (!SplineMath.TryNormalize(direction, out var normal)) return;
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (TrySelected(selection, k, count, out var index)) points[index].Normal = normal;
            }
        }

        public static void LookAtNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 target)
        {
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                ref var point = ref points[index];
                if (SplineMath.TryNormalize(target - point.Position, out var normal)) point.Normal = normal;
            }
        }

        public static void AlignNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 direction, NativeSpline spline)
        {
            if (!SplineMath.TryNormalize(direction, out direction) || !Matches(points, spline)) return;
            var worldToLocal = math.inverse(spline.LocalToWorld);
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (TrySelected(selection, k, count, out var index)) points[index].Normal = SplineMath.OrthonormalUp(LocalForward(spline, index, worldToLocal, out _), direction);
            }
        }

        public static void MakeNormalsPerpendicular(Span<ControlPoint> points, ReadOnlySpan<int> selection, NativeSpline spline)
        {
            if (!Matches(points, spline)) return;
            var worldToLocal = math.inverse(spline.LocalToWorld);
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                ref var point = ref points[index];
                point.Normal = SplineMath.OrthonormalUp(LocalForward(spline, index, worldToLocal, out _), point.Normal);
            }
        }

        public static void RotateNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection, float degrees, NativeSpline spline)
        {
            if (!Matches(points, spline)) return;
            var worldToLocal = math.inverse(spline.LocalToWorld);
            var angle = math.radians(degrees);
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                ref var point = ref points[index];
                point.Normal = math.mul(quaternion.AxisAngle(LocalForward(spline, index, worldToLocal, out _), angle), point.Normal);
            }
        }

        public static void CalculateNormals(Span<ControlPoint> points, ReadOnlySpan<int> selection, NativeSpline spline)
        {
            if (!Matches(points, spline)) return;
            var worldToLocal = math.inverse(spline.LocalToWorld);
            var count = points.Length;
            var selected = SelectionCount(selection, count);
            var seeded = false;
            var previousPosition = float3.zero;
            var previousForward = float3.zero;
            var normal = float3.zero;
            for (var k = 0; k < selected; k++)
            {
                if (!TrySelected(selection, k, count, out var index)) continue;
                var forward = LocalForward(spline, index, worldToLocal, out var position);
                ref var point = ref points[index];
                normal = seeded ? Transported(normal, previousPosition, previousForward, position, forward) : point.Normal;
                normal = SplineMath.OrthonormalUp(forward, normal);
                point.Normal = normal;
                previousPosition = position;
                previousForward = forward;
                seeded = true;
            }
        }

        static float3 Transported(float3 normal, float3 fromPosition, float3 fromForward, float3 toPosition, float3 toForward)
        {
            var chord = toPosition - fromPosition;
            var chordSq = math.dot(chord, chord);
            var reflectedNormal = normal;
            var reflectedForward = fromForward;
            if (chordSq > SplineMath.DirectionEpsilonSq)
            {
                reflectedNormal -= 2f / chordSq * math.dot(chord, normal) * chord;
                reflectedForward -= 2f / chordSq * math.dot(chord, fromForward) * chord;
            }
            var correction = toForward - reflectedForward;
            var correctionSq = math.dot(correction, correction);
            if (correctionSq <= SplineMath.DirectionEpsilonSq) return reflectedNormal;
            return reflectedNormal - 2f / correctionSq * math.dot(correction, reflectedNormal) * correction;
        }

        static bool Matches(ReadOnlySpan<ControlPoint> points, NativeSpline spline)
        {
            return spline.IsCreated && spline.PointCount == points.Length && spline.SegmentCount > 0;
        }

        static float3 LocalForward(NativeSpline spline, int index, in float4x4 worldToLocal, out float3 position)
        {
            var sample = spline.EvaluateAtPoint(index);
            position = math.transform(worldToLocal, sample.Position);
            return SplineMath.UnitOr(math.rotate(worldToLocal, sample.Forward), new float3(0f, 0f, 1f));
        }
    }
}
