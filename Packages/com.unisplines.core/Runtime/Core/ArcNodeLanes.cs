using Unity.Mathematics;

namespace UniSplines
{
    unsafe struct ArcNodeLanes
    {
        const double QuadraticRatio = 1e5;
        const double MinBracket = 1e-15;

        double4 _targets;
        double4 _start;
        double4 _end;
        double4 _distance;
        double4 _scale;
        double4 _low;
        double4 _high;
        double4 _u;
        double4 _error;
        bool4 _exact;
        bool4 _done;
        readonly double _tolerance;
        readonly double _regularSpeed;

        public bool Finished;

        public ArcNodeLanes(in ArcLength curve, in ArcLeaves leaves, double4 targets, double tolerance, double regularSpeed)
        {
            var count = leaves.Count;
            var j0 = ArcLeaves.Locate(leaves.Distances, count, targets.x);
            var j1 = ArcLeaves.Locate(leaves.Distances, count, targets.y);
            var j2 = ArcLeaves.Locate(leaves.Distances, count, targets.z);
            var j3 = ArcLeaves.Locate(leaves.Distances, count, targets.w);
            var starts = leaves.Starts;
            var distances = leaves.Distances;
            var scales = leaves.Scales;
            _targets = targets;
            _tolerance = tolerance;
            _regularSpeed = regularSpeed;
            _start = new double4(starts[j0], starts[j1], starts[j2], starts[j3]);
            _end = new double4(starts[j0 + 1], starts[j1 + 1], starts[j2 + 1], starts[j3 + 1]);
            _distance = new double4(distances[j0], distances[j1], distances[j2], distances[j3]);
            var span = new double4(distances[j0 + 1], distances[j1 + 1], distances[j2 + 1], distances[j3 + 1]) - _distance;
            _scale = new double4(scales[j0], scales[j1], scales[j2], scales[j3]);
            _low = _start;
            _high = _end;
            _exact = _scale == 0.0;
            var fraction = math.select(0.5, math.saturate((targets - _distance) / span), span > 0.0);
            _u = math.mad(fraction, _end - _start, _start);
            _error = _distance + _scale * curve.Gauss5(_start, _u) - targets;
            _done = _exact;
            Finished = false;
            Check();
        }

        void Check()
        {
            _done |= math.abs(_error) <= _tolerance | _high - _low <= MinBracket;
            Finished = math.all(_done);
        }

        public void Step(in ArcLength curve)
        {
            if (Finished) return;
            _high = math.select(_high, _u, _error > 0.0);
            _low = math.select(_low, _u, _error <= 0.0);
            var speed = _scale * curve.Speed(_u);
            var next = _u - _error / math.max(speed, 1e-300);
            var inside = speed > 0.0 & next > _low & next < _high;
            var moved = math.select(math.select(0.5 * (_low + _high), next, inside), _u, _done);
            if (math.all(inside | _done)) _error += _scale * curve.Gauss3(_u, moved);
            else _error = _distance + _scale * curve.Gauss5(_start, moved) - _targets;
            _done |= inside & speed >= _regularSpeed & math.abs((moved - _u) * speed) <= QuadraticRatio * _tolerance;
            _u = moved;
            Check();
        }

        public double4 Finish(in ArcLength curve, double split)
        {
            if (!math.any(_exact)) return _u;
            var u = _u;
            for (var lane = 0; lane < 4; lane++)
            {
                if (_exact[lane]) u[lane] = curve.Solve(_start[lane], _end[lane], _targets[lane] - _distance[lane], split, u[lane], _tolerance);
            }
            return u;
        }
    }
}
