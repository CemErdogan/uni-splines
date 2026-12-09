using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    public struct CurveSample
    {
        public float3 Position;
        public float3 Forward;
        public float3 Up;
        public float Size;
        public Color Color;
        public double Percent;

        public float3 Right => math.cross(Up, Forward);

        public quaternion Rotation => quaternion.LookRotationSafe(Forward, Up);

        public static CurveSample Lerp(in CurveSample a, in CurveSample b, float t)
        {
            var forward = SplineMath.TryNormalize(math.lerp(a.Forward, b.Forward, t), out var blended) ? blended : a.Forward;
            return new CurveSample
            {
                Position = math.lerp(a.Position, b.Position, t),
                Forward = forward,
                Up = SplineMath.OrthonormalUp(forward, math.lerp(a.Up, b.Up, t)),
                Size = math.lerp(a.Size, b.Size, t),
                Color = new Color(math.lerp(a.Color.r, b.Color.r, t), math.lerp(a.Color.g, b.Color.g, t), math.lerp(a.Color.b, b.Color.b, t), math.lerp(a.Color.a, b.Color.a, t)),
                Percent = a.Percent + (b.Percent - a.Percent) * t
            };
        }
    }
}
