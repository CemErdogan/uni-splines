using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Snake
{
    public sealed class WormPuzzle : SplineConsumer
    {
        const double StepEpsilon = 1e-4;

        [SerializeField] Worm[] _worms;
        [SerializeField] Vector2Int _grid = new Vector2Int(6, 6);
        [SerializeField] float _cellSize = 2f;
        [SerializeField] float _speed = 6f;
        [SerializeField] float _gap = 0.25f;
        [SerializeField] float _pause = 1f;
        [SerializeField] float _step = 1f / 60f;
        [SerializeField] int _maxStepsPerFrame = 8;

        double _time;
        long _steps;
        int _current;
        int _wait;
        int _loops;
        bool _started;

        public int WormCount => _worms.Length;

        public Vector2Int Grid => _grid;

        public int Current => _current;

        public int Loops => _loops;

        public long StepCount => _steps;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        public Worm GetWorm(int index)
        {
            return _worms[index];
        }

        public int2 CellOf(float3 position)
        {
            var local = (position - (float3)transform.position).xz / _cellSize + 0.5f * new float2(_grid.x, _grid.y);
            return (int2)math.floor(local);
        }

        public float3 CellCenter(int2 cell)
        {
            var local = ((float2)cell + 0.5f -0.5f * new float2(_grid.x, _grid.y)) * _cellSize;
            return (float3)transform.position + new float3(local.x, 0f, local.y);
        }

        void Start()
        {
            if (!Application.isPlaying || _worms == null || _worms.Length == 0) return;
            _started = true;
            Restart();
        }

        public void Restart()
        {
            _current = 0;
            _wait = Steps(_gap);
            for (var i = 0; i < _worms.Length; i++)
            {
                _worms[i].Restart();
                _worms[i].Publish();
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
            for (var i = 0; i < _worms.Length; i++) _worms[i].Publish();
        }

        void Step()
        {
            if (_wait > 0)
            {
                _wait--;
                return;
            }
            if (_current >= _worms.Length)
            {
                _loops++;
                Restart();
                return;
            }
            if (_worms[_current].Crawl(_speed * _step)) return;
            _current++;
            _wait = Steps(_current >= _worms.Length ? _pause : _gap);
        }

        int Steps(float seconds)
        {
            return (int)math.round(seconds / math.max(_step, 1e-4f));
        }
    }
}
