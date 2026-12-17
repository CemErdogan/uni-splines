using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Surface")]
    public sealed unsafe class SplineSurface : SplineMeshGenerator
    {
        const float ClosureDistanceSq = 1e-10f;

        [SerializeField] float _expand;
        [SerializeField] float _extrude;
        [SerializeField] SplineContainer _extrudePath;
        [SerializeField] float2 _sideUVScale = new float2(1f, 1f);
        [SerializeField] float2 _sideUVOffset;

        NativeList<CurveSample> _path;
        NativeArray<double2> _points;
        NativeArray<int> _previous;
        NativeArray<int> _next;
        NativeArray<byte> _reflex;
        NativeArray<int> _triangles;
        NativeArray<float3> _positions;
        NativeArray<float3> _edgeNormals;
        NativeArray<float> _distances;
        NativeArray<SurfaceRing> _rings;
        uint _pathVersion;
        int _count;
        int _ringCount;

        public float Expand
        {
            get => _expand;
            set => SetValue(ref _expand, value);
        }

        public float Extrude
        {
            get => _extrude;
            set => SetValue(ref _extrude, value);
        }

        public SplineContainer ExtrudePath
        {
            get => _extrudePath;
            set
            {
                if (ReferenceEquals(_extrudePath, value)) return;
                _extrudePath = value;
                Rebuild();
            }
        }

        public float2 SideUVScale
        {
            get => _sideUVScale;
            set
            {
                if (math.all(_sideUVScale == value)) return;
                _sideUVScale = value;
                Rebuild();
            }
        }

        public float2 SideUVOffset
        {
            get => _sideUVOffset;
            set
            {
                if (math.all(_sideUVOffset == value)) return;
                _sideUVOffset = value;
                Rebuild();
            }
        }

        uint PathVersion => _extrudePath != null ? _extrudePath.CurrentVersion : 0u;

        internal override bool InputsChanged => PathVersion != _pathVersion;

        internal override void SyncInputs()
        {
            _pathVersion = PathVersion;
        }

        protected override void OnEnable()
        {
            _path = new NativeList<CurveSample>(0, Allocator.Persistent);
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_path.IsCreated) _path.Dispose();
            DisposeScratch();
        }

        void DisposeScratch()
        {
            if (_points.IsCreated) _points.Dispose();
            if (_previous.IsCreated) _previous.Dispose();
            if (_next.IsCreated) _next.Dispose();
            if (_reflex.IsCreated) _reflex.Dispose();
            if (_triangles.IsCreated) _triangles.Dispose();
            if (_positions.IsCreated) _positions.Dispose();
            if (_edgeNormals.IsCreated) _edgeNormals.Dispose();
            if (_distances.IsCreated) _distances.Dispose();
            if (_rings.IsCreated) _rings.Dispose();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            var count = samples.Length;
            if (count > 2 && math.distancesq(samples[0].Position, samples[count - 1].Position) <= ClosureDistanceSq) count--;
            _count = count;
            _path.Clear();
            var native = _extrudePath != null ? _extrudePath.Native : default;
            if (native.IsCreated && native.SampleCount >= 2)
            {
                fixed (BakedSample* baked = native.BakedSamples)
                fixed (float3* ups = native.SampleUps)
                fixed (float4* colors = native.SampleColors)
                fixed (double* parameters = native.SampleParameters)
                {
                    UserSampleBuilder.Build(baked, ups, colors, parameters, native.SampleCount, ClipRange.Full, _path.GetUnsafeList(), default);
                }
            }
            _ringCount = _path.Length >= 2 ? _path.Length : _extrude != 0f ? 2 : 0;
            if (count < 3) return default;
            EnsureScratch(count, math.max(_ringCount, 2));
            var walls = _ringCount >= 2;
            var capIndices = (count - 2) * 3;
            return new MeshCounts
            {
                Vertices = walls ? 2 * count + 2 * count * _ringCount : count,
                Indices = walls ? 2 * capIndices + count * (_ringCount - 1) * 6 : capIndices,
                DynamicIndexCount = true
            };
        }

        void EnsureScratch(int count, int rings)
        {
            if (!_points.IsCreated || _points.Length < count)
            {
                DisposeScratch();
                var capacity = math.max(count, 16);
                _points = new NativeArray<double2>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _previous = new NativeArray<int>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _next = new NativeArray<int>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _reflex = new NativeArray<byte>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _triangles = new NativeArray<int>(capacity * 3, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _positions = new NativeArray<float3>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _edgeNormals = new NativeArray<float3>(capacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                _distances = new NativeArray<float>(capacity + 1, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
            if (!_rings.IsCreated || _rings.Length < rings)
            {
                if (_rings.IsCreated) _rings.Dispose();
                _rings = new NativeArray<SurfaceRing>(math.max(rings, 2) * 2, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
        }

        internal override JobHandle Generate(in MeshTarget target, bool parallel)
        {
            CreateJob(target).Run();
            return default;
        }

        internal SurfaceMeshJob CreateJob(in MeshTarget target)
        {
            var color = Color;
            var spline = Spline;
            return new SurfaceMeshJob
            {
                Outline = (CurveSample*)Samples.GetUnsafeReadOnlyPtr(),
                Path = _path.Length >= 2 ? _path.GetUnsafePtr() : null,
                Points = (double2*)_points.GetUnsafePtr(),
                Previous = (int*)_previous.GetUnsafePtr(),
                Next = (int*)_next.GetUnsafePtr(),
                Reflex = (byte*)_reflex.GetUnsafePtr(),
                Triangles = (int*)_triangles.GetUnsafePtr(),
                Positions = (float3*)_positions.GetUnsafePtr(),
                EdgeNormals = (float3*)_edgeNormals.GetUnsafePtr(),
                Distances = (float*)_distances.GetUnsafePtr(),
                Rings = (SurfaceRing*)_rings.GetUnsafePtr(),
                Target = target,
                SideUv = new UVTransform(_sideUVScale, _sideUVOffset, 0f),
                Color = new float4(color.r, color.g, color.b, color.a),
                FixedNormal = spline != null && spline.Is2D && SampleCount > 0 ? Samples[0].Up : float3.zero,
                UseFixedNormal = spline != null && spline.Is2D,
                Count = _count,
                PathCount = _path.Length,
                RingCount = _ringCount,
                Expand = _expand,
                Extrude = _extrude
            };
        }
    }
}
