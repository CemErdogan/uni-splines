using System;
using UnityEngine;

namespace UniSplines.Samples.Ropes
{
    public sealed class BlockStack : MonoBehaviour
    {
        [SerializeField] Rigidbody[] _blocks = Array.Empty<Rigidbody>();
        [SerializeField] Transform _ball;
        [SerializeField] float _clearance = 2f;
        [SerializeField] float _moved = 0.3f;
        [SerializeField] float _delay = 4f;

        Vector3[] _positions;
        Quaternion[] _rotations;
        Vector3 _center;
        float _timer;
        int _rebuilds;

        public int Rebuilds => _rebuilds;

        public int Fallen
        {
            get
            {
                var fallen = 0;
                for (var i = 0; i < _blocks.Length; i++)
                {
                    if ((_blocks[i].position - _positions[i]).sqrMagnitude > _moved * _moved) fallen++;
                }
                return fallen;
            }
        }

        void Start()
        {
            _positions = new Vector3[_blocks.Length];
            _rotations = new Quaternion[_blocks.Length];
            for (var i = 0; i < _blocks.Length; i++)
            {
                _positions[i] = _blocks[i].position;
                _rotations[i] = _blocks[i].rotation;
                _center += _positions[i] / _blocks.Length;
            }
        }

        void FixedUpdate()
        {
            if (_timer <= 0f)
            {
                if (Fallen > 0) _timer = _delay;
                return;
            }
            _timer -= Time.fixedDeltaTime;
            if (_timer > 0f) return;
            var gap = _ball.position - _center;
            gap.y = 0f;
            if (gap.sqrMagnitude < _clearance * _clearance)
            {
                _timer = Time.fixedDeltaTime;
                return;
            }
            for (var i = 0; i < _blocks.Length; i++)
            {
                var block = _blocks[i];
                block.position = _positions[i];
                block.rotation = _rotations[i];
                block.linearVelocity = Vector3.zero;
                block.angularVelocity = Vector3.zero;
            }
            _rebuilds++;
        }
    }
}
