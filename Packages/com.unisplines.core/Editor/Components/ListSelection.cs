using System.Collections.Generic;

namespace UniSplines.Editor
{
    public sealed class ListSelection
    {
        readonly List<int> _indices = new List<int>();
        int _anchor = -1;

        public IReadOnlyList<int> Indices => _indices;

        public int Count => _indices.Count;

        public bool Contains(int index)
        {
            return _indices.Contains(index);
        }

        public void Click(int index, bool additive, bool range)
        {
            if (range && _anchor >= 0)
            {
                if (!additive) _indices.Clear();
                var from = _anchor < index ? _anchor : index;
                var to = _anchor < index ? index : _anchor;
                for (var i = from; i <= to; i++)
                {
                    if (!_indices.Contains(i)) _indices.Add(i);
                }
                _indices.Sort();
                return;
            }
            _anchor = index;
            if (additive)
            {
                if (!_indices.Remove(index))
                {
                    _indices.Add(index);
                    _indices.Sort();
                }
                return;
            }
            _indices.Clear();
            _indices.Add(index);
        }

        public void Trim(int count)
        {
            for (var i = _indices.Count - 1; i >= 0; i--)
            {
                if (_indices[i] >= count) _indices.RemoveAt(i);
            }
            if (_anchor >= count) _anchor = -1;
        }

        public void Clear()
        {
            _indices.Clear();
            _anchor = -1;
        }
    }
}
