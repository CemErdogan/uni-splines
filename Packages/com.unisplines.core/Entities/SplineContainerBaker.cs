using Unity.Collections;
using Unity.Entities;

namespace UniSplines
{
    public sealed class SplineContainerBaker : Baker<SplineContainer>
    {
        public override void Bake(SplineContainer authoring)
        {
            var entity = GetEntity(authoring.Space == SplineSpace.Local ? TransformUsageFlags.Dynamic : TransformUsageFlags.None);
            var blob = SplineBlob.Create(authoring, Allocator.Persistent);
            AddBlobAsset(ref blob, out _);
            AddComponent(entity, new BakedSpline { Blob = blob });
        }
    }
}
