using Unity.Mathematics;

namespace UniSplines
{
    public struct PlacementPose
    {
        public float3 Position;
        public quaternion Rotation;
        public float3 Scale;
        public bool Visible;

        public float4x4 Matrix => float4x4.TRS(Position, Rotation, Scale);
    }
}
