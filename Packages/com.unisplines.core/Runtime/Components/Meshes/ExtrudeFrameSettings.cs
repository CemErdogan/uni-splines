using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct ExtrudeFrameSettings
    {
        public float4 Color;
        public float3 Offset;
        public float Size;
        public float Rotation;
        public MeshScaleKey* ScaleKeys;
        public int ScaleKeyCount;
        public float ScaleBlend;
    }
}
