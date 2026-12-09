using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Showcase
{
    public sealed class PointWave : SplineConsumer
    {
        const float Epsilon = 1e-4f;

        [SerializeField] float3 _sine;
        [SerializeField] float3 _cosine;
        [SerializeField] float _radial;
        [SerializeField] float _period = 4f;
        [SerializeField] float _phasePerPoint = 0.5f;

        ControlPoint[] _rest = Array.Empty<ControlPoint>();
        ControlPoint[] _points = Array.Empty<ControlPoint>();
        float _elapsed;
        bool _started;

        public float Elapsed => _elapsed;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        void Start()
        {
            if (!Application.isPlaying || Spline == null) return;
            _rest = Spline.GetPointsArray(SplineSpace.Local);
            _points = new ControlPoint[_rest.Length];
            _started = true;
        }

        protected override void Run()
        {
            if (!_started) return;
            _elapsed += Time.deltaTime;
            var angle = 2f * math.PI * _elapsed / math.max(_period, Epsilon);
            for (var i = 0; i < _rest.Length; i++)
            {
                var point = _rest[i];
                math.sincos(angle - i * _phasePerPoint, out var sine, out var cosine);
                var flat = new float3(point.Position.x, 0f, point.Position.z);
                var radius = math.length(flat);
                var outward = radius > Epsilon ? flat / radius : float3.zero;
                point.Position += _sine * sine + _cosine * cosine + outward * (_radial * sine);
                _points[i] = point;
            }
            Spline.SetPoints(_points, SplineSpace.Local);
        }
    }
}
