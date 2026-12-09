using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Train
{
    public sealed class Train : SplineConsumer
    {
        const float MaxStepTime = 0.1f;

        [SerializeField] SplineMover[] _cars = Array.Empty<SplineMover>();
        [SerializeField] TrainSwitch[] _switches = Array.Empty<TrainSwitch>();
        [SerializeField] bool _autoSwitch;
        [SerializeField] float _speed = 6f;
        [SerializeField] float _maxSpeed = 12f;
        [SerializeField] float _spacing = 2.3f;
        [SerializeField] float _startDistance;
        [SerializeField] TrainPassengers _passengers;

        Action<SplineTracker, List<SplineJunction>> _onNode;
        int _moving = -1;
        double _from;
        float _step;
        float _overflow;
        bool _started;

        public bool AutoSwitch
        {
            get => _autoSwitch;
            set => _autoSwitch = value;
        }

        public float Speed
        {
            get => _speed;
            set => _speed = math.clamp(value, 0f, _maxSpeed);
        }

        public float MaxSpeed => _maxSpeed;

        public float Spacing => _spacing;

        public int CarCount => _cars.Length;

        public int SwitchCount => _switches.Length;

        public TrainPassengers Passengers => _passengers;

        public SplineMover GetCar(int index)
        {
            return _cars[index];
        }

        public TrainSwitch GetSwitch(int index)
        {
            return _switches[index];
        }

        public void Flip(int index)
        {
            if ((uint)index < (uint)_switches.Length) _switches[index].Flip();
        }

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        protected override void Awake()
        {
            base.Awake();
            _onNode = OnNode;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (!Application.isPlaying) return;
            for (var i = 0; i < _cars.Length; i++) _cars[i].OnNode += _onNode;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            for (var i = 0; i < _cars.Length; i++)
            {
                if (_cars[i] != null) _cars[i].OnNode -= _onNode;
            }
        }

        void Start()
        {
            if (!Application.isPlaying) return;
            var home = Spline;
            for (var i = 0; i < _cars.Length; i++)
            {
                var car = _cars[i];
                car.Spline = home;
                car.Follow = false;
                car.Wrap = home.Closed ? FollowWrap.Loop : FollowWrap.Default;
                var distance = _startDistance - i * _spacing;
                if (home.Closed && distance < 0f) distance += home.Length;
                car.SetDistance(distance);
            }
            _started = true;
        }

        protected override void Run()
        {
            if (!_started) return;
            var dt = math.min(Time.deltaTime, MaxStepTime);
            var sorting = _passengers != null && _passengers.isActiveAndEnabled;
            var step = (sorting ? _passengers.Drive(_speed, dt) : _speed) * dt;
            if (step <= 0f) return;
            _step = step;
            for (var i = 0; i < _cars.Length; i++)
            {
                var car = _cars[i];
                _moving = i;
                _from = car.Distance;
                _overflow = 0f;
                car.Move(_step);
                if (_overflow > 0f) car.Move(_overflow);
            }
            _moving = -1;
        }

        void OnNode(SplineTracker tracker, List<SplineJunction> junctions)
        {
            if (_moving < 0) return;
            var car = _cars[_moving];
            var spline = car.Spline;
            for (var i = 0; i < junctions.Count; i++)
            {
                var junction = junctions[i];
                var next = junction.Connection;
                var ends = !spline.Closed && junction.PointIndex == spline.PointCount - 1;
                if (!ends && !TakesBranch(junction.Node, next.Spline)) continue;
                var here = new SplineNode.Connection { Spline = spline, PointIndex = junction.PointIndex };
                var travelled = (float)(car.Distance - _from);
                if (!car.SwitchSpline(here, next)) continue;
                if (ends) _overflow = _step - travelled;
                car.Wrap = next.Spline.Closed ? FollowWrap.Loop : FollowWrap.Default;
                return;
            }
        }

        bool TakesBranch(SplineNode node, SplineContainer branch)
        {
            for (var i = 0; i < _switches.Length; i++)
            {
                var target = _switches[i];
                if (!ReferenceEquals(target.Node, node) || !ReferenceEquals(target.Branch, branch)) continue;
                if (_moving == 0) target.Latch();
                if (_moving == _cars.Length - 1 && _autoSwitch) target.Flip();
                return target.Route;
            }
            return false;
        }
    }
}
