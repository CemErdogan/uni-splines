using Unity.Mathematics;

namespace UniSplines
{
    struct MeshResult
    {
        public float3 Min;
        public float3 Max;
        public int VertexCount;
        public int IndexCount;
        public int Uses16BitIndices;
    }
}
