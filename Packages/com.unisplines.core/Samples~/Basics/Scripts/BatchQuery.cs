using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    public class BatchQuery : SplineConsumer
    {
        [SerializeField] int _count = 4096;

        NativeArray<double> _percents;
        NativeArray<float3> _positions;

        public int Count
        {
            get => _count;
            set
            {
                value = math.max(value, 2);
                if (_count == value) return;
                _count = value;
                Rebuild();
            }
        }

        public NativeArray<double>.ReadOnly Percents => _percents.AsReadOnly();

        public NativeArray<float3>.ReadOnly Positions => _positions.AsReadOnly();

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        protected override void OnEnable()
        {
            base.OnEnable();
            Rebuild();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            Release();
        }

        protected override void OnValidate()
        {
            _count = math.max(_count, 2);
            base.OnValidate();
        }

        protected override void Build()
        {
            if (_percents.IsCreated && _percents.Length == _count) return;
            Release();
            _percents = new NativeArray<double>(_count, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _positions = new NativeArray<float3>(_count, Allocator.Persistent);
            for (var i = 0; i < _count; i++) _percents[i] = (double)i / (_count - 1);
        }

        protected override void Run()
        {
            var spline = Spline;
            if (spline == null || !_positions.IsCreated) return;
            spline.EvaluatePositions(_percents, _positions);
        }

        void OnDrawGizmos()
        {
            if (!_positions.IsCreated) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLineStrip(_positions.Reinterpret<Vector3>().AsReadOnlySpan(), false);
        }

        void Release()
        {
            if (_percents.IsCreated) _percents.Dispose();
            if (_positions.IsCreated) _positions.Dispose();
        }
    }
}
