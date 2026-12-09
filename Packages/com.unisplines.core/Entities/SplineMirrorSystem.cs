using Unity.Entities;
using Unity.Transforms;

namespace UniSplines
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(TransformSystemGroup))]
    public partial struct SplineMirrorSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SplineContainerLink>();
        }

        public void OnUpdate(ref SystemState state)
        {
            foreach (var (link, spline) in SystemAPI.Query<RefRO<SplineContainerLink>, RefRW<SplineRef>>())
            {
                var container = link.ValueRO.Container.Value;
                spline.ValueRW.Spline = container != null && container.isActiveAndEnabled ? container.Native : default;
            }
        }
    }
}
