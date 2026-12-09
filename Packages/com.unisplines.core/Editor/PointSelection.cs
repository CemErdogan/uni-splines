using System;
using System.Collections.Generic;

namespace UniSplines.Editor
{
    public sealed class PointSelection
    {
        readonly List<int> _indices = new List<int>();
        int[] _buffer = Array.Empty<int>();

        public int Count => _indices.Count;

        public int this[int k] => _indices[k];

        public int First => _indices.Count > 0 ? _indices[0] : -1;

        public bool Contains(int index)
        {
            return _indices.BinarySearch(index) >= 0;
        }

        public void Clear()
        {
            _indices.Clear();
        }

        public void Set(int index)
        {
            _indices.Clear();
            if (index >= 0) _indices.Add(index);
        }

        public void Add(int index)
        {
            if (index < 0) return;
            var position = _indices.BinarySearch(index);
            if (position < 0) _indices.Insert(~position, index);
        }

        public void Remove(int index)
        {
            var position = _indices.BinarySearch(index);
            if (position >= 0) _indices.RemoveAt(position);
        }

        public void Toggle(int index)
        {
            if (Contains(index)) Remove(index);
            else Add(index);
        }

        public void SelectAll(int count)
        {
            _indices.Clear();
            for (var i = 0; i < count; i++) _indices.Add(i);
        }

        public void SetRange(List<int> indices, bool additive)
        {
            if (!additive) _indices.Clear();
            for (var i = 0; i < indices.Count; i++) Add(indices[i]);
        }

        public void Clamp(int count)
        {
            for (var i = _indices.Count - 1; i >= 0 && _indices[i] >= count; i--) _indices.RemoveAt(i);
        }

        public void PointRemoved(int index)
        {
            Remove(index);
            for (var i = 0; i < _indices.Count; i++)
            {
                if (_indices[i] > index) _indices[i]--;
            }
        }

        public void Reversed(int count)
        {
            for (var i = 0; i < _indices.Count; i++) _indices[i] = count - 1 - _indices[i];
            _indices.Sort();
        }

        public ReadOnlySpan<int> AsSpan()
        {
            if (_buffer.Length < _indices.Count) _buffer = new int[Math.Max(_indices.Count, _buffer.Length * 2)];
            _indices.CopyTo(_buffer);
            return new ReadOnlySpan<int>(_buffer, 0, _indices.Count);
        }
    }
}
