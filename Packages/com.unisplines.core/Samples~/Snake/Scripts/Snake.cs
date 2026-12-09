using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Snake
{
    public sealed class Snake : MonoBehaviour
    {
        const float MinSegmentSq = 1e-10f;

        [SerializeField] SplineContainer _body;
        [SerializeField] SplineTube _tube;
        [SerializeField] Transform _head;
        [SerializeField] float _speed = 5f;
        [SerializeField] float _turnRate = 200f;
        [SerializeField] float _spacing = 0.4f;
        [SerializeField] int _startPoints = 12;
        [SerializeField] int _maxPoints = 64;
        [SerializeField] int _taperPoints = 10;
        [SerializeField] float _tipSize = 0.3f;
        [SerializeField] uint _seed = 1;

        SnakeMotion _motion;
        ControlPoint[] _splinePoints;
        SnakePilot _pilot;
        float3 _spawnPosition;
        float _spawnHeading;

        public SplineContainer Body => _body;

        public SplineTube Tube => _tube;

        public Transform Head => _head;

        public SnakeMotion Motion => _motion;

        public ref SnakePilot Pilot => ref _pilot;

        public int PointCount => _motion.Count;

        public int StartPoints => _startPoints;

        public float Radius => _tube.Size * 0.5f;

        public float3 HeadPosition => _motion.Head;

        public float3 Forward => _motion.Forward;

        public float3 SpawnPosition => _spawnPosition;

        void Awake()
        {
            _motion = new SnakeMotion(_maxPoints, _spacing, _speed, math.radians(_turnRate));
            _splinePoints = new ControlPoint[_motion.Capacity];
            for (var i = 0; i < _splinePoints.Length; i++) _splinePoints[i] = new ControlPoint(float3.zero);
            var root = transform;
            _spawnPosition = root.position;
            var forward = root.forward;
            _spawnHeading = math.atan2(forward.x, forward.z);
            _motion.Reset(_spawnPosition, _spawnHeading, _startPoints);
            _pilot = new SnakePilot(_seed);
        }

        public void Respawn(uint round)
        {
            _motion.Reset(_spawnPosition, _spawnHeading, _startPoints);
            _pilot = new SnakePilot(math.hash(new uint2(_seed, round)));
        }

        public void Advance(float steer, float dt)
        {
            _motion.Advance(steer, dt);
        }

        public void Grow(int points)
        {
            _motion.Grow(points);
        }

        public float PointSize(float index, int count)
        {
            var fromTail = count - 1 - index;
            if (fromTail >= _taperPoints) return 1f;
            return math.lerp(_tipSize, 1f, fromTail / _taperPoints);
        }

        public void Publish()
        {
            var points = _motion.Points;
            var count = points.Length;
            for (var i = 0; i < count; i++)
            {
                _splinePoints[i].Position = points[i];
                _splinePoints[i].Size = PointSize(i, count);
            }
            _body.SetPoints(new ReadOnlySpan<ControlPoint>(_splinePoints, 0, count), SplineSpace.World);
            _head.SetPositionAndRotation(_motion.Head, quaternion.LookRotationSafe(_motion.Forward, math.up()));
        }

        public float Clearance(float3 position, int skipPoints, out float3 toBody)
        {
            var points = _motion.Points;
            var count = points.Length;
            var first = math.clamp(skipPoints, 0, count - 1);
            var best = float.MaxValue;
            var offset = float3.zero;
            var segment = first;
            var along = 0f;
            for (var i = first; i < count - 1; i++)
            {
                var a = points[i];
                var ab = points[i + 1] - a;
                var ap = position - a;
                ab.y = 0f;
                ap.y = 0f;
                var lengthSq = math.lengthsq(ab);
                var t = lengthSq > MinSegmentSq ? math.saturate(math.dot(ap, ab) / lengthSq) : 0f;
                var away = ap - ab * t;
                var distanceSq = math.lengthsq(away);
                if (distanceSq >= best) continue;
                best = distanceSq;
                offset = away;
                segment = i;
                along = t;
            }
            toBody = -offset;
            if (best == float.MaxValue) return float.MaxValue;
            return math.sqrt(best) - Radius * PointSize(segment + along, count);
        }
    }
}
