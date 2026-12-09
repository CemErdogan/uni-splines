using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Train
{
    public sealed class CargoTrain : MonoBehaviour
    {
        const double RoadEnd = 0.999;
        const float PulseTime = 0.3f;
        const float PulseSize = 0.12f;

        [SerializeField] SplineContainer _track;
        [SerializeField] SplinePathMesh _road;
        [SerializeField] SplineMover _engine;
        [SerializeField] Transform _container;

        float _length;
        float _travelled;
        float _pulse;
        float _shown = -1f;
        float _shownPulse = -1f;
        float3 _position;

        public SplineContainer Track => _track;

        public SplinePathMesh Road => _road;

        public SplineMover Engine => _engine;

        public Transform Container => _container;

        public float Travelled => _travelled;

        public float3 Position => _position;

        public bool Home => _travelled >= _length;

        public void Restart()
        {
            _length = _track.Length;
            _travelled = 0f;
            _pulse = 0f;
            Advance(0f);
        }

        public bool Advance(float distance)
        {
            _travelled = math.clamp(_travelled + distance, 0f, _length);
            _track.Evaluate(_track.GetPercent(_travelled), out var sample);
            _position = sample.Position;
            return _travelled > 0f && _travelled < _length;
        }

        public void Arrive()
        {
            _pulse = 1f;
        }

        public void Settle(float time)
        {
            _pulse = math.max(_pulse - time / PulseTime, 0f);
        }

        public void Publish()
        {
            if (_shown != _travelled)
            {
                _shown = _travelled;
                _engine.SetDistance(_travelled);
                _road.SetClipRange(math.min(_track.GetPercent(_travelled), RoadEnd), 1.0);
            }
            if (_shownPulse == _pulse) return;
            _shownPulse = _pulse;
            var scale = 1f + PulseSize * math.sin(math.PI * _pulse);
            _container.localScale = new Vector3(scale, scale, scale);
        }
    }
}
