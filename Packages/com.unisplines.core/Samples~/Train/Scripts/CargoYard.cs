using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Train
{
    public sealed class CargoYard : SplineConsumer
    {
        const double StepEpsilon = 1e-4;

        [SerializeField] CargoTrain[] _trains = Array.Empty<CargoTrain>();
        [SerializeField] float _speed = 7f;
        [SerializeField] float _clearance = 1.7f;
        [SerializeField] float _gap = 0.35f;
        [SerializeField] float _pause = 1.2f;
        [SerializeField] float _step = 1f / 60f;
        [SerializeField] int _maxStepsPerFrame = 8;

        double _time;
        long _steps;
        int _current;
        int _blocker;
        int _wait;
        int _crashes;
        int _loops;
        bool _returning;
        bool _started;

        public int TrainCount => _trains.Length;

        public int Current => _current;

        public bool Returning => _returning;

        public int Crashes => _crashes;

        public int Loops => _loops;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        public CargoTrain GetTrain(int index)
        {
            return _trains[index];
        }

        void Start()
        {
            if (!Application.isPlaying || _trains.Length == 0) return;
            _started = true;
            Restart();
        }

        public void Restart()
        {
            _current = 0;
            _returning = false;
            _wait = Steps(_gap);
            for (var i = 0; i < _trains.Length; i++)
            {
                _trains[i].Restart();
                _trains[i].Publish();
            }
        }

        protected override void Run()
        {
            if (!_started || _step <= 0f) return;
            _time += Time.deltaTime;
            var due = (long)math.floor(_time / _step + StepEpsilon);
            if (due - _steps > _maxStepsPerFrame) _steps = due - _maxStepsPerFrame;
            if (_steps >= due) return;
            while (_steps < due)
            {
                Step();
                _steps++;
            }
            for (var i = 0; i < _trains.Length; i++) _trains[i].Publish();
        }

        void Step()
        {
            for (var i = 0; i < _trains.Length; i++) _trains[i].Settle(_step);
            if (_wait > 0)
            {
                _wait--;
                return;
            }
            if (_current < 0)
            {
                _loops++;
                Restart();
                return;
            }
            var train = _trains[_current];
            if (_returning)
            {
                if (train.Advance(-_speed * _step)) return;
                _returning = false;
                _current = _blocker;
                _wait = Steps(_gap);
                return;
            }
            train.Advance(_speed * _step);
            var blocker = Blocker(_current);
            if (blocker >= 0)
            {
                _blocker = blocker;
                _returning = true;
                _crashes++;
                return;
            }
            if (!train.Home) return;
            train.Arrive();
            _current = Waiting();
            _wait = Steps(_current < 0 ? _pause : _gap);
        }

        int Blocker(int moving)
        {
            var position = _trains[moving].Position;
            for (var i = 0; i < _trains.Length; i++)
            {
                if (i == moving || _trains[i].Home) continue;
                if (math.distancesq(position, _trains[i].Position) < _clearance * _clearance) return i;
            }
            return -1;
        }

        int Waiting()
        {
            for (var i = 0; i < _trains.Length; i++)
            {
                if (!_trains[i].Home) return i;
            }
            return -1;
        }

        int Steps(float seconds)
        {
            return (int)math.round(seconds / math.max(_step, 1e-4f));
        }
    }
}
