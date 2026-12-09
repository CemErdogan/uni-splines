using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace UniSplines
{
    [UpdateInGroup(typeof(SimulationSystemGroup))]
    [UpdateBefore(typeof(TransformSystemGroup))]
    public partial struct BakedSplineSystem : ISystem
    {
#if UNITY_EDITOR
        internal static int LiveCount;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCount()
        {
            LiveCount = 0;
        }
#endif

        EntityQuery _added;
        EntityQuery _removed;
        EntityQuery _owned;
        EntityQuery _changed;

        public void OnCreate(ref SystemState state)
        {
            _added = SystemAPI.QueryBuilder().WithAll<BakedSpline>().WithNone<BakedSplineCleanup>().Build();
            _removed = SystemAPI.QueryBuilder().WithAll<BakedSplineCleanup>().WithNone<BakedSpline>().WithOptions(EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab).Build();
            _owned = SystemAPI.QueryBuilder().WithAll<BakedSplineCleanup>().WithOptions(EntityQueryOptions.IncludeDisabledEntities | EntityQueryOptions.IncludePrefab).Build();
            _changed = SystemAPI.QueryBuilder().WithAll<BakedSpline, BakedSplineCleanup>().Build();
            _changed.SetChangedVersionFilter(ComponentType.ReadOnly<BakedSpline>());
        }

        public void OnUpdate(ref SystemState state)
        {
            if (_owned.IsEmptyIgnoreFilter && _added.IsEmptyIgnoreFilter) return;
            var entityManager = state.EntityManager;
            if (!_removed.IsEmptyIgnoreFilter) Release(entityManager);
            if (!_added.IsEmptyIgnoreFilter) Acquire(ref state, entityManager);
            if (!_changed.IsEmpty) Refresh(entityManager);
            foreach (var (spline, localToWorld, baked) in SystemAPI.Query<RefRO<SplineRef>, RefRO<LocalToWorld>, RefRO<BakedSpline>>())
            {
                var native = spline.ValueRO.Spline;
                if (!native.IsCreated || baked.ValueRO.Blob.Value.LocalSpace == 0) continue;
                var matrix = localToWorld.ValueRO.Value;
                var current = native.LocalToWorld;
                if (SplineMath.Same(matrix, current)) continue;
                entityManager.CompleteDependencyBeforeRW<SplineRef>();
                native.SetTransform(matrix);
                native.Rebuild();
            }
        }

        public void OnDestroy(ref SystemState state)
        {
            state.EntityManager.CompleteDependencyBeforeRW<SplineRef>();
            var cleanups = _owned.ToComponentDataArray<BakedSplineCleanup>(Allocator.Temp);
            for (var i = 0; i < cleanups.Length; i++)
            {
                var spline = cleanups[i].Spline;
                Dispose(ref spline);
            }
        }

        void Release(EntityManager entityManager)
        {
            entityManager.CompleteDependencyBeforeRW<SplineRef>();
            var entities = _removed.ToEntityArray(Allocator.Temp);
            var cleanups = _removed.ToComponentDataArray<BakedSplineCleanup>(Allocator.Temp);
            for (var i = 0; i < cleanups.Length; i++)
            {
                var spline = cleanups[i].Spline;
                Dispose(ref spline);
                if (entityManager.HasComponent<SplineRef>(entities[i])) entityManager.SetComponentData(entities[i], default(SplineRef));
            }
            entityManager.RemoveComponent<BakedSplineCleanup>(_removed);
        }

        void Acquire(ref SystemState state, EntityManager entityManager)
        {
            var entities = _added.ToEntityArray(Allocator.Temp);
            entityManager.AddComponent<SplineRef>(_added);
            entityManager.AddComponent<BakedSplineCleanup>(_added);
            for (var i = 0; i < entities.Length; i++)
            {
                var entity = entities[i];
                Build(entityManager, entity, entityManager.GetComponentData<BakedSpline>(entity).Blob);
            }
        }

        void Refresh(EntityManager entityManager)
        {
            var entities = _changed.ToEntityArray(Allocator.Temp);
            var baked = _changed.ToComponentDataArray<BakedSpline>(Allocator.Temp);
            var cleanups = _changed.ToComponentDataArray<BakedSplineCleanup>(Allocator.Temp);
            for (var i = 0; i < entities.Length; i++)
            {
                if (baked[i].Blob == cleanups[i].Blob) continue;
                entityManager.CompleteDependencyBeforeRW<SplineRef>();
                var spline = cleanups[i].Spline;
                Dispose(ref spline);
                entityManager.SetComponentData(entities[i], default(SplineRef));
                entityManager.SetComponentData(entities[i], new BakedSplineCleanup { Blob = baked[i].Blob });
                Build(entityManager, entities[i], baked[i].Blob);
            }
        }

        static void Build(EntityManager entityManager, Entity entity, BlobAssetReference<SplineBlob> blob)
        {
            if (!blob.IsCreated) return;
            ref var data = ref blob.Value;
            var matrix = entityManager.HasComponent<LocalToWorld>(entity) ? entityManager.GetComponentData<LocalToWorld>(entity).Value : data.LocalToWorld;
            var spline = data.CreateSpline(matrix, Allocator.Persistent);
#if UNITY_EDITOR
            LiveCount++;
#endif
            entityManager.SetComponentData(entity, new SplineRef { Spline = spline });
            entityManager.SetComponentData(entity, new BakedSplineCleanup { Spline = spline, Blob = blob });
        }

        static void Dispose(ref NativeSpline spline)
        {
            if (!spline.IsCreated) return;
            spline.Dispose();
            spline = default;
#if UNITY_EDITOR
            LiveCount--;
#endif
        }
    }
}
