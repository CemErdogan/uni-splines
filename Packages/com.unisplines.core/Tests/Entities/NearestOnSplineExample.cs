using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace UniSplines.Tests
{
    public struct NearestOnSpline : IComponentData
    {
        public Entity Spline;
        public float LookAhead;
        public double Percent;
        public float3 Target;
    }

    [DisableAutoCreation]
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateAfter(typeof(SplineFollowSystem))]
    [BurstCompile]
    public partial struct NearestOnSplineSystem : ISystem
    {
        ComponentLookup<SplineRef> _splines;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _splines = state.GetComponentLookup<SplineRef>(true);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            _splines.Update(ref state);
            state.Dependency = new NearestOnSplineJob { Splines = _splines }.ScheduleParallel(state.Dependency);
        }
    }

    [BurstCompile]
    public partial struct NearestOnSplineJob : IJobEntity
    {
        [ReadOnly] public ComponentLookup<SplineRef> Splines;

        void Execute(ref NearestOnSpline nearest, in LocalTransform transform)
        {
            if (!Splines.TryGetComponent(nearest.Spline, out var spline) || !spline.IsCreated) return;
            var percent = spline.Project(transform.Position);
            nearest.Percent = percent;
            nearest.Target = spline.EvaluatePosition(spline.Travel(percent, nearest.LookAhead));
        }
    }
}
