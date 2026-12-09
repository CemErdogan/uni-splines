using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum PrimitiveKind
    {
        Line,
        Ellipse,
        Rectangle,
        RoundedRectangle,
        Capsule,
        Polygon,
        Star,
        Spiral
    }

    [Serializable]
    public sealed class PrimitiveSettings
    {
        public PrimitiveKind Kind = PrimitiveKind.Ellipse;
        public float Length = 4f;
        public int Segments = 4;
        public bool Centered = true;
        public Vector2 Radius = new Vector2(2f, 2f);
        public Vector2 Size = new Vector2(4f, 2f);
        public Vector2 CornerRadius = new Vector2(0.5f, 0.5f);
        public float Height = 4f;
        public int Sides = 5;
        public float Depth = 0.5f;
        public float StartRadius = 1f;
        public float EndRadius = 2f;
        public float Stretch;
        public float Turns = 2f;
        public bool Clockwise;
        public float Curve = 1f;
        public Vector3 Rotation = new Vector3(90f, 0f, 0f);
        public Vector3 Offset;

        public SplinePrimitives.Shape Build(NativeList<ControlPoint> output)
        {
            var shape = BuildFlat(output);
            var points = output.AsArray().AsSpan();
            SplinePrimitives.Orient(points, quaternion.Euler(math.radians((float3)Rotation)));
            float3 offset = Offset;
            for (var i = 0; i < points.Length; i++) points[i].Position += offset;
            return shape;
        }

        SplinePrimitives.Shape BuildFlat(NativeList<ControlPoint> output)
        {
            switch (Kind)
            {
                case PrimitiveKind.Line:
                    return SplinePrimitives.Line(Length, Segments, Centered, output);
                case PrimitiveKind.Rectangle:
                    return SplinePrimitives.Rectangle(Size, output);
                case PrimitiveKind.RoundedRectangle:
                    return SplinePrimitives.RoundedRectangle(Size, CornerRadius, output);
                case PrimitiveKind.Capsule:
                    return SplinePrimitives.Capsule(Radius.x, Height, output);
                case PrimitiveKind.Polygon:
                    return SplinePrimitives.Polygon(Radius.x, Sides, output);
                case PrimitiveKind.Star:
                    return SplinePrimitives.Star(Radius.x, Depth, Sides, output);
                case PrimitiveKind.Spiral:
                    return SplinePrimitives.Spiral(StartRadius, EndRadius, Stretch, Turns, Clockwise, Curve, output);
                default:
                    return SplinePrimitives.Ellipse(Radius, output);
            }
        }

        public void Preview(SplineContainer container, ShapePreview preview)
        {
            var shape = Build(preview.Buffer);
            preview.Show(shape.Type, shape.Closed, SplineSpace.Local, container.transform.localToWorldMatrix);
        }
    }
}
