using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Ropes
{
    public sealed class TangleLoop : MonoBehaviour
    {
        const float LiftShare = 0.25f;
        const float TravelStart = 0.15f;
        const float TravelShare = 0.7f;

        [SerializeField] Transform[] _pins = Array.Empty<Transform>();
        [SerializeField] Vector3[] _targets = Array.Empty<Vector3>();
        [SerializeField] Vector3 _lift = new Vector3(0f, 0f, -0.8f);
        [SerializeField] float _moveTime = 1.4f;
        [SerializeField] float _pause = 0.5f;
        [SerializeField] float _hold = 1.2f;

        Vector3[] _origins;
        bool[] _first;
        float _time;

        public float CycleTime => 2f * HalfTime;

        float HalfTime => _pause + _pins.Length * (_moveTime + _pause) + _hold;

        void Start()
        {
            _origins = new Vector3[_pins.Length];
            _first = new bool[_pins.Length];
            for (var i = 0; i < _pins.Length; i++)
            {
                _origins[i] = _pins[i].localPosition;
                _first[i] = true;
                for (var j = 0; j < i; j++)
                {
                    if (_pins[j] != _pins[i]) continue;
                    _origins[i] = _targets[j];
                    _first[i] = false;
                }
            }
        }

        void Update()
        {
            _time += Time.deltaTime;
            var half = HalfTime;
            var time = math.fmod(_time, 2f * half);
            if (time > half) time = 2f * half - time;
            for (var i = 0; i < _pins.Length; i++)
            {
                var progress = math.saturate((time - _pause - i * (_moveTime + _pause)) / _moveTime);
                if (progress <= 0f && !_first[i]) continue;
                var travel = math.smoothstep(0f, 1f, (progress - TravelStart) / TravelShare);
                var height = math.smoothstep(0f, 1f, math.min(progress, 1f - progress) / LiftShare);
                _pins[i].localPosition = Vector3.Lerp(_origins[i], _targets[i], travel) + _lift * height;
            }
        }
    }
}
