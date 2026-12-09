using Unity.Entities;

namespace UniSplines
{
    public struct SplineContainerLink : IComponentData
    {
        public UnityObjectRef<SplineContainer> Container;

        public static Entity CreateEntity(EntityManager entityManager, SplineContainer container)
        {
            var entity = entityManager.CreateEntity(typeof(SplineContainerLink), typeof(SplineRef));
            entityManager.SetComponentData(entity, new SplineContainerLink { Container = container });
            return entity;
        }
    }
}
