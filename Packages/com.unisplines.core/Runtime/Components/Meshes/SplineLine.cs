using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Line")]
    public sealed class SplineLine : SplineMeshGenerator
    {
        public const string ShaderName = "UniSplines/Line";
        public const string OpaqueShaderName = "UniSplines/Line Opaque";
        public const string ShaderResource = "UniSplines/SplineLine";
        internal const string OpaqueShaderResource = "UniSplines/SplineLineOpaque";
        const int MinSlices = 1;
        const int ParallelBatch = 32;

        static Material _defaultMaterial;

        [SerializeField] int _slices = 1;
        [SerializeField] bool _autoOrient = true;

        int _ringCount;

        public int Slices
        {
            get => _slices;
            set => SetValue(ref _slices, math.max(value, MinSlices));
        }

        public bool AutoOrient
        {
            get => _autoOrient;
            set => SetValue(ref _autoOrient, value);
        }

        public static Material DefaultMaterial
        {
            get
            {
                if (_defaultMaterial != null) return _defaultMaterial;
                var shader = Resources.Load<Shader>(ShaderResource);
                if (shader == null) shader = Shader.Find(ShaderName);
                if (shader == null) return null;
                _defaultMaterial = new Material(shader) { name = "Spline Line", hideFlags = HideFlags.DontSave };
                return _defaultMaterial;
            }
        }

        internal override bool AppliesSurfaceOptions => false;

        internal override bool InflatesBounds => true;

        protected override void OnEnable()
        {
            if (TryGetComponent(out MeshRenderer meshRenderer) && meshRenderer.sharedMaterial == null) meshRenderer.sharedMaterial = DefaultMaterial;
            base.OnEnable();
        }

        protected override void OnValidate()
        {
            _slices = math.max(_slices, MinSlices);
            base.OnValidate();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            _ringCount = BuildRings(samples, false, false, false, false, out var stripCount);
            return new MeshCounts
            {
                Vertices = _ringCount * (_slices + 1),
                Indices = stripCount * _slices * 6
            };
        }

        internal override unsafe JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var job = new LineMeshJob
            {
                Rings = RingPointer,
                Target = target,
                RingCount = _ringCount,
                Slices = _slices,
                AutoOrient = _autoOrient
            };
            if (!parallel)
            {
                job.Run();
                return default;
            }
            return job.ScheduleParallel(_ringCount, ParallelBatch, default);
        }
    }
}
