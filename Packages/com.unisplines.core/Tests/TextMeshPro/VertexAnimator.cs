using TMPro;
using UnityEngine;

namespace UniSplines.Tests
{
    sealed class VertexAnimator
    {
        readonly TMP_Text _text;
        Vector3[][] _base;

        public VertexAnimator(TMP_Text text, bool forceMeshUpdate)
        {
            _text = text;
            if (forceMeshUpdate) text.ForceMeshUpdate(true);
            Refresh();
        }

        public int CharacterCount => _text.textInfo.characterCount;

        public void Refresh()
        {
            var info = _text.textInfo;
            _base = new Vector3[info.meshInfo.Length][];
            for (var m = 0; m < _base.Length; m++) _base[m] = info.meshInfo[m].vertices == null ? null : (Vector3[])info.meshInfo[m].vertices.Clone();
        }

        public void Set(int character, float scale, Vector3 offset, float degrees)
        {
            ref var info = ref _text.textInfo.characterInfo[character];
            if (!info.isVisible) return;
            var source = _base[info.materialReferenceIndex];
            var destination = _text.textInfo.meshInfo[info.materialReferenceIndex].vertices;
            var start = info.vertexIndex;
            var center = (source[start] + source[start + 2]) * 0.5f;
            var matrix = Matrix4x4.TRS(offset, Quaternion.Euler(0f, 0f, degrees), Vector3.one * scale);
            for (var v = 0; v < 4; v++) destination[start + v] = matrix.MultiplyPoint3x4(source[start + v] - center) + center;
        }

        public void SetAll(float scale)
        {
            for (var c = 0; c < CharacterCount; c++) Set(c, scale, Vector3.zero, 0f);
            Commit();
        }

        public void Commit()
        {
            _text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
