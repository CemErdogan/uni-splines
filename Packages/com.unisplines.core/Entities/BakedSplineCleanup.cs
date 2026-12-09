using Unity.Entities;

namespace UniSplines
{
    public struct BakedSplineCleanup : ICleanupComponentData
    {
        public NativeSpline Spline;
        public BlobAssetReference<SplineBlob> Blob;
    }
}
