using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public sealed class ExtrudeChannel
    {
        [SerializeField] ExtrudeType _type;
        [SerializeField] List<ExtrudeMesh> _meshes = new List<ExtrudeMesh>();
        [SerializeField] int _count = 1;
        [SerializeField] bool _autoCount;
        [SerializeField] float _spacing;
        [SerializeField] double _clipFrom;
        [SerializeField] double _clipTo = 1.0;
        [SerializeField] ExtrudeOrder _order;
        [SerializeField] int _orderSeed;
        [SerializeField] float3 _minOffset;
        [SerializeField] float3 _maxOffset;
        [SerializeField] int _offsetSeed;
        [SerializeField] float3 _minRotation;
        [SerializeField] float3 _maxRotation;
        [SerializeField] int _rotationSeed;
        [SerializeField] float3 _minScale = new float3(1f);
        [SerializeField] float3 _maxScale = new float3(1f);
        [SerializeField] int _scaleSeed;
        [SerializeField] bool _uniformScale;
        [SerializeField] ExtrudeUVMode _uvMode;
        [SerializeField] bool _overrideNormal;
        [SerializeField] float3 _customNormal = new float3(0f, 1f, 0f);
        [SerializeField] int _materialId = -1;
        [SerializeField, HideInInspector] bool _initialized = true;

        [NonSerialized] ExtrudeCopyHandler _handler;
        [NonSerialized] bool _layoutChanged = true;

        internal bool Changed = true;

        public ExtrudeType Type
        {
            get => _type;
            set
            {
                if (_type == value) return;
                _type = value;
                Changed = true;
            }
        }

        public int MeshCount => _meshes.Count;

        public ExtrudeMesh GetMesh(int index)
        {
            return (uint)index < (uint)_meshes.Count ? _meshes[index] : null;
        }

        public ExtrudeMesh AddMesh(Mesh mesh)
        {
            var added = new ExtrudeMesh(mesh);
            _meshes.Add(added);
            _layoutChanged = true;
            Changed = true;
            return added;
        }

        public void RemoveMesh(int index)
        {
            if ((uint)index >= (uint)_meshes.Count) return;
            _meshes.RemoveAt(index);
            _layoutChanged = true;
            Changed = true;
        }

        public int Count
        {
            get => _count;
            set => Set(ref _count, math.max(value, 1));
        }

        public bool AutoCount
        {
            get => _autoCount;
            set
            {
                if (_autoCount == value) return;
                _autoCount = value;
                Changed = true;
            }
        }

        public float Spacing
        {
            get => _spacing;
            set => Set(ref _spacing, math.max(value, 0f));
        }

        public double ClipFrom
        {
            get => _clipFrom;
            set => SetClipRange(value, _clipTo);
        }

        public double ClipTo
        {
            get => _clipTo;
            set => SetClipRange(_clipFrom, value);
        }

        public void SetClipRange(double from, double to)
        {
            from = math.saturate(from);
            to = math.max(math.saturate(to), from);
            if (_clipFrom == from && _clipTo == to) return;
            _clipFrom = from;
            _clipTo = to;
            Changed = true;
        }

        public ExtrudeOrder Order
        {
            get => _order;
            set
            {
                if (_order == value) return;
                _order = value;
                Changed = true;
            }
        }

        public int OrderSeed
        {
            get => _orderSeed;
            set => Set(ref _orderSeed, value);
        }

        public float3 MinOffset
        {
            get => _minOffset;
            set => Set(ref _minOffset, value);
        }

        public float3 MaxOffset
        {
            get => _maxOffset;
            set => Set(ref _maxOffset, value);
        }

        public int OffsetSeed
        {
            get => _offsetSeed;
            set => Set(ref _offsetSeed, value);
        }

        public float3 MinRotation
        {
            get => _minRotation;
            set => Set(ref _minRotation, value);
        }

        public float3 MaxRotation
        {
            get => _maxRotation;
            set => Set(ref _maxRotation, value);
        }

        public int RotationSeed
        {
            get => _rotationSeed;
            set => Set(ref _rotationSeed, value);
        }

        public float3 MinScale
        {
            get => _minScale;
            set => Set(ref _minScale, value);
        }

        public float3 MaxScale
        {
            get => _maxScale;
            set => Set(ref _maxScale, value);
        }

        public int ScaleSeed
        {
            get => _scaleSeed;
            set => Set(ref _scaleSeed, value);
        }

        public bool UniformScale
        {
            get => _uniformScale;
            set
            {
                if (_uniformScale == value) return;
                _uniformScale = value;
                Changed = true;
            }
        }

        public ExtrudeUVMode UVMode
        {
            get => _uvMode;
            set
            {
                if (_uvMode == value) return;
                _uvMode = value;
                Changed = true;
            }
        }

        public bool OverrideNormal
        {
            get => _overrideNormal;
            set
            {
                if (_overrideNormal == value) return;
                _overrideNormal = value;
                Changed = true;
            }
        }

        public float3 CustomNormal
        {
            get => _customNormal;
            set => Set(ref _customNormal, value);
        }

        public int MaterialId
        {
            get => _materialId;
            set => Set(ref _materialId, math.max(value, -1));
        }

        public ExtrudeCopyHandler Handler
        {
            get => _handler;
            set
            {
                if (_handler == value) return;
                _handler = value;
                Changed = true;
            }
        }

        public void SetDirty()
        {
            Changed = true;
            _layoutChanged = true;
            for (var i = 0; i < _meshes.Count; i++)
            {
                if (_meshes[i] != null) _meshes[i].Changed = true;
            }
        }

        internal bool SourcesChanged
        {
            get
            {
                if (_layoutChanged) return true;
                for (var i = 0; i < _meshes.Count; i++)
                {
                    if (_meshes[i] != null && _meshes[i].Changed) return true;
                }
                return false;
            }
        }

        internal void ClearSourceFlags()
        {
            _layoutChanged = false;
            for (var i = 0; i < _meshes.Count; i++)
            {
                if (_meshes[i] != null) _meshes[i].Changed = false;
            }
        }

        internal void Validate()
        {
            if (!_initialized) ResetToDefaults();
            _count = math.max(_count, 1);
            _spacing = math.max(_spacing, 0f);
            _clipFrom = math.saturate(_clipFrom);
            _clipTo = math.max(math.saturate(_clipTo), _clipFrom);
            _materialId = math.max(_materialId, -1);
            if (_meshes == null) _meshes = new List<ExtrudeMesh>();
            for (var i = 0; i < _meshes.Count; i++) _meshes[i]?.Validate();
        }

        void ResetToDefaults()
        {
            _count = 1;
            _clipTo = 1.0;
            _minScale = new float3(1f);
            _maxScale = new float3(1f);
            _customNormal = new float3(0f, 1f, 0f);
            _materialId = -1;
            _initialized = true;
            _layoutChanged = true;
            Changed = true;
        }

        void Set(ref int field, int value)
        {
            if (field == value) return;
            field = value;
            Changed = true;
        }

        void Set(ref float field, float value)
        {
            if (field == value) return;
            field = value;
            Changed = true;
        }

        void Set(ref float3 field, float3 value)
        {
            if (math.all(field == value)) return;
            field = value;
            Changed = true;
        }
    }
}
