using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public struct ControlPoint : IEquatable<ControlPoint>
    {
        const float MinTangentLengthSq = 1e-12f;

        public float3 Position;
        public float3 TangentIn;
        public float3 TangentOut;
        public float3 Normal;
        public float Size;
        public Color Color;
        public TangentMode Mode;

        public ControlPoint(float3 position)
        {
            Position = position;
            TangentIn = float3.zero;
            TangentOut = float3.zero;
            Normal = new float3(0f, 1f, 0f);
            Size = 1f;
            Color = Color.white;
            Mode = TangentMode.Mirrored;
        }

        public void SetTangentIn(float3 tangent)
        {
            TangentIn = tangent;
            TangentOut = Opposite(tangent, TangentOut, Mode);
        }

        public void SetTangentOut(float3 tangent)
        {
            TangentOut = tangent;
            TangentIn = Opposite(tangent, TangentIn, Mode);
        }

        static float3 Opposite(float3 changed, float3 current, TangentMode mode)
        {
            switch (mode)
            {
                case TangentMode.Mirrored:
                    return -changed;
                case TangentMode.Free:
                    var changedLengthSq = math.lengthsq(changed);
                    if (changedLengthSq < MinTangentLengthSq) return current;
                    return -changed * (math.length(current) * math.rsqrt(changedLengthSq));
                default:
                    return current;
            }
        }

        public static ControlPoint Lerp(in ControlPoint a, in ControlPoint b, float t)
        {
            return new ControlPoint
            {
                Position = math.lerp(a.Position, b.Position, t),
                TangentIn = math.lerp(a.TangentIn, b.TangentIn, t),
                TangentOut = math.lerp(a.TangentOut, b.TangentOut, t),
                Normal = math.lerp(a.Normal, b.Normal, t),
                Size = math.lerp(a.Size, b.Size, t),
                Color = Color.LerpUnclamped(a.Color, b.Color, t),
                Mode = t < 0.5f ? a.Mode : b.Mode
            };
        }

        public bool Equals(ControlPoint other)
        {
            return math.all(Position == other.Position)
                && math.all(TangentIn == other.TangentIn)
                && math.all(TangentOut == other.TangentOut)
                && math.all(Normal == other.Normal)
                && Size == other.Size
                && Color.r == other.Color.r
                && Color.g == other.Color.g
                && Color.b == other.Color.b
                && Color.a == other.Color.a
                && Mode == other.Mode;
        }

        public override bool Equals(object obj)
        {
            return obj is ControlPoint other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)math.hash(Position) ^ (int)math.hash(TangentOut) ^ Size.GetHashCode();
        }
    }
}
