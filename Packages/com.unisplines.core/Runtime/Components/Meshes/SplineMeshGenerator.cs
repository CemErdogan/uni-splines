using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public abstract unsafe partial class SplineMeshGenerator : SplineConsumer
    {
        const MeshUpdateFlags UploadFlags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontResetBoneBounds | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontRecalculateBounds;
        const int MinCapacity = 64;
        const float LoopDistanceSq = 1e-8f;
        const float LoopUpCosine = 0.999f;

        internal static readonly VertexAttributeDescriptor[] VertexLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
        };

        [SerializeField] float _size = 1f;
        [SerializeField] Color _color = Color.white;
        [SerializeField] float3 _offset;
        [SerializeField] float _rotation;
        [SerializeField] bool _doubleSided;
        [SerializeField] bool _flipFaces;
        [SerializeField] bool _calculateTangents = true;
        [SerializeField] NormalMethod _normalMethod = NormalMethod.SplineNormals;
        [SerializeField] UVMode _uvMode = UVMode.Clip;
        [SerializeField] float2 _uvScale = new float2(1f, 1f);
        [SerializeField] float2 _uvOffset;
        [SerializeField] float _uvRotation;
        [SerializeField] MeshScaleRegion _meshScaleModifier = new MeshScaleRegion();
        [SerializeField] MeshIndexFormat _indexFormat = MeshIndexFormat.Auto;
        [SerializeField] bool _multithreaded;

        Mesh _mesh;
        MeshFilter _filter;
        Transform _transform;
        float4x4 _builtWorldToLocal;
        Bounds _bounds;
        NativeArray<MeshVertex> _vertices;
        NativeArray<int> _indices;
        NativeArray<MeshResult> _result;
        NativeList<SweepRing> _rings;
        NativeList<MeshScaleKey> _scaleKeys;
        NativeList<int> _subMeshStarts;
        NativeList<int2> _subMeshes;
        bool _generated;
        int _vertexCount;
        int _indexCount;
        int _uploadedVertexCount = -1;
        int _uploadedIndexCount = -1;
        UnityEngine.Rendering.IndexFormat _uploadedFormat;

#if UNITY_EDITOR
        internal static int LiveBufferCount;
        internal int GenerateCount;
        internal long GenerateTicks;
        internal long UploadTicks;
        long _buildStarted;
#endif

        public float Size
        {
            get => _size;
            set => SetValue(ref _size, math.max(value, 0f));
        }

        public Color Color
        {
            get => _color;
            set
            {
                if (_color == value) return;
                _color = value;
                Rebuild();
            }
        }

        public float3 Offset
        {
            get => _offset;
            set
            {
                if (math.all(_offset == value)) return;
                _offset = value;
                Rebuild();
            }
        }

        public float Rotation
        {
            get => _rotation;
            set => SetValue(ref _rotation, value);
        }

        public bool DoubleSided
        {
            get => _doubleSided;
            set => SetValue(ref _doubleSided, value);
        }

        public bool FlipFaces
        {
            get => _flipFaces;
            set => SetValue(ref _flipFaces, value);
        }

        public bool CalculateTangents
        {
            get => _calculateTangents;
            set => SetValue(ref _calculateTangents, value);
        }

        public NormalMethod NormalMethod
        {
            get => _normalMethod;
            set
            {
                if (_normalMethod == value) return;
                _normalMethod = value;
                Rebuild();
            }
        }

        public UVMode UVMode
        {
            get => _uvMode;
            set
            {
                if (_uvMode == value) return;
                _uvMode = value;
                Rebuild();
            }
        }

        public float2 UVScale
        {
            get => _uvScale;
            set
            {
                if (math.all(_uvScale == value)) return;
                _uvScale = value;
                Rebuild();
            }
        }

        public float2 UVOffset
        {
            get => _uvOffset;
            set
            {
                if (math.all(_uvOffset == value)) return;
                _uvOffset = value;
                Rebuild();
            }
        }

        public float UVRotation
        {
            get => _uvRotation;
            set => SetValue(ref _uvRotation, value);
        }

        public MeshScaleRegion MeshScaleRegion => _meshScaleModifier;

        public MeshIndexFormat IndexFormat
        {
            get => _indexFormat;
            set
            {
                if (_indexFormat == value) return;
                _indexFormat = value;
                Rebuild();
            }
        }

        public bool Multithreaded
        {
            get => _multithreaded;
            set => SetValue(ref _multithreaded, value);
        }

        public UnityEngine.Rendering.IndexFormat UsedIndexFormat => _uploadedFormat;

        public int SubMeshCount => _subMeshes.IsCreated ? _subMeshes.Length : 0;

        public Mesh Mesh => _mesh;

        public int VertexCount => _vertexCount;

        public int TriangleCount => _indexCount / 3;

#if UNITY_EDITOR
        internal int RingCount => _rings.IsCreated ? _rings.Length : 0;

        internal NativeArray<MeshVertex> Vertices => _vertices.IsCreated ? _vertices.GetSubArray(0, _vertexCount) : default;

        internal NativeArray<int> RawIndices => _indices;

        internal MeshCounts PreparedCounts;

        internal NativeArray<SweepRing> RingArray => _rings.IsCreated ? _rings.AsArray() : default;

        internal bool HasBuffers => _vertices.IsCreated || _indices.IsCreated || _rings.IsCreated;
#endif

        internal virtual bool AppliesSurfaceOptions => true;

        internal virtual bool InflatesBounds => false;

        internal virtual bool WritesBounds => false;

        internal NativeList<int> SubMeshStarts => _subMeshStarts;

        internal NativeList<MeshScaleKey> ScaleKeySet => _scaleKeys;

        internal virtual bool InputsChanged => false;

        internal virtual void SyncInputs()
        {
        }

        internal abstract MeshCounts Prepare(NativeArray<CurveSample> samples);

        internal abstract JobHandle Generate(in MeshTarget target, bool parallel);

        protected sealed override bool RunsEveryTick => true;

        protected sealed override bool RunsInEditMode => true;

        public Mesh Bake()
        {
            var baked = new Mesh { name = _mesh != null ? _mesh.name : "Spline Mesh" };
            if (_mesh == null || _vertexCount == 0) return baked;
            Write(baked, _vertexCount, _indexCount, _uploadedFormat, true);
            return baked;
        }

        protected void SetValue(ref float field, float value)
        {
            if (field == value) return;
            field = value;
            Rebuild();
        }

        protected void SetValue(ref int field, int value)
        {
            if (field == value) return;
            field = value;
            Rebuild();
        }

        protected void SetValue(ref bool field, bool value)
        {
            if (field == value) return;
            field = value;
            Rebuild();
        }

        protected override void OnEnable()
        {
            _filter = GetComponent<MeshFilter>();
            _transform = transform;
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "Spline Mesh", hideFlags = HideFlags.DontSave };
                _mesh.MarkDynamic();
            }
            _filter.sharedMesh = _mesh;
            _vertices = new NativeArray<MeshVertex>(MinCapacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _indices = new NativeArray<int>(MinCapacity, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            _result = new NativeArray<MeshResult>(1, Allocator.Persistent);
            _rings = new NativeList<SweepRing>(0, Allocator.Persistent);
            _scaleKeys = new NativeList<MeshScaleKey>(0, Allocator.Persistent);
            _subMeshStarts = new NativeList<int>(1, Allocator.Persistent);
            _subMeshes = new NativeList<int2>(1, Allocator.Persistent);
#if UNITY_EDITOR
            LiveBufferCount++;
#endif
            _meshScaleModifier.Changed = true;
            _uploadedVertexCount = -1;
            _uploadedIndexCount = -1;
            base.OnEnable();
            Rebuild();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_vertices.IsCreated) _vertices.Dispose();
            if (_indices.IsCreated) _indices.Dispose();
            if (_result.IsCreated) _result.Dispose();
            if (_rings.IsCreated) _rings.Dispose();
            if (_subMeshStarts.IsCreated) _subMeshStarts.Dispose();
            if (_subMeshes.IsCreated) _subMeshes.Dispose();
            if (_scaleKeys.IsCreated)
            {
                _scaleKeys.Dispose();
#if UNITY_EDITOR
                LiveBufferCount--;
#endif
            }
            ReleaseCollider();
            if (_filter != null && _filter.sharedMesh == _mesh) _filter.sharedMesh = null;
            if (_mesh != null)
            {
                if (Application.isPlaying) Destroy(_mesh);
                else DestroyImmediate(_mesh);
            }
            _mesh = null;
            _vertexCount = 0;
            _indexCount = 0;
        }

        protected override void OnValidate()
        {
            _size = math.max(_size, 0f);
            _meshScaleModifier.Changed = true;
            base.OnValidate();
        }

        protected override void Run()
        {
            if (_meshScaleModifier.Changed || InputsChanged || TransformMoved()) RebuildImmediate();
            RefreshCollider();
        }

        bool TransformMoved()
        {
            if (ReferenceEquals(_transform, null)) return false;
            var matrix = (float4x4)_transform.worldToLocalMatrix;
            return !SplineMath.Same(matrix, _builtWorldToLocal);
        }

        protected sealed override void Build()
        {
            _generated = false;
#if UNITY_EDITOR
            _buildStarted = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            _builtWorldToLocal = (float4x4)transform.worldToLocalMatrix;
            SyncInputs();
            SyncScaleKeys();
            var samples = Samples;
            if (_mesh == null || !samples.IsCreated || samples.Length < 2 || Spline == null) return;
            _subMeshStarts.Clear();
            _subMeshStarts.Add(0);
#if UNISPLINES_PHASE_TIMING
            var prepared = SplinePhaseTiming.Now;
#endif
            var counts = Prepare(samples);
#if UNITY_EDITOR
            PreparedCounts = counts;
#endif
#if UNISPLINES_PHASE_TIMING
            var generated = SplinePhaseTiming.Now;
            SplinePhaseTiming.Prepare += generated - prepared;
#endif
            if (counts.Vertices <= 0 || counts.Indices <= 0) return;
            var copies = AppliesSurfaceOptions && _doubleSided ? 2 : 1;
            EnsureCapacity(counts.Vertices * copies, counts.Indices * copies);
            var result = (MeshResult*)_result.GetUnsafePtr();
            result->IndexCount = counts.Indices;
            var target = CreateTarget((MeshVertex*)_vertices.GetUnsafePtr(), (int*)_indices.GetUnsafePtr(), result);
            var parallel = _multithreaded;
#if UNISPLINES_PHASE_TIMING
            generated = SplinePhaseTiming.Now;
#endif
            var handle = Generate(target, parallel);
#if UNISPLINES_PHASE_TIMING
            var finished = SplinePhaseTiming.Now;
            SplinePhaseTiming.MeshJob += finished - generated;
#endif
            var finish = CreateFinishJob(target, counts, parallel);
            if (parallel) finish.Schedule(handle).Complete();
            else finish.Run();
#if UNISPLINES_PHASE_TIMING
            if (parallel) SplinePhaseTiming.JobWait += SplinePhaseTiming.Now - finished;
            else SplinePhaseTiming.FinishJob += SplinePhaseTiming.Now - finished;
#endif
            _generated = true;
        }

        protected sealed override void PostBuild()
        {
#if UNITY_EDITOR
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            GenerateTicks = started - _buildStarted;
#endif
            if (_mesh == null) return;
            if (_generated) Upload();
            else Clear();
#if UNITY_EDITOR
            UploadTicks = System.Diagnostics.Stopwatch.GetTimestamp() - started;
            GenerateCount++;
#endif
            MarkColliderPending();
            RefreshCollider();
        }

        internal MeshTarget CreateTarget(MeshVertex* vertices, int* indices, MeshResult* result)
        {
            return new MeshTarget
            {
                Vertices = vertices,
                Indices = indices,
                Result = result,
                WorldToLocal = _builtWorldToLocal,
                NormalToLocal = math.transpose(new float3x3((float4x4)transform.localToWorldMatrix)),
                Uv = new UVTransform(_uvScale, _uvOffset, _uvRotation),
                SkipTangents = (byte)(AppliesSurfaceOptions && !_calculateTangents ? 1 : 0)
            };
        }

        internal MeshFinishJob CreateFinishJob(in MeshTarget target, in MeshCounts counts, bool parallel)
        {
            var surface = AppliesSurfaceOptions;
            return new MeshFinishJob
            {
                Vertices = target.Vertices,
                Indices = target.Indices,
                Result = target.Result,
                SubMeshStarts = _subMeshStarts.GetUnsafePtr(),
                SubMeshCount = _subMeshStarts.Length,
                VertexCount = counts.Vertices,
                IndexCount = counts.Indices,
                SeamRowWidth = counts.SeamRowWidth,
                SeamRowCount = counts.SeamRowCount,
                LoopRowWidth = counts.LoopRowWidth,
                RecalculateNormals = surface && _normalMethod == NormalMethod.Recalculate,
                CalculateTangents = !surface || _calculateTangents,
                FlipFaces = surface && _flipFaces,
                DoubleSided = surface && _doubleSided,
                InflateByTangentW = InflatesBounds,
                DynamicIndexCount = counts.DynamicIndexCount,
                ForceUInt32 = _indexFormat == MeshIndexFormat.UInt32,
                BoundsWritten = !parallel && WritesBounds
            };
        }

        internal int BuildRings(NativeArray<CurveSample> samples, bool duplicateCorners, bool miterCorners, bool miterBends, bool clampToCurvature, out int stripCount)
        {
            var spline = Spline;
            var clip = Clip;
            var from = clip.From;
            var span = clip.Wraps && !spline.Closed ? 0.0 : clip.Span;
            var settings = new SweepSettings
            {
                Size = _size,
                Color = new float4(_color.r, _color.g, _color.b, _color.a),
                Offset = _offset,
                Rotation = math.radians(_rotation),
                UVMode = _uvMode,
                ClipFrom = from,
                ClipSpan = span,
                OriginDistance = _uvMode == UVMode.UniformClamp ? (float)spline.GetDistance(from) : 0f,
                DuplicateCorners = duplicateCorners,
                MiterCorners = miterCorners,
                MiterBends = miterBends,
                ClampToCurvature = clampToCurvature,
                ScaleKeys = _scaleKeys.GetUnsafePtr(),
                ScaleKeyCount = _scaleKeys.Length,
                ScaleBlend = _meshScaleModifier.Blend
            };
            SweepRings.Build((CurveSample*)samples.GetUnsafeReadOnlyPtr(), samples.Length, settings, _rings.GetUnsafeList(), out stripCount);
            return _rings.Length;
        }

        internal SweepRing* RingPointer => _rings.GetUnsafePtr();

        internal UnsafeList<SweepRing>* RingList => _rings.GetUnsafeList();

        internal bool LoopsFully => Spline.Closed && Clip.IsFull;

        internal bool WeldsLoop(int ringCount)
        {
            if (ringCount < 2 || !LoopsFully) return false;
            var first = _rings[0];
            var last = _rings[ringCount - 1];
            return math.distancesq(first.Position, last.Position) <= LoopDistanceSq && math.dot(first.Forward, last.Forward) >= math.cos(math.radians(SweepRings.CornerAngle)) && math.dot(first.Up, last.Up) >= LoopUpCosine;
        }

        void SyncScaleKeys()
        {
            if (!_meshScaleModifier.Changed) return;
            _meshScaleModifier.Changed = false;
            var keys = _meshScaleModifier.Keys;
            _scaleKeys.ResizeUninitialized(keys.Length);
            if (keys.Length > 0) NativeArray<MeshScaleKey>.Copy(keys, _scaleKeys.AsArray(), keys.Length);
        }

        void EnsureCapacity(int vertices, int indices)
        {
            if (_vertices.Length < vertices)
            {
                _vertices.Dispose();
                _vertices = new NativeArray<MeshVertex>(Grow(_vertices.Length, vertices), Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
            if (_indices.Length < indices)
            {
                _indices.Dispose();
                _indices = new NativeArray<int>(Grow(_indices.Length, indices), Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            }
        }

        static int Grow(int current, int required)
        {
            var capacity = math.max(current, MinCapacity);
            while (capacity < required) capacity = capacity > int.MaxValue / 2 ? required : capacity * 2;
            return capacity;
        }

        void Upload()
        {
            var result = _result[0];
            var vertexCount = result.VertexCount;
            var indexCount = result.IndexCount;
            var format = result.Uses16BitIndices != 0 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32;
            _bounds = new Bounds((result.Min + result.Max) * 0.5f, result.Max - result.Min);
            StoreSubMeshes(indexCount, AppliesSurfaceOptions && _doubleSided);
            Write(_mesh, vertexCount, indexCount, format, false);
            _vertexCount = vertexCount;
            _indexCount = indexCount;
        }

        void StoreSubMeshes(int indexCount, bool doubled)
        {
            _subMeshes.Clear();
            var count = _subMeshStarts.Length;
            var scale = doubled ? 2 : 1;
            var single = indexCount / scale;
            for (var k = 0; k < count; k++)
            {
                var start = math.min(_subMeshStarts[k], single);
                var end = k + 1 < count ? math.min(_subMeshStarts[k + 1], single) : single;
                _subMeshes.Add(new int2(start * scale, math.max(end - start, 0) * scale));
            }
        }

        void Write(Mesh mesh, int vertexCount, int indexCount, UnityEngine.Rendering.IndexFormat format, bool fresh)
        {
#if UNISPLINES_PHASE_TIMING
            var vertices = SplinePhaseTiming.Now;
#endif
            if (fresh || vertexCount != _uploadedVertexCount)
            {
                mesh.SetVertexBufferParams(vertexCount, VertexLayout);
                if (!fresh) _uploadedVertexCount = vertexCount;
            }
            mesh.SetVertexBufferData(_vertices, 0, 0, vertexCount, 0, UploadFlags);
#if UNISPLINES_PHASE_TIMING
            var indices = SplinePhaseTiming.Now;
            SplinePhaseTiming.UploadVertices += indices - vertices;
#endif
            if (fresh || indexCount != _uploadedIndexCount || format != _uploadedFormat)
            {
                mesh.SetIndexBufferParams(indexCount, format);
                if (!fresh)
                {
                    _uploadedIndexCount = indexCount;
                    _uploadedFormat = format;
                }
            }
            if (format == UnityEngine.Rendering.IndexFormat.UInt16) mesh.SetIndexBufferData(_indices.Reinterpret<ushort>(sizeof(int)), 0, 0, indexCount, UploadFlags);
            else mesh.SetIndexBufferData(_indices, 0, 0, indexCount, UploadFlags);
#if UNISPLINES_PHASE_TIMING
            var subMeshes = SplinePhaseTiming.Now;
            SplinePhaseTiming.UploadIndices += subMeshes - indices;
#endif
            var subMeshCount = _subMeshes.Length;
            if (mesh.subMeshCount != subMeshCount) mesh.subMeshCount = subMeshCount;
            for (var k = 0; k < subMeshCount; k++)
            {
                var range = _subMeshes[k];
                mesh.SetSubMesh(k, new SubMeshDescriptor(range.x, range.y) { bounds = _bounds, firstVertex = 0, vertexCount = vertexCount }, UploadFlags);
            }
            mesh.bounds = _bounds;
#if UNISPLINES_PHASE_TIMING
            SplinePhaseTiming.UploadSubMeshes += SplinePhaseTiming.Now - subMeshes;
#endif
        }

        void Clear()
        {
            if (_uploadedVertexCount == 0 && _vertexCount == 0) return;
            _mesh.Clear();
            _subMeshes.Clear();
            _uploadedVertexCount = 0;
            _uploadedIndexCount = 0;
            _vertexCount = 0;
            _indexCount = 0;
        }
    }
}
