using Unity.Mathematics;

namespace UniSplines
{
    struct BendPose
    {
        public float3 Position;
        public quaternion Rotation;
        public float SizeWeight;
        public int ApplyRotation;
        public float Scale;
    }
}
