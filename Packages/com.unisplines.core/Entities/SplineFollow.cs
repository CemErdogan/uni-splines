using Unity.Entities;
using Unity.Mathematics;

namespace UniSplines
{
    public struct SplineFollow : IComponentData
    {
        public Entity Spline;
        public float Speed;
        public float Duration;
        public FollowWrap Wrap;
        public int Direction;
        public double Distance;
        public double ClipFrom;
        public double ClipTo;
        public float2 Offset;
        public double ClipLength;
        public uint Version;

        public static SplineFollow Create(Entity spline, float speed, FollowWrap wrap = FollowWrap.Default)
        {
            return new SplineFollow { Spline = spline, Speed = speed, Wrap = wrap, Direction = 1, ClipTo = 1.0 };
        }
    }
}
