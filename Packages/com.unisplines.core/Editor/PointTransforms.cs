using System;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public enum HandleOrientation
    {
        World,
        Transform,
        Spline
    }

    public static class PointTransforms
    {
        public static quaternion Orientation(HandleOrientation orientation, quaternion transformRotation, float3 splineForward, float3 splineUp)
        {
            switch (orientation)
            {
                case HandleOrientation.Transform:
                    return transformRotation;
                case HandleOrientation.Spline:
                    if (math.lengthsq(splineForward) < 1e-12f) return quaternion.identity;
                    return quaternion.LookRotationSafe(splineForward, splineUp);
                default:
                    return quaternion.identity;
            }
        }

        public static void Translate(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 delta)
        {
            for (var k = 0; k < selection.Length; k++)
            {
                var index = selection[k];
                if ((uint)index < (uint)points.Length) points[index].Position += delta;
            }
        }

        public static void Rotate(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 pivot, quaternion rotation, bool tangents, bool normals)
        {
            for (var k = 0; k < selection.Length; k++)
            {
                var index = selection[k];
                if ((uint)index >= (uint)points.Length) continue;
                ref var point = ref points[index];
                point.Position = pivot + math.mul(rotation, point.Position - pivot);
                if (tangents)
                {
                    point.TangentIn = math.mul(rotation, point.TangentIn);
                    point.TangentOut = math.mul(rotation, point.TangentOut);
                }
                if (normals) point.Normal = math.mul(rotation, point.Normal);
            }
        }

        public static void Scale(Span<ControlPoint> points, ReadOnlySpan<int> selection, float3 pivot, quaternion frame, float3 scale, bool tangents, bool sizes)
        {
            var inverse = math.inverse(frame);
            var sizeScale = (scale.x + scale.y + scale.z) / 3f;
            for (var k = 0; k < selection.Length; k++)
            {
                var index = selection[k];
                if ((uint)index >= (uint)points.Length) continue;
                ref var point = ref points[index];
                point.Position = pivot + Scaled(point.Position - pivot, frame, inverse, scale);
                if (tangents)
                {
                    point.TangentIn = Scaled(point.TangentIn, frame, inverse, scale);
                    point.TangentOut = Scaled(point.TangentOut, frame, inverse, scale);
                }
                if (sizes) point.Size *= sizeScale;
            }
        }

        static float3 Scaled(float3 vector, quaternion frame, quaternion inverse, float3 scale)
        {
            return math.mul(frame, math.mul(inverse, vector) * scale);
        }
    }
}
