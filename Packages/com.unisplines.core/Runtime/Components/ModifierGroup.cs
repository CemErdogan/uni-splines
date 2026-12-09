using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [Serializable]
    public abstract class ModifierGroup<TKey> where TKey : struct
    {
        [SerializeField] TKey[] _keys = Array.Empty<TKey>();
        [SerializeField] float _blend = 1f;

        internal bool Changed = true;

        [NonSerialized] internal SplineConsumer Owner;

        public TKey[] Keys
        {
            get => _keys;
            set
            {
                _keys = value ?? Array.Empty<TKey>();
                MarkChanged();
            }
        }

        public int KeyCount => _keys.Length;

        public TKey GetKey(int index)
        {
            return (uint)index < (uint)_keys.Length ? _keys[index] : default;
        }

        public void SetKey(int index, in TKey key)
        {
            if ((uint)index >= (uint)_keys.Length) return;
            _keys[index] = key;
            MarkChanged();
        }

        public int AddKey(in TKey key)
        {
            var index = _keys.Length;
            var keys = new TKey[index + 1];
            Array.Copy(_keys, keys, index);
            keys[index] = key;
            _keys = keys;
            MarkChanged();
            return index;
        }

        public void RemoveKey(int index)
        {
            var count = _keys.Length;
            if ((uint)index >= (uint)count) return;
            if (count == 1)
            {
                _keys = Array.Empty<TKey>();
            }
            else
            {
                var keys = new TKey[count - 1];
                Array.Copy(_keys, keys, index);
                Array.Copy(_keys, index + 1, keys, index, count - 1 - index);
                _keys = keys;
            }
            MarkChanged();
        }

        public float Blend
        {
            get => _blend;
            set
            {
                value = math.saturate(value);
                if (_blend == value) return;
                _blend = value;
                MarkChanged();
            }
        }

        public void SetDirty()
        {
            MarkChanged();
        }

        void MarkChanged()
        {
            Changed = true;
            if (!ReferenceEquals(Owner, null)) Owner.Wake();
        }
    }
}
