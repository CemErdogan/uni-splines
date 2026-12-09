using System;
using Unity.Mathematics;

namespace UniSplines.Samples.Snake
{
    public sealed class SnakeMotion
    {
        const int HistoryPerPoint = 4;
        const float CountEpsilon = 1e-3f;
        const float MinSegment = 1e-6f;
        const float LengthRate = 0.5f;

        readonly float3[] _points;
        readonly float3[] _history;
        readonly float _historyStep;
        int _newest;
        int _count;
        float3 _head;
        float _heading;
        float _length;
        float _targetLength;

        public SnakeMotion(int capacity, float spacing, float speed, float turnRate)
        {
            Capacity = math.max(capacity, 2);
            Spacing = math.max(spacing, 0.01f);
            Speed = speed;
            TurnRate = turnRate;
            _points = new float3[Capacity];
            _history = new float3[Capacity * HistoryPerPoint + 2 * HistoryPerPoint];
            _historyStep = Spacing / HistoryPerPoint;
        }

        public int Capacity { get; }

        public float Spacing { get; }

        public float Speed { get; set; }

        public float TurnRate { get; set; }

        public int Count => _count;

        public float Length => _length;

        public float MaxLength => (Capacity - 1) * Spacing;

        public float3 Head => _head;

        public float Heading => _heading;

        public float3 Forward => new float3(math.sin(_heading), 0f, math.cos(_heading));

        public ReadOnlySpan<float3> Points => new ReadOnlySpan<float3>(_points, 0, _count);

        public void Reset(float3 head, float heading, int count)
        {
            _head = head;
            _heading = heading;
            _length = (math.clamp(count, 2, Capacity) - 1) * Spacing;
            _targetLength = _length;
            var back = -Forward * _historyStep;
            _newest = _history.Length - 1;
            for (var i = 0; i < _history.Length; i++) _history[_newest - i] = head + back * i;
            Resample();
        }

        public void Grow(int points)
        {
            _targetLength = math.clamp(_targetLength + points * Spacing, Spacing, MaxLength);
        }

        public void Advance(float steer, float dt)
        {
            _heading += math.clamp(steer, -1f, 1f) * TurnRate * dt;
            var distance = Speed * dt;
            _head += Forward * distance;
            if (_length < _targetLength) _length = math.min(_targetLength, _length + distance * LengthRate);
            else if (_length > _targetLength) _length = math.max(_targetLength, _length - distance * LengthRate);
            if (math.distancesq(_head, _history[_newest]) >= _historyStep * _historyStep)
            {
                _newest = _newest + 1 == _history.Length ? 0 : _newest + 1;
                _history[_newest] = _head;
            }
            Resample();
        }

        void Resample()
        {
            _count = math.min((int)(_length / Spacing + CountEpsilon) + 1, Capacity);
            var spacing = _length / (_count - 1);
            _points[0] = _head;
            var index = 1;
            var target = spacing;
            var travelled = 0f;
            var from = _head;
            var cursor = _newest;
            for (var walked = 0; walked < _history.Length && index < _count; walked++)
            {
                var to = _history[cursor];
                var segment = math.distance(from, to);
                while (index < _count && travelled + segment >= target)
                {
                    var t = segment > MinSegment ? (target - travelled) / segment : 0f;
                    _points[index++] = math.lerp(from, to, t);
                    target = index * spacing;
                }
                travelled += segment;
                from = to;
                cursor = cursor == 0 ? _history.Length - 1 : cursor - 1;
            }
            while (index < _count) _points[index++] = from;
        }
    }
}
