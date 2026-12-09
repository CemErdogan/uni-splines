using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public static partial class SplineOps
    {
        public enum Endpoint
        {
            Start,
            End
        }

        const float ZeroTangentLengthSq = 1e-12f;
        const float MirroredToleranceSq = 1e-10f;
        const float OppositeCosine = -0.99999f;

        public static void Reverse(Span<ControlPoint> points)
        {
            var last = points.Length - 1;
            for (var i = 0; i < points.Length / 2; i++)
            {
                var swap = points[i];
                points[i] = points[last - i];
                points[last - i] = swap;
            }
            for (var i = 0; i < points.Length; i++) points[i] = Reversed(points[i]);
        }

        public static void Break(ReadOnlySpan<ControlPoint> points, int index, NativeList<ControlPoint> output)
        {
            output.Clear();
            var count = points.Length;
            if (count == 0) return;
            var start = SplineMath.Wrap(index, count);
            for (var k = 0; k <= count; k++) output.Add(points[SplineMath.Wrap(start + k, count)]);
        }

        public static bool WeldClosingPoint(NativeList<ControlPoint> points, float weldDistance)
        {
            var count = points.Length;
            if (count < 3) return false;
            var last = points[count - 1];
            ref var first = ref points.ElementAt(0);
            if (math.distancesq(first.Position, last.Position) > weldDistance * weldDistance) return false;
            first.TangentIn = last.TangentIn;
            first.Mode = Relax(first.Mode, first.TangentIn, first.TangentOut);
            points.Resize(count - 1, NativeArrayOptions.UninitializedMemory);
            return true;
        }

        public static void Merge(ReadOnlySpan<ControlPoint> first, Endpoint firstEnd, ReadOnlySpan<ControlPoint> second, Endpoint secondEnd, bool weld, NativeList<ControlPoint> output)
        {
            output.Clear();
            if (firstEnd == Endpoint.End)
            {
                Append(output, first, false, false);
                Append(output, second, secondEnd == Endpoint.End, weld);
                return;
            }
            Append(output, second, secondEnd == Endpoint.Start, false);
            Append(output, first, false, weld);
        }

        static void Append(NativeList<ControlPoint> output, ReadOnlySpan<ControlPoint> points, bool reversed, bool weldFirst)
        {
            var count = points.Length;
            for (var k = 0; k < count; k++)
            {
                var point = reversed ? Reversed(points[count - 1 - k]) : points[k];
                if (k == 0 && weldFirst && output.Length > 0)
                {
                    ref var joint = ref output.ElementAt(output.Length - 1);
                    joint = Welded(joint, point);
                    continue;
                }
                output.Add(point);
            }
        }

        static ControlPoint Welded(in ControlPoint incoming, in ControlPoint outgoing)
        {
            return new ControlPoint
            {
                Position = (incoming.Position + outgoing.Position) * 0.5f,
                TangentIn = incoming.TangentIn,
                TangentOut = outgoing.TangentOut,
                Normal = SplineMath.UnitOr(incoming.Normal + outgoing.Normal, incoming.Normal),
                Size = (incoming.Size + outgoing.Size) * 0.5f,
                Color = Color.LerpUnclamped(incoming.Color, outgoing.Color, 0.5f),
                Mode = TangentMode.Broken
            };
        }

        static ControlPoint Reversed(in ControlPoint point)
        {
            var reversed = point;
            reversed.TangentIn = point.TangentOut;
            reversed.TangentOut = point.TangentIn;
            return reversed;
        }

        internal static TangentMode Relax(TangentMode mode, float3 tangentIn, float3 tangentOut)
        {
            if (mode == TangentMode.Broken) return mode;
            var scaleSq = math.max(math.lengthsq(tangentIn), math.lengthsq(tangentOut));
            if (scaleSq < ZeroTangentLengthSq) return mode;
            if (mode == TangentMode.Mirrored && math.lengthsq(tangentIn + tangentOut) <= MirroredToleranceSq * scaleSq) return mode;
            return Opposite(tangentIn, tangentOut) ? TangentMode.Free : TangentMode.Broken;
        }

        static bool Opposite(float3 a, float3 b)
        {
            var aSq = math.lengthsq(a);
            var bSq = math.lengthsq(b);
            if (aSq < ZeroTangentLengthSq || bSq < ZeroTangentLengthSq) return true;
            return math.dot(a, b) * math.rsqrt(aSq) * math.rsqrt(bSq) <= OppositeCosine;
        }

        static int SelectionCount(ReadOnlySpan<int> selection, int pointCount)
        {
            return selection.IsEmpty ? pointCount : selection.Length;
        }

        static bool TrySelected(ReadOnlySpan<int> selection, int k, int pointCount, out int index)
        {
            index = selection.IsEmpty ? k : selection[k];
            return (uint)index < (uint)pointCount;
        }
    }
}
