using Unity.Entities;

namespace UniSplines
{
    public struct BakedSpline : IComponentData
    {
        public BlobAssetReference<SplineBlob> Blob;
    }
}
