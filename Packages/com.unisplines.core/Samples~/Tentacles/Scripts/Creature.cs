using System;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Tentacles
{
    [DefaultExecutionOrder(1)]
    public sealed class Creature : MonoBehaviour
    {
        const int PointsPerTentacle = 6;
        const int SettleSteps = 3;

        [SerializeField] SplineContainer[] _tentacles = Array.Empty<SplineContainer>();
        [SerializeField] int _legs = 4;
        [SerializeField] int _fronds;
        [SerializeField] float _reach = 2.4f;
        [SerializeField] float _arch = 0.9f;
        [SerializeField] float _stepDistance = 0.9f;
        [SerializeField] float _stepTime = 0.2f;
        [SerializeField] float _stepHeight = 0.5f;
        [SerializeField] float _lead = 0.25f;
        [SerializeField] float _frondLength = 2f;
        [SerializeField] float _wave = 0.05f;
        [SerializeField] float _tipSize = 0.08f;

        NativeArray<float3> _holds;
        NativeArray<byte> _held;
        NativeArray<float3> _feet;
        NativeArray<float3> _from;
        NativeArray<float> _stride;
        NativeArray<ControlPoint> _points;
        Vector3 _last;
        float _time;
        int _active;

        public int StartLegs => math.clamp(_legs, 0, MaxLegs);

        public int MaxLegs => _tentacles.Length - _fronds;

        public int Fronds => _fronds;

        public NativeArray<float3> Feet => _feet;

        public int Legs
        {
            get => _active;
            set
            {
                value = math.clamp(value, 0, MaxLegs);
                for (var i = _active; i < value; i++)
                {
                    _feet[i] = transform.position;
                    _stride[i] = 1f;
                    _held[i] = 0;
                }
                _active = value;
                for (var i = 0; i < MaxLegs; i++) _tentacles[i].gameObject.SetActive(i < value);
            }
        }

        public void Hold(int leg, Vector3 tip)
        {
            if (leg < 0 || leg >= _active) return;
            _holds[leg] = tip;
            _held[leg] = 1;
        }

        public void Release(int leg)
        {
            if (leg < 0 || leg >= _active) return;
            _held[leg] = 0;
        }

        void Awake()
        {
            _fronds = math.clamp(_fronds, 0, _tentacles.Length);
            var count = _tentacles.Length;
            _holds = new NativeArray<float3>(count, Allocator.Persistent);
            _held = new NativeArray<byte>(count, Allocator.Persistent);
            _feet = new NativeArray<float3>(count, Allocator.Persistent);
            _from = new NativeArray<float3>(count, Allocator.Persistent);
            _stride = new NativeArray<float>(count, Allocator.Persistent);
            _points = new NativeArray<ControlPoint>(count * PointsPerTentacle, Allocator.Persistent);
            for (var i = 0; i < _points.Length; i++) _points[i] = new ControlPoint(float3.zero);
            Legs = _legs;
        }

        void Start()
        {
            _last = transform.position;
            for (var i = 0; i < SettleSteps; i++) Simulate(_stepTime);
        }

        void Update()
        {
            Simulate(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (!_points.IsCreated) return;
            _holds.Dispose();
            _held.Dispose();
            _feet.Dispose();
            _from.Dispose();
            _stride.Dispose();
            _points.Dispose();
        }

        void Simulate(float dt)
        {
            if (dt <= 0f) return;
            var body = transform;
            var position = body.position;
            _time += dt;
            new TentacleJob
            {
                Holds = _holds,
                Held = _held,
                Feet = _feet,
                From = _from,
                Stride = _stride,
                Points = _points,
                Body = position,
                Rotation = body.rotation,
                Velocity = (position - _last) / dt,
                Time = _time,
                DeltaTime = dt,
                Legs = _active,
                Fronds = _fronds,
                PointsPerTentacle = PointsPerTentacle,
                Reach = _reach,
                Arch = _arch,
                StepDistance = _stepDistance,
                StepTime = math.max(_stepTime, 1e-3f),
                StepHeight = _stepHeight,
                Lead = _lead,
                FrondLength = _frondLength,
                Wave = _wave,
                TipSize = _tipSize
            }.Run();
            _last = position;
            for (var i = 0; i < _active; i++) Publish(i);
            for (var i = MaxLegs; i < _tentacles.Length; i++) Publish(i);
        }

        void Publish(int index)
        {
            _tentacles[index].SetPoints(_points.GetSubArray(index * PointsPerTentacle, PointsPerTentacle), SplineSpace.World);
        }
    }
}
