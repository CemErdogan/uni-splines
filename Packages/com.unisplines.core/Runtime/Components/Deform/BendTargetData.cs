using Unity.Mathematics;

namespace UniSplines
{
    struct BendTargetData
    {
        public float4x4 RestToAxis;
        public float3x3 RestNormal;
        public float4x4 WorldToLocal;
        public float3x3 LocalNormal;
        public float Sign;
        public float SizeWeight;
        public int Start;
        public int Count;
    }
}
