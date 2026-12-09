using System;
using System.Collections;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Ropes
{
    public sealed class RopeSim : MonoBehaviour
    {
        [SerializeField] RopeStrand[] _ropes = Array.Empty<RopeStrand>();
        [SerializeField] CapsuleCollider[] _bars = Array.Empty<CapsuleCollider>();
        [SerializeField] Transform _floor;
        [SerializeField] int _segments = 24;
        [SerializeField] float _radius = 0.1f;
        [SerializeField] Vector3 _gravity = new Vector3(0f, -9.81f, 0f);
        [SerializeField] float _damping = 0.02f;
        [SerializeField] float _shrink;
        [SerializeField] float _bend;
        [SerializeField] float _stiffness = 2000f;
        [SerializeField] float _tensionDamping = 60f;
        [SerializeField] int _substeps = 4;
        [SerializeField] int _iterations = 8;
        [SerializeField] int _settleSteps;

        NativeArray<float3> _positions;
        NativeArray<float3> _previous;
        NativeArray<float3> _before;
        NativeArray<float3> _pinsFrom;
        NativeArray<float3> _pinsTo;
        NativeArray<float3> _barsFrom;
        NativeArray<float3> _barsTo;
        NativeArray<float> _barRadii;
        NativeArray<float> _rest;
        NativeArray<float> _lengths;
        NativeArray<float3> _ends;
        NativeArray<float3> _normals;
        NativeArray<ControlPoint> _points;
        Rigidbody[] _weights;
        int _count;

        public NativeArray<float3> Positions => _positions;

        IEnumerator Start()
        {
            _count = math.max(_segments, 2) + 1;
            var total = _ropes.Length * _count;
            _positions = new NativeArray<float3>(total, Allocator.Persistent);
            _previous = new NativeArray<float3>(total, Allocator.Persistent);
            _before = new NativeArray<float3>(total, Allocator.Persistent);
            _pinsFrom = new NativeArray<float3>(_ropes.Length * 2, Allocator.Persistent);
            _pinsTo = new NativeArray<float3>(_ropes.Length * 2, Allocator.Persistent);
            _barsFrom = new NativeArray<float3>(_bars.Length * 2, Allocator.Persistent);
            _barsTo = new NativeArray<float3>(_bars.Length * 2, Allocator.Persistent);
            _barRadii = new NativeArray<float>(_bars.Length, Allocator.Persistent);
            _rest = new NativeArray<float>(_ropes.Length, Allocator.Persistent);
            _lengths = new NativeArray<float>(_ropes.Length, Allocator.Persistent);
            _ends = new NativeArray<float3>(_ropes.Length * 2, Allocator.Persistent);
            _normals = new NativeArray<float3>(_ropes.Length, Allocator.Persistent);
            _points = new NativeArray<ControlPoint>(total, Allocator.Persistent);
            _weights = new Rigidbody[_ropes.Length];
            for (var i = 0; i < total; i++) _points[i] = new ControlPoint(float3.zero);

            var distances = new double[_count];
            var sampled = new float3[_count];
            for (var r = 0; r < _ropes.Length; r++)
            {
                var spline = _ropes[r].Spline;
                var length = spline.Length;
                for (var i = 0; i < _count; i++) distances[i] = length * i / (_count - 1);
                spline.EvaluatePositionsAtDistance(distances, sampled);
                for (var i = 0; i < _count; i++) _positions[r * _count + i] = sampled[i];
                _rest[r] = length / (_count - 1);
                _lengths[r] = length;
                var body = _ropes[r].End.GetComponentInParent<Rigidbody>();
                if (body != null && !body.isKinematic) _weights[r] = body;
            }
            _previous.CopyFrom(_positions);
            ReadPins();
            ReadBars();
            for (var i = 0; i < _settleSteps; i++) Solve();
            _before.CopyFrom(_positions);
            Publish(1f);

            var wait = new WaitForFixedUpdate();
            while (true)
            {
                yield return wait;
                _before.CopyFrom(_positions);
                Solve();
                Pull();
            }
        }

        void Update()
        {
            if (!_positions.IsCreated) return;
            Publish(math.saturate((Time.time - Time.fixedTime) / Time.fixedDeltaTime));
        }

        void OnDestroy()
        {
            if (!_positions.IsCreated) return;
            _positions.Dispose();
            _previous.Dispose();
            _before.Dispose();
            _pinsFrom.Dispose();
            _pinsTo.Dispose();
            _barsFrom.Dispose();
            _barsTo.Dispose();
            _barRadii.Dispose();
            _rest.Dispose();
            _lengths.Dispose();
            _ends.Dispose();
            _normals.Dispose();
            _points.Dispose();
        }

        void Solve()
        {
            _pinsFrom.CopyFrom(_pinsTo);
            _barsFrom.CopyFrom(_barsTo);
            ReadPins();
            ReadBars();
            var floor = float4.zero;
            if (_floor != null)
            {
                float3 normal = _floor.up;
                floor = new float4(normal, math.dot(normal, _floor.position));
            }
            new RopeSolveJob
            {
                Positions = _positions,
                Previous = _previous,
                Lengths = _lengths,
                PinsFrom = _pinsFrom,
                PinsTo = _pinsTo,
                BarsFrom = _barsFrom,
                BarsTo = _barsTo,
                BarRadii = _barRadii,
                Rest = _rest,
                Floor = floor,
                Gravity = _gravity,
                DeltaTime = Time.fixedDeltaTime,
                Radius = _radius,
                Shrink = _shrink,
                Bend = math.saturate(_bend),
                Damping = _damping,
                Count = _count,
                Substeps = math.max(_substeps, 1),
                Iterations = math.max(_iterations, 1)
            }.Run();
        }

        void ReadPins()
        {
            for (var r = 0; r < _ropes.Length; r++)
            {
                _pinsTo[2 * r] = _ropes[r].Start.position;
                _pinsTo[2 * r + 1] = _ropes[r].End.position;
            }
        }

        void ReadBars()
        {
            for (var b = 0; b < _bars.Length; b++)
            {
                var bar = _bars[b];
                var frame = bar.transform;
                var axis = bar.direction == 0 ? Vector3.right : bar.direction == 1 ? Vector3.up : Vector3.forward;
                var reach = frame.TransformDirection(axis) * math.max(bar.height * 0.5f - bar.radius, 0f);
                var center = frame.TransformPoint(bar.center);
                _barsTo[2 * b] = center - reach;
                _barsTo[2 * b + 1] = center + reach;
                _barRadii[b] = bar.radius;
            }
        }

        void Pull()
        {
            for (var r = 0; r < _ropes.Length; r++)
            {
                var body = _weights[r];
                if (body == null) continue;
                var stretch = _lengths[r] - _rest[r] * (_count - 1);
                if (stretch <= 0f) continue;
                var last = r * _count + _count - 1;
                var end = _positions[last];
                var along = math.normalizesafe(_positions[last - 1] - end);
                var closing = math.dot(body.GetPointVelocity(end), along);
                var force = math.max(_stiffness * stretch - _tensionDamping * closing, 0f);
                body.AddForceAtPosition(along * force, end);
            }
        }

        void Publish(float blend)
        {
            for (var r = 0; r < _ropes.Length; r++)
            {
                _ends[2 * r] = _ropes[r].Start.position;
                _ends[2 * r + 1] = _ropes[r].End.position;
            }
            new RopePublishJob
            {
                Before = _before,
                Positions = _positions,
                Ends = _ends,
                Normals = _normals,
                Points = _points,
                Blend = blend,
                Count = _count
            }.Run();
            for (var r = 0; r < _ropes.Length; r++) _ropes[r].Spline.SetPoints(_points.GetSubArray(r * _count, _count), SplineSpace.World);
        }
    }
}
