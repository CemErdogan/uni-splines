using System;
using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Text")]
    public sealed unsafe class SplineText : SplineConsumer
    {
        [SerializeField] float _scale = 1f;
        [SerializeField] float _startOffset;
        [SerializeField] float _verticalOffset;
        [SerializeField] SplineTextAlignment _alignment = SplineTextAlignment.Left;

        readonly List<int> _materialStarts = new List<int>();
        TMP_Text _text;
        Action<Object> _onTextChanged;
        NativeList<float3> _straight;
        NativeList<float3> _bent;
        NativeList<int> _glyphs;
        NativeList<float> _keys;
        float _left;
        float _right;
        float _baseline;
        bool _captured;
        bool _isBent;
        bool _applying;

        public float Scale
        {
            get => _scale;
            set
            {
                if (_scale == value) return;
                _scale = value;
                Rebuild();
            }
        }

        public float StartOffset
        {
            get => _startOffset;
            set
            {
                if (_startOffset == value) return;
                _startOffset = value;
                Rebuild();
            }
        }

        public float VerticalOffset
        {
            get => _verticalOffset;
            set
            {
                if (_verticalOffset == value) return;
                _verticalOffset = value;
                Rebuild();
            }
        }

        public SplineTextAlignment Alignment
        {
            get => _alignment;
            set
            {
                if (_alignment == value) return;
                _alignment = value;
                Rebuild();
            }
        }

        public TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        public int GlyphCount => _glyphs.IsCreated ? _glyphs.Length : 0;

        protected override void OnEnable()
        {
            _straight = new NativeList<float3>(0, Allocator.Persistent);
            _bent = new NativeList<float3>(0, Allocator.Persistent);
            _glyphs = new NativeList<int>(0, Allocator.Persistent);
            _keys = new NativeList<float>(0, Allocator.Persistent);
            _captured = false;
            if (_onTextChanged == null) _onTextChanged = OnTextChanged;
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(_onTextChanged);
            base.OnEnable();
            Rebuild();
        }

        protected override void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(_onTextChanged);
            Straighten();
            base.OnDisable();
            if (_straight.IsCreated) _straight.Dispose();
            if (_bent.IsCreated) _bent.Dispose();
            if (_glyphs.IsCreated) _glyphs.Dispose();
            if (_keys.IsCreated) _keys.Dispose();
            _captured = false;
        }

        protected override void Build()
        {
            var text = Text;
            if (text == null || _applying) return;
            if (!_captured)
            {
                text.ForceMeshUpdate();
                if (_captured) return;
                Capture(text);
            }
            Apply(text);
        }

        void OnTextChanged(Object changed)
        {
            if (_applying || !ReferenceEquals(changed, _text) || !_straight.IsCreated) return;
            Capture(_text);
            Apply(_text);
        }

        void Capture(TMP_Text text)
        {
            var info = text.textInfo;
            _captured = true;
            _glyphs.Clear();
            _straight.Clear();
            _materialStarts.Clear();
            if (info == null || info.meshInfo == null) return;
            var materials = math.min(info.materialCount, info.meshInfo.Length);
            var total = 0;
            for (var m = 0; m < materials; m++)
            {
                _materialStarts.Add(total);
                total += info.meshInfo[m].vertices == null ? 0 : math.min(info.meshInfo[m].vertexCount, info.meshInfo[m].vertices.Length);
            }
            _straight.ResizeUninitialized(total);
            for (var m = 0; m < materials; m++) CopyFromMesh(info.meshInfo[m], _materialStarts[m]);
            _left = float.MaxValue;
            _right = float.MinValue;
            var first = true;
            for (var c = 0; c < info.characterCount; c++)
            {
                ref var character = ref info.characterInfo[c];
                if (!character.isVisible || character.materialReferenceIndex >= materials) continue;
                var start = _materialStarts[character.materialReferenceIndex] + character.vertexIndex;
                if (start + TextLayout.QuadVertices > total) continue;
                if (first) _baseline = character.baseLine;
                first = false;
                _glyphs.Add(start);
                _left = math.min(_left, character.bottomLeft.x);
                _right = math.max(_right, character.bottomRight.x);
            }
            if (first) _left = _right = 0f;
        }

        void Apply(TMP_Text text)
        {
            var samples = Samples;
            var count = samples.Length;
            var info = text.textInfo;
            if (count < 2 || _glyphs.Length == 0 || info == null)
            {
                Straighten();
                return;
            }
            _applying = true;
            _keys.ResizeUninitialized(count);
            var samplePointer = (CurveSample*)samples.GetUnsafeReadOnlyPtr();
            var total = BendKernel.BuildKeys(samplePointer, count, 1, _keys.GetUnsafePtr());
            var scale = _scale * text.transform.lossyScale.x;
            var placement = new TextPlacement
            {
                WorldToLocal = text.transform.worldToLocalMatrix,
                Scale = scale,
                Baseline = _baseline,
                VerticalOffset = _verticalOffset
            };
            TextLayout.Anchor(_alignment, _left, _right, total, _startOffset, ref placement);
            _bent.ResizeUninitialized(_straight.Length);
            UnsafeUtility.MemCpy(_bent.GetUnsafePtr(), _straight.GetUnsafeReadOnlyPtr(), (long)_straight.Length * sizeof(float3));
            TextLayout.Place(samplePointer, _keys.GetUnsafePtr(), count, placement, _glyphs.GetUnsafePtr(), _glyphs.Length, _straight.GetUnsafePtr(), _bent.GetUnsafePtr());
            Upload(text, _bent);
            _isBent = true;
            _applying = false;
        }

        void Straighten()
        {
            var text = _text;
            if (!_isBent || text == null || !_straight.IsCreated) return;
            _isBent = false;
            _applying = true;
            Upload(text, _straight);
            _applying = false;
        }

        void Upload(TMP_Text text, NativeList<float3> source)
        {
            var info = text.textInfo;
            if (info == null || info.meshInfo == null) return;
            var materials = math.min(_materialStarts.Count, info.meshInfo.Length);
            for (var m = 0; m < materials; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                if (vertices == null) continue;
                var start = _materialStarts[m];
                var end = m + 1 < _materialStarts.Count ? _materialStarts[m + 1] : source.Length;
                var count = math.min(end - start, vertices.Length);
                if (count <= 0) continue;
                fixed (Vector3* destination = vertices)
                {
                    UnsafeUtility.MemCpy(destination, (float3*)source.GetUnsafeReadOnlyPtr() + start, (long)count * sizeof(float3));
                }
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        void CopyFromMesh(in TMP_MeshInfo mesh, int start)
        {
            var vertices = mesh.vertices;
            if (vertices == null) return;
            var count = math.min(mesh.vertexCount, vertices.Length);
            if (count <= 0) return;
            fixed (Vector3* source = vertices)
            {
                UnsafeUtility.MemCpy((float3*)_straight.GetUnsafePtr() + start, source, (long)count * sizeof(float3));
            }
        }
    }
}
