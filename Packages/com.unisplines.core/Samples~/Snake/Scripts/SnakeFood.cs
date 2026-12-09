using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Snake
{
    public sealed class SnakeFood
    {
        const int MaxAttempts = 24;

        readonly Transform _item;
        readonly float2 _min;
        readonly float2 _max;
        readonly float _radius;
        readonly float _eatDistance;
        readonly float _spawnClearance;
        readonly float _height;
        Random _random;

        public SnakeFood(Transform item, float2 min, float2 max, float eatDistance, float spawnClearance)
        {
            _item = item;
            _min = min;
            _max = math.max(max, min);
            _radius = 0.5f * item.lossyScale.x;
            _eatDistance = eatDistance;
            _spawnClearance = spawnClearance;
            _height = item.position.y;
        }

        public float3 Position => _item.position;

        public float Radius => _radius;

        public float2 Min => _min;

        public float2 Max => _max;

        public int Placed { get; private set; }

        public int Retries { get; private set; }

        public void Reset(uint seed, Snake snake)
        {
            _random = new Random(math.max(seed, 1u));
            Place(snake);
        }

        public bool TryEat(Snake snake)
        {
            var offset = Position.xz - snake.HeadPosition.xz;
            if (math.lengthsq(offset) >= _eatDistance * _eatDistance) return false;
            Place(snake);
            return true;
        }

        void Place(Snake snake)
        {
            var best = Candidate();
            var bestClearance = snake.Clearance(best, 0, out _) - _radius;
            for (var attempt = 1; attempt < MaxAttempts && bestClearance < _spawnClearance; attempt++)
            {
                Retries++;
                var position = Candidate();
                var clearance = snake.Clearance(position, 0, out _) - _radius;
                if (clearance <= bestClearance) continue;
                best = position;
                bestClearance = clearance;
            }
            Placed++;
            _item.position = best;
        }

        float3 Candidate()
        {
            var plan = math.lerp(_min, _max, _random.NextFloat2());
            return new float3(plan.x, _height, plan.y);
        }
    }
}
