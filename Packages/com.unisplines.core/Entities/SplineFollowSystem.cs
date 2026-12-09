using Unity.Burst;
using Unity.Entities;
using Unity.Transforms;

namespace UniSplines
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(TransformSystemGroup))]
    [UpdateAfter(typeof(SplineMirrorSystem))]
    [UpdateAfter(typeof(BakedSplineSystem))]
    [BurstCompile]
    public partial struct SplineFollowSystem : ISystem
    {
        ComponentLookup<SplineRef> _splines;
        EntityQuery _hybrid;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _splines = state.GetComponentLookup<SplineRef>(true);
            _hybrid = SystemAPI.QueryBuilder().WithAll<SplineContainerLink>().Build();
            state.RequireForUpdate<SplineFollow>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            _splines.Update(ref state);
            state.Dependency = new SplineFollowJob { Splines = _splines, DeltaTime = SystemAPI.Time.DeltaTime }.ScheduleParallel(state.Dependency);
            if (!_hybrid.IsEmptyIgnoreFilter) state.Dependency.Complete();
        }
    }
}
