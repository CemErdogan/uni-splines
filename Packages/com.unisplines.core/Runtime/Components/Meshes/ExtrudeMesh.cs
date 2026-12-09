using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public sealed class ExtrudeMesh
    {
        const float MinMargin = 0f;

        [SerializeField] Mesh _mesh;
        [SerializeField] float3 _position;
        [SerializeField] float3 _rotation;
        [SerializeField] float3 _scale = new float3(1f);
        [SerializeField] MirrorAxis _mirror;
        [SerializeField] bool _removeInnerFaces;
        [SerializeField] float _vertexGroupingMargin = 0.001f;
        [SerializeField] int[] _subMeshMaterials = Array.Empty<int>();
        [SerializeField, HideInInspector] bool _initialized = true;

        internal bool Changed = true;

        public ExtrudeMesh()
        {
        }

        public ExtrudeMesh(Mesh mesh)
        {
            _mesh = mesh;
        }

        public Mesh Mesh
        {
            get => _mesh;
            set
            {
                if (ReferenceEquals(_mesh, value)) return;
                _mesh = value;
                Changed = true;
            }
        }

        public float3 Position
        {
            get => _position;
            set => Set(ref _position, value);
        }

        public float3 Rotation
        {
            get => _rotation;
            set => Set(ref _rotation, value);
        }

        public float3 Scale
        {
            get => _scale;
            set => Set(ref _scale, value);
        }

        public MirrorAxis Mirror
        {
            get => _mirror;
            set
            {
                if (_mirror == value) return;
                _mirror = value;
                Changed = true;
            }
        }

        public bool RemoveInnerFaces
        {
            get => _removeInnerFaces;
            set
            {
                if (_removeInnerFaces == value) return;
                _removeInnerFaces = value;
                Changed = true;
            }
        }

        public float VertexGroupingMargin
        {
            get => _vertexGroupingMargin;
            set
            {
                value = math.max(value, MinMargin);
                if (_vertexGroupingMargin == value) return;
                _vertexGroupingMargin = value;
                Changed = true;
            }
        }

        public int[] SubMeshMaterials
        {
            get => _subMeshMaterials;
            set
            {
                value ??= Array.Empty<int>();
                if (ReferenceEquals(_subMeshMaterials, value)) return;
                _subMeshMaterials = value;
                Changed = true;
            }
        }

        public int MaterialFor(int subMesh)
        {
            return _subMeshMaterials != null && subMesh < _subMeshMaterials.Length ? math.max(_subMeshMaterials[subMesh], 0) : subMesh;
        }

        public void SetDirty()
        {
            Changed = true;
        }

        internal void Validate()
        {
            if (_initialized) return;
            _scale = new float3(1f);
            _vertexGroupingMargin = 0.001f;
            _subMeshMaterials ??= Array.Empty<int>();
            _initialized = true;
            Changed = true;
        }

        internal float4x4 Matrix
        {
            get
            {
                var mirror = new float3(_mirror == MirrorAxis.X ? -1f : 1f, _mirror == MirrorAxis.Y ? -1f : 1f, _mirror == MirrorAxis.Z ? -1f : 1f);
                return math.mul(float4x4.TRS(_position, quaternion.Euler(math.radians(_rotation), math.RotationOrder.ZXY), _scale), float4x4.Scale(mirror));
            }
        }

        void Set(ref float3 field, float3 value)
        {
            if (math.all(field == value)) return;
            field = value;
            Changed = true;
        }
    }
}
