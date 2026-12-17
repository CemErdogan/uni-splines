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
        [SerializeField] SplineTextOffsetUnit _verticalOffsetUnit;
        [SerializeField] SplineTextAlignment _alignment = SplineTextAlignment.Left;
        [SerializeField] bool _keepVertexEdits;

        readonly List<int> _materialStarts = new List<int>();
        TMP_Text _text;
        Action<Object> _onTextChanged;
        NativeList<float3> _straight;
        NativeList<float3> _bent;
        NativeList<float3> _live;
        NativeList<float3x4> _frames;
        NativeList<float> _centers;
        NativeList<float4> _anchors;
        NativeList<int> _glyphs;
        NativeList<float> _keys;
        float _left;
        float _right;
        float _baseline;
        float4x4 _uploadedWorldToLocal;
        bool _captured;
        bool _capturedKeeping;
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

        public SplineTextOffsetUnit VerticalOffsetUnit
        {
            get => _verticalOffsetUnit;
            set
            {
                if (_verticalOffsetUnit == value) return;
                _verticalOffsetUnit = value;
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

        public bool KeepVertexEdits
        {
            get => _keepVertexEdits;
            set
            {
                if (_keepVertexEdits == value) return;
                _keepVertexEdits = value;
                Rebuild();
            }
        }

        public TMP_Text Text => _text != null ? _text : _text = GetComponent<TMP_Text>();

        public int GlyphCount => _glyphs.IsCreated ? _glyphs.Length : 0;

        protected override void OnEnable()
        {
            _straight = new NativeList<float3>(0, Allocator.Persistent);
            _bent = new NativeList<float3>(0, Allocator.Persistent);
            _live = new NativeList<float3>(0, Allocator.Persistent);
            _frames = new NativeList<float3x4>(0, Allocator.Persistent);
            _centers = new NativeList<float>(0, Allocator.Persistent);
            _anchors = new NativeList<float4>(0, Allocator.Persistent);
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
            if (_live.IsCreated) _live.Dispose();
            if (_frames.IsCreated) _frames.Dispose();
            if (_centers.IsCreated) _centers.Dispose();
            if (_anchors.IsCreated) _anchors.Dispose();
            if (_glyphs.IsCreated) _glyphs.Dispose();
            if (_keys.IsCreated) _keys.Dispose();
            _captured = false;
        }

        protected override void Build()
        {
            var text = Text;
            if (text == null || _applying) return;
            if (_captured && _capturedKeeping != _keepVertexEdits)
            {
                Straighten();
                _captured = false;
            }
            if (!_captured)
            {
                if (_keepVertexEdits)
                {
                    if (text.havePropertiesChanged)
                    {
                        _applying = true;
                        text.ForceMeshUpdate();
                        _applying = false;
                    }
                }
                else
                {
                    text.ForceMeshUpdate();
                    if (_captured) return;
                }
                Capture(text);
            }
            Apply(text);
        }

        void OnTextChanged(Object changed)
        {
            if (_applying || !_straight.IsCreated) return;
            if (_keepVertexEdits)
            {
                if (!ReferenceEquals(changed, Text)) return;
                _captured = false;
                RebuildImmediate();
                return;
            }
            if (!ReferenceEquals(changed, _text)) return;
            Capture(_text);
            Apply(_text);
        }

        void Capture(TMP_Text text)
        {
            var info = text.textInfo;
            _captured = true;
            _capturedKeeping = _keepVertexEdits;
            if (_capturedKeeping) _isBent = false;
            _glyphs.Clear();
            _centers.Clear();
            _anchors.Clear();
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
            CopyFromMesh(info, _straight);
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
                if (_capturedKeeping)
                {
                    _centers.Add((character.vertex_BL.position.x + character.vertex_BR.position.x) * 0.5f);
                    var centre = (character.vertex_BL.position + character.vertex_TL.position + character.vertex_TR.position + character.vertex_BR.position) * 0.25f;
                    _anchors.Add(new float4(centre, Vector3.Distance(character.vertex_BL.position, character.vertex_TR.position)));
                }
                else
                {
                    _centers.Add((_straight[start].x + _straight[start + 3].x) * 0.5f);
                }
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
            if (_capturedKeeping) KeepForeignEdits(info);
            _keys.ResizeUninitialized(count);
            var samplePointer = (CurveSample*)samples.GetUnsafeReadOnlyPtr();
            var total = BendKernel.BuildKeys(samplePointer, count, 1, _keys.GetUnsafePtr());
            var scale = _scale * text.transform.lossyScale.x;
            var placement = new TextPlacement
            {
                WorldToLocal = text.transform.worldToLocalMatrix,
                Scale = scale,
                Baseline = _baseline,
                VerticalOffset = _verticalOffsetUnit == SplineTextOffsetUnit.Text ? _verticalOffset * scale : _verticalOffset
            };
            TextLayout.Anchor(_alignment, _left, _right, total, _startOffset, ref placement);
            _bent.ResizeUninitialized(_straight.Length);
            UnsafeUtility.MemCpy(_bent.GetUnsafePtr(), _straight.GetUnsafeReadOnlyPtr(), (long)_straight.Length * sizeof(float3));
            float3x4* frames = null;
            if (_capturedKeeping)
            {
                _frames.ResizeUninitialized(_glyphs.Length);
                frames = _frames.GetUnsafePtr();
                _uploadedWorldToLocal = placement.WorldToLocal;
            }
            TextLayout.Place(samplePointer, _keys.GetUnsafePtr(), count, placement, _glyphs.GetUnsafePtr(), _centers.GetUnsafePtr(), _glyphs.Length, _straight.GetUnsafePtr(), _bent.GetUnsafePtr(), frames);
            Upload(text, _bent);
            _isBent = true;
            _applying = false;
        }

        void KeepForeignEdits(TMP_TextInfo info)
        {
            if (MeshMatches(info, _isBent ? _bent : _straight)) return;
            if (!_isBent)
            {
                CopyFromMesh(info, _straight);
                return;
            }
            _live.ResizeUninitialized(_straight.Length);
            CopyFromMesh(info, _live);
            TextLayout.Unplace(_uploadedWorldToLocal, _glyphs.GetUnsafePtr(), _anchors.GetUnsafePtr(), _glyphs.Length, _frames.GetUnsafePtr(), _live.GetUnsafePtr(), _bent.GetUnsafePtr(), _straight.GetUnsafePtr());
        }

        void Straighten()
        {
            var text = _text;
            if (!_isBent || text == null || !_straight.IsCreated) return;
            _applying = true;
            if (_capturedKeeping && text.textInfo != null) KeepForeignEdits(text.textInfo);
            _isBent = false;
            Upload(text, _straight);
            _applying = false;
        }

        int MeshRange(int material, int length, Vector3[] vertices, out int start)
        {
            start = _materialStarts[material];
            if (vertices == null) return 0;
            var end = material + 1 < _materialStarts.Count ? _materialStarts[material + 1] : length;
            return math.min(end - start, vertices.Length);
        }

        void Upload(TMP_Text text, NativeList<float3> source)
        {
            var info = text.textInfo;
            if (info == null || info.meshInfo == null) return;
            var materials = math.min(_materialStarts.Count, info.meshInfo.Length);
            for (var m = 0; m < materials; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                var count = MeshRange(m, source.Length, vertices, out var start);
                if (count <= 0) continue;
                fixed (Vector3* destination = vertices)
                {
                    UnsafeUtility.MemCpy(destination, (float3*)source.GetUnsafeReadOnlyPtr() + start, (long)count * sizeof(float3));
                }
            }
            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        void CopyFromMesh(TMP_TextInfo info, NativeList<float3> target)
        {
            var materials = math.min(_materialStarts.Count, info.meshInfo.Length);
            for (var m = 0; m < materials; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                var count = MeshRange(m, target.Length, vertices, out var start);
                if (count <= 0) continue;
                fixed (Vector3* source = vertices)
                {
                    UnsafeUtility.MemCpy((float3*)target.GetUnsafePtr() + start, source, (long)count * sizeof(float3));
                }
            }
        }

        bool MeshMatches(TMP_TextInfo info, NativeList<float3> uploaded)
        {
            if (info.meshInfo == null) return true;
            var materials = math.min(_materialStarts.Count, info.meshInfo.Length);
            for (var m = 0; m < materials; m++)
            {
                var vertices = info.meshInfo[m].vertices;
                var count = MeshRange(m, uploaded.Length, vertices, out var start);
                if (count <= 0) continue;
                fixed (Vector3* live = vertices)
                {
                    if (UnsafeUtility.MemCmp(live, (float3*)uploaded.GetUnsafeReadOnlyPtr() + start, (long)count * sizeof(float3)) != 0) return false;
                }
            }
            return true;
        }
    }
}
