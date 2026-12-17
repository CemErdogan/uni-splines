using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Path Mesh")]
    public sealed unsafe class SplinePathMesh : SplineMeshGenerator
    {
        const int MinSlices = 1;
        const int ShapeResolution = 64;
        const int ParallelBatch = 32;

        [SerializeField] int _slices = 1;
        [SerializeField] bool _useShapeCurve;
        [SerializeField] AnimationCurve _shapeCurve = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0f));
        [SerializeField] float _shapeExposure = 1f;
        [SerializeField] bool _compensateCorners;

        NativeArray<float> _shape;
        int _ringCount;
        int _stripCount;

        public int Slices
        {
            get => _slices;
            set => SetValue(ref _slices, math.max(value, MinSlices));
        }

        public bool UseShapeCurve
        {
            get => _useShapeCurve;
            set => SetValue(ref _useShapeCurve, value);
        }

        public AnimationCurve ShapeCurve
        {
            get => _shapeCurve;
            set
            {
                if (ReferenceEquals(_shapeCurve, value)) return;
                _shapeCurve = value;
                BakeShape();
                Rebuild();
            }
        }

        public float ShapeExposure
        {
            get => _shapeExposure;
            set => SetValue(ref _shapeExposure, value);
        }

        public bool CompensateCorners
        {
            get => _compensateCorners;
            set => SetValue(ref _compensateCorners, value);
        }

        public void RefreshShapeCurve()
        {
            BakeShape();
            Rebuild();
        }

        protected override void OnEnable()
        {
            _shape = new NativeArray<float>(ShapeResolution, Allocator.Persistent);
            BakeShape();
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_shape.IsCreated) _shape.Dispose();
        }

        protected override void OnValidate()
        {
            _slices = math.max(_slices, MinSlices);
            BakeShape();
            base.OnValidate();
        }

        void BakeShape()
        {
            if (!_shape.IsCreated) return;
            if (_shapeCurve != null) CurveTable.Bake(_shapeCurve, _shape.AsSpan());
            else _shape.AsSpan().Clear();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            _ringCount = BuildRings(samples, true, _compensateCorners, _compensateCorners, false, out _stripCount);
            var columns = _slices + 1;
            return new MeshCounts
            {
                Vertices = _ringCount * columns,
                Indices = _stripCount * _slices * 6,
                LoopRowWidth = WeldsLoop(_ringCount) ? columns : 0
            };
        }

        internal override JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var job = CreateJob(target);
            if (!parallel)
            {
                job.Run();
                return default;
            }
            return job.ScheduleParallel(_ringCount, ParallelBatch, default);
        }

        internal PathMeshJob CreateJob(in MeshTarget target)
        {
            return new PathMeshJob
            {
                Rings = RingPointer,
                Shape = (float*)_shape.GetUnsafeReadOnlyPtr(),
                Target = target,
                RingCount = _ringCount,
                Slices = _slices,
                ShapeLength = _useShapeCurve ? _shape.Length : 0,
                ShapeExposure = _shapeExposure
            };
        }
    }
}
