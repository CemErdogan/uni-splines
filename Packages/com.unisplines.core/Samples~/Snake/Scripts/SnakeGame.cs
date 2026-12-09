using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Snake
{
    public sealed class SnakeGame : SplineConsumer
    {
        const int SelfSkipPoints = 5;
        const float HitClearance = 0.8f;
        const float AvoidClearance = 0.5f;
        const float SeekGain = 3f;
        const float SeekShare = 0.8f;
        const float SpawnClearance = 1f;
        const float FoodMargin = 1.5f;
        const float EdgeMargin = 1f;
        const int ArcSamples = 4;
        const double StepEpsilon = 1e-4;

        [SerializeField] Snake _snake;
        [SerializeField] Transform _food;
        [SerializeField] float _step = 1f / 60f;
        [SerializeField] int _maxStepsPerFrame = 8;
        [SerializeField] int _growPoints = 4;
        [SerializeField] int _winScore = 10;
        [SerializeField] float _eatDistance = 0.8f;
        [SerializeField] float _lookAhead = 2f;
        [SerializeField] uint _seed = 7;

        SnakeFood _foodState;
        float2 _min;
        float2 _max;
        SnakeState _state;
        double _time;
        long _steps;
        uint _round;
        int _score;
        float _dodge;
        int _wins;
        int _edgeFails;
        int _selfFails;
        bool _started;

        public Snake Snake => _snake;

        public Transform FoodItem => _food;

        public SnakeFood Food => _foodState;

        public float2 BoardMin => _min;

        public float2 BoardMax => _max;

        public SnakeState State => _state;

        public int Score => _score;

        public int WinScore => _winScore;

        public int GrowPoints => _growPoints;

        public int Wins => _wins;

        public int Fails => _edgeFails + _selfFails;

        public int EdgeFails => _edgeFails;

        public int SelfFails => _selfFails;

        public bool HitEdge { get; private set; }

        public uint Round => _round;

        public long StepCount => _steps;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        void Start()
        {
            if (!Application.isPlaying || Spline == null || Spline.PointCount < 3) return;
            ReadBoard(Spline);
            _foodState = new SnakeFood(_food, _min + FoodMargin, _max - FoodMargin, _eatDistance, SpawnClearance);
            _started = true;
            ResetRound();
        }

        void ReadBoard(SplineContainer spline)
        {
            _min = new float2(float.MaxValue);
            _max = new float2(float.MinValue);
            for (var i = 0; i < spline.PointCount; i++)
            {
                var position = spline.GetPoint(i, SplineSpace.World).Position;
                _min = math.min(_min, position.xz);
                _max = math.max(_max, position.xz);
            }
        }

        float2 Inward(float3 position)
        {
            return math.max(EdgeMargin - (position.xz - _min), 0f) - math.max(EdgeMargin - (_max - position.xz), 0f);
        }

        float ArcClearance(float3 head, float side)
        {
            var motion = _snake.Motion;
            var radius = motion.Speed / math.max(motion.TurnRate, 1e-3f);
            var heading = motion.Heading;
            var nearest = float.MaxValue;
            for (var i = 1; i <= ArcSamples; i++)
            {
                var turned = heading + side * i * math.PI / ArcSamples;
                var offset = side * radius * new float3(math.cos(heading) - math.cos(turned), 0f, math.sin(turned) - math.sin(heading));
                nearest = math.min(nearest, EdgeDistance(head + offset));
            }
            return nearest;
        }

        public float EdgeDistance(float3 position)
        {
            return math.min(math.cmin(position.xz - _min), math.cmin(_max - position.xz));
        }

        public void ResetRound()
        {
            if (!_started) return;
            _round++;
            _score = 0;
            _state = SnakeState.Playing;
            HitEdge = false;
            _dodge = 0f;
            _snake.Respawn(_round);
            _foodState.Reset(math.hash(new uint2(_seed, _round)), _snake);
            _snake.Publish();
        }

        protected override void Run()
        {
            if (!_started || _step <= 0f) return;
            if (_state != SnakeState.Playing)
            {
                ResetRound();
                return;
            }
            _time += Time.deltaTime;
            var due = (long)math.floor(_time / _step + StepEpsilon);
            if (due - _steps > _maxStepsPerFrame) _steps = due - _maxStepsPerFrame;
            var stepped = false;
            while (_steps < due && _state == SnakeState.Playing)
            {
                Step(_step);
                _steps++;
                stepped = true;
            }
            if (_state != SnakeState.Playing)
            {
                _time = _steps * (double)_step;
                End();
            }
            if (stepped) _snake.Publish();
        }

        void Step(float dt)
        {
            _snake.Advance(Steer(dt), dt);
            if (_foodState.TryEat(_snake))
            {
                _snake.Grow(_growPoints);
                _score++;
                if (_score >= _winScore)
                {
                    _state = SnakeState.Won;
                    return;
                }
            }
            var head = _snake.HeadPosition;
            HitEdge = EdgeDistance(head) <= _snake.Radius;
            if (HitEdge || _snake.Clearance(head, SelfSkipPoints, out _) < _snake.Radius * HitClearance) _state = SnakeState.Failed;
        }

        void End()
        {
            if (_state == SnakeState.Won) _wins++;
            else if (HitEdge) _edgeFails++;
            else _selfFails++;
        }

        float Steer(float dt)
        {
            var steer = _snake.Pilot.Wander(dt);
            var forward = _snake.Forward;
            var head = _snake.HeadPosition;
            steer = math.lerp(steer, math.clamp(SnakePilot.Toward(forward, _foodState.Position - head) * SeekGain, -1f, 1f), SeekShare);
            var look = head + forward * _lookAhead;
            var away = Inward(head) + Inward(look);
            if (math.all(away == float2.zero)) _dodge = 0f;
            else
            {
                if (_dodge == 0f) _dodge = ArcClearance(head, 1f) >= ArcClearance(head, -1f) ? 1f : -1f;
                return _dodge;
            }
            if (_snake.Clearance(look, SelfSkipPoints, out var toBody) >= AvoidClearance) return steer;
            return SnakePilot.Toward(forward, forward * _lookAhead + toBody) >= 0f ? -1f : 1f;
        }
    }
}
