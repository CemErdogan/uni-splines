using System;
using Unity.Collections;
using Unity.Mathematics;

namespace UniSplines
{
    public static partial class SplineOps
    {
        public static void MirrorAcrossPlane(ReadOnlySpan<ControlPoint> points, bool closed, Axis axis, float3 center, bool flip, float weldDistance, NativeList<ControlPoint> output)
        {
            output.Clear();
            var count = points.Length;
            if (count == 0) return;
            var a = (int)axis;
            var plane = center[a];
            var side = flip ? -1f : 1f;
            weldDistance = math.max(weldDistance, 0f);
            var start = 0;
            if (closed)
            {
                for (var i = 0; i < count; i++)
                {
                    if (!IsKept(points[i], a, plane, side, weldDistance) || IsKept(points[SplineMath.Wrap(i - 1, count)], a, plane, side, weldDistance)) continue;
                    start = i;
                    break;
                }
            }
            var joinAtStart = !closed && JoinsAtStart(points, a, plane, side, weldDistance);
            for (var k = 0; k < count; k++)
            {
                var point = joinAtStart ? Reversed(points[count - 1 - k]) : points[SplineMath.Wrap(start + k, count)];
                if (IsKept(point, a, plane, side, weldDistance)) output.Add(point);
            }
            var kept = output.Length;
            if (kept == 0) return;
            var last = kept - 1;
            var mirroredFrom = last;
            if (OnPlane(output[last], a, plane, weldDistance))
            {
                ref var joint = ref output.ElementAt(last);
                joint.Position[a] = plane;
                joint.TangentOut = ReflectedVector(joint.TangentIn, a);
                joint.Mode = TangentMode.Broken;
                mirroredFrom = last - 1;
            }
            var mirroredTo = 0;
            if (closed && last > 0 && OnPlane(output[0], a, plane, weldDistance))
            {
                ref var joint = ref output.ElementAt(0);
                joint.Position[a] = plane;
                joint.TangentIn = ReflectedVector(joint.TangentOut, a);
                joint.Mode = TangentMode.Broken;
                mirroredTo = 1;
            }
            for (var i = mirroredFrom; i >= mirroredTo; i--) output.Add(Reversed(Reflected(output[i], a, plane)));
            if (joinAtStart) Reverse(output.AsArray().AsSpan());
        }

        static bool JoinsAtStart(ReadOnlySpan<ControlPoint> points, int axis, float plane, float side, float weldDistance)
        {
            var count = points.Length;
            var first = -1;
            var last = -1;
            for (var i = 0; i < count; i++)
            {
                if (!IsKept(points[i], axis, plane, side, weldDistance)) continue;
                if (first < 0) first = i;
                last = i;
            }
            if (first < 0) return false;
            var droppedBefore = first > 0;
            var droppedAfter = last < count - 1;
            if (droppedBefore != droppedAfter) return droppedBefore;
            return math.abs(points[first].Position[axis] - plane) < math.abs(points[last].Position[axis] - plane);
        }

        static bool IsKept(in ControlPoint point, int axis, float plane, float side, float weldDistance)
        {
            return (point.Position[axis] - plane) * side >= -weldDistance;
        }

        static bool OnPlane(in ControlPoint point, int axis, float plane, float weldDistance)
        {
            return math.abs(point.Position[axis] - plane) <= weldDistance;
        }

        static float3 ReflectedVector(float3 vector, int axis)
        {
            vector[axis] = -vector[axis];
            return vector;
        }
    }
}
