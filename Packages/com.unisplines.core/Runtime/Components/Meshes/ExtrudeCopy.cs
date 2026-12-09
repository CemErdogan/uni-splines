using Unity.Mathematics;

namespace UniSplines
{
    struct ExtrudeCopy
    {
        public quaternion Rotation;
        public float3 Offset;
        public float3 Scale;
        public float3 CustomNormal;
        public int Source;
        public int VertexStart;
        public int MaterialId;
        public float SlotStart;
        public float SlotLength;
        public float ChannelStart;
        public float ChannelLength;
        public ExtrudeType Type;
        public ExtrudeUVMode UVMode;
        public byte UseCustomNormal;
        public byte First;
        public byte Last;
    }
}
