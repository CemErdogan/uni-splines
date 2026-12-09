using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Basics
{
    public class ParallelQuery : SplineConsumer
    {
        const int BatchSize = 64;
        const int MaxInstancesPerDraw = 1023;

        [SerializeField] int _count = 4096;
        [SerializeField] float _cyclesPerSecond = 0.05f;
        [SerializeField] float _scale = 0.2f;
        [SerializeField] Mesh _mesh;
        [SerializeField] Material _material;

        NativeArray<Matrix4x4> _matrices;
        double _phase;

        public int Count
        {
            get => _count;
            set
            {
                value = math.max(value, 1);
                if (_count == value) return;
                _count = value;
                Rebuild();
            }
        }

        public Mesh Mesh
        {
            get => _mesh;
            set => _mesh = value;
        }

        public Material Material
        {
            get => _material;
            set => _material = value;
        }

        public double Phase => _phase;

        public float Scale => _scale;

        public NativeArray<Matrix4x4>.ReadOnly Matrices => _matrices.AsReadOnly();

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
            if (_matrices.IsCreated) _matrices.Dispose();
        }

        protected override void OnValidate()
        {
            _count = math.max(_count, 1);
            base.OnValidate();
        }

        protected override void Build()
        {
            if (_matrices.IsCreated && _matrices.Length == _count) return;
            if (_matrices.IsCreated) _matrices.Dispose();
            _matrices = new NativeArray<Matrix4x4>(_count, Allocator.Persistent);
        }

        protected override void Run()
        {
            if (Spline == null || !_matrices.IsCreated) return;
            var native = Spline.Native;
            if (!native.IsCreated) return;
            _phase = math.frac(_phase + _cyclesPerSecond * Time.deltaTime);
            new PlaceInstancesJob
            {
                Spline = native,
                Phase = _phase,
                Scale = _scale,
                Matrices = _matrices
            }.Schedule(_matrices.Length, BatchSize).Complete();
            Draw();
        }

        void Draw()
        {
            if (_mesh == null || _material == null || !_material.enableInstancing) return;
            var parameters = new RenderParams(_material);
            for (var start = 0; start < _matrices.Length; start += MaxInstancesPerDraw)
            {
                Graphics.RenderMeshInstanced(parameters, _mesh, 0, _matrices, math.min(MaxInstancesPerDraw, _matrices.Length - start), start);
            }
        }
    }
}
