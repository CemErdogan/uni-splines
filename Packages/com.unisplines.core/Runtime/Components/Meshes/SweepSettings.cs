using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct SweepSettings
    {
        public float Size;
        public float4 Color;
        public float3 Offset;
        public float Rotation;
        public UVMode UVMode;
        public double ClipFrom;
        public double ClipSpan;
        public float OriginDistance;
        [MarshalAs(UnmanagedType.U1)] public bool DuplicateCorners;
        [MarshalAs(UnmanagedType.U1)] public bool MiterCorners;
        [MarshalAs(UnmanagedType.U1)] public bool MiterBends;
        [MarshalAs(UnmanagedType.U1)] public bool ClampToCurvature;
        public MeshScaleKey* ScaleKeys;
        public int ScaleKeyCount;
        public float ScaleBlend;
    }
}
