using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Instances")]
    public sealed unsafe class SplineInstances : SplinePlacement
    {
        const int MaxBatch = 1023;

        [SerializeField] Mesh _mesh;
        [SerializeField] Material _material;
        [SerializeField] int _subMesh;
        [SerializeField] ShadowCastingMode _shadowCasting = ShadowCastingMode.On;
        [SerializeField] bool _receiveShadows = true;
        [SerializeField] int _layer;

        NativeList<float4x4> _matrices;
        Bounds _bounds;
        int _visible;
        Action<ScriptableRenderContext, Camera> _beginCamera;
        Camera.CameraCallback _preCull;

#if UNITY_EDITOR
        internal int BuildCount;
        internal int DrawCount;
#endif

        public Mesh Mesh
        {
            get => _mesh;
            set
            {
                if (ReferenceEquals(_mesh, value)) return;
                _mesh = value;
                Rebuild();
            }
        }

        public Material Material
        {
            get => _material;
            set => _material = value;
        }

        public int SubMesh
        {
            get => _subMesh;
            set => _subMesh = math.max(value, 0);
        }

        public ShadowCastingMode ShadowCasting
        {
            get => _shadowCasting;
            set => _shadowCasting = value;
        }

        public bool ReceiveShadows
        {
            get => _receiveShadows;
            set => _receiveShadows = value;
        }

        public int Layer
        {
            get => _layer;
            set => _layer = math.clamp(value, 0, 31);
        }

        public int InstanceCount => _visible;

        public Bounds Bounds => _bounds;

        public NativeArray<float4x4> Matrices => _matrices.IsCreated ? _matrices.AsArray().GetSubArray(0, _visible) : default;

        protected override void OnEnable()
        {
            _matrices = new NativeList<float4x4>(0, Allocator.Persistent);
            _visible = 0;
            base.OnEnable();
            if (_beginCamera == null) _beginCamera = OnBeginCamera;
            if (_preCull == null) _preCull = Draw;
            RenderPipelineManager.beginCameraRendering += _beginCamera;
            Camera.onPreCull += _preCull;
        }

        protected override void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= _beginCamera;
            Camera.onPreCull -= _preCull;
            base.OnDisable();
            if (_matrices.IsCreated) _matrices.Dispose();
            _visible = 0;
        }

        protected override void OnValidate()
        {
            _subMesh = math.max(_subMesh, 0);
            _layer = math.clamp(_layer, 0, 31);
            base.OnValidate();
        }

        protected override void Build()
        {
#if UNITY_EDITOR
            BuildCount++;
#endif
            var count = TargetCount;
            _matrices.ResizeUninitialized(math.max(count, 0));
            var meshBounds = _mesh != null ? _mesh.bounds : default;
            _visible = ComputePoses(count, _matrices.GetUnsafePtr(), meshBounds.center, meshBounds.extents, out _bounds);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            Draw(camera);
        }

        internal void Draw(Camera camera)
        {
            if (_visible == 0 || _mesh == null || _material == null || !_material.enableInstancing) return;
            if (_subMesh >= _mesh.subMeshCount) return;
            var parameters = new RenderParams(_material)
            {
                camera = camera,
                worldBounds = _bounds,
                shadowCastingMode = _shadowCasting,
                receiveShadows = _receiveShadows,
                layer = _layer
            };
            var data = _matrices.AsArray().Reinterpret<Matrix4x4>();
            for (var start = 0; start < _visible; start += MaxBatch)
            {
                Graphics.RenderMeshInstanced(parameters, _mesh, _subMesh, data, math.min(MaxBatch, _visible - start), start);
#if UNITY_EDITOR
                DrawCount++;
#endif
            }
        }
    }
}
