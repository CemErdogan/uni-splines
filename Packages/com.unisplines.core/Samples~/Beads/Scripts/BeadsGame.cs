using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Beads
{
    public sealed class BeadsGame : SplineConsumer
    {
        const int MaxInstancesPerDraw = 1023;
        const int JobBatch = 64;
        const int Sides = 2;
        const int MergeGapRows = 3;
        const float MinRampTime = 1e-3f;
        const float MinBeadSize = 1e-2f;

        [SerializeField] Transform _hole;
        [SerializeField] Mesh _beadMesh;
        [SerializeField] Material[] _colors;
        [SerializeField] float _beadSize = 0.36f;
        [SerializeField] int _beadsAcross = 5;
        [SerializeField] float _holeRadius = 1f;
        [SerializeField] float _fallDepth = 0.6f;
        [SerializeField] float _speed = 4f;
        [SerializeField] float _rampTime = 1f;
        [SerializeField] int _minRun = 10;
        [SerializeField] int _maxRun = 24;
        [SerializeField] uint _seed = 7;

        readonly List<SplineJunction> _junctions = new List<SplineJunction>();
        readonly SplineContainer[] _feeders = new SplineContainer[Sides];
        readonly BeadSide[] _sides = new BeadSide[Sides];
        readonly float[] _feederStarts = new float[Sides];
        NativeArray<Bead> _beads;
        NativeArray<Matrix4x4> _matrices;
        RenderParams[] _renderParams;
        Bead[] _rows;
        int[] _rowColors;
        int[] _colorStarts;
        int[] _cursors;
        float _holeDistance;
        float _length;
        float _span;
        float _travelled;
        float _elapsed;
        uint _round;
        int _wins;
        bool _closed;
        bool _won;
        bool _started;

        public int BeadCount => _beads.IsCreated ? _beads.Length : 0;

        public NativeArray<Matrix4x4>.ReadOnly Matrices => _matrices.AsReadOnly();

        public int FeederCount => (_feeders[0] != null ? 1 : 0) + (_feeders[1] != null ? 1 : 0);

        public float Span => _span;

        public float Travelled => _travelled;

        public float Speed => _speed;

        public bool Won => _won;

        public int Wins => _wins;

        public uint Round => _round;

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        void Start()
        {
            var spline = Spline;
            if (!Application.isPlaying || spline == null || spline.PointCount < 2 || _colors.Length == 0) return;
            _beadSize = math.max(_beadSize, MinBeadSize);
            _beadsAcross = math.max(_beadsAcross, 1);
            _length = spline.Length;
            _closed = spline.Closed;
            _holeDistance = (float)spline.GetDistance(spline.Project(_hole.position).Percent);
            for (var side = 0; side < Sides; side++)
            {
                _sides[side] = new BeadSide { Junction = SideLength(side), MainFlow = side == 0 ? 1f : -1f };
                _span = math.max(_span, SideLength(side));
            }
            ReadJunctions(spline);
            var rows = LayRows(null);
            if (rows == 0) return;
            _rows = new Bead[rows];
            LayRows(_rows);
            SortByArrival();
            _beads = new NativeArray<Bead>(rows * _beadsAcross, Allocator.Persistent);
            _matrices = new NativeArray<Matrix4x4>(_beads.Length, Allocator.Persistent);
            _rowColors = new int[rows];
            _colorStarts = new int[_colors.Length + 1];
            _cursors = new int[_colors.Length];
            _renderParams = new RenderParams[_colors.Length];
            for (var i = 0; i < _colors.Length; i++)
            {
                _renderParams[i] = new RenderParams(_colors[i])
                {
                    layer = gameObject.layer,
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true
                };
            }
            _started = true;
            ResetRound();
        }

        void OnDestroy()
        {
            if (_beads.IsCreated) _beads.Dispose();
            if (_matrices.IsCreated) _matrices.Dispose();
        }

        float SideLength(int side)
        {
            if (_closed) return 0.5f * _length;
            return side == 0 ? _holeDistance : _length - _holeDistance;
        }

        float HoleReach => _holeRadius + 0.5f * _beadSize;

        void ReadJunctions(SplineContainer spline)
        {
            spline.GetJunctions(0.0, 1.0, _junctions);
            for (var i = 0; i < _junctions.Count; i++)
            {
                var junction = _junctions[i];
                var feeder = junction.Connection.Spline;
                if (feeder == null || feeder == spline) continue;
                var offset = (float)spline.GetDistance(junction.Percent) - _holeDistance;
                if (_closed)
                {
                    offset -= _length * math.floor(offset / _length);
                    if (offset > 0.5f * _length) offset -= _length;
                }
                var side = offset < 0f ? 0 : 1;
                var remaining = math.abs(offset);
                if (_feeders[side] != null || remaining <= HoleReach) continue;
                var feederLength = feeder.Length;
                _feeders[side] = feeder;
                _sides[side].Junction = remaining;
                _sides[side].FeederLength = feederLength;
                _sides[side].FeederFlow = junction.Connection.PointIndex == 0 ? -1f : 1f;
                _feederStarts[side] = ClearStart(spline, feeder, _sides[side]);
                var start = _feederStarts[side];
                var tail = math.floor((SideLength(side) - remaining - 0.5f * _beadSize) / _beadSize) * _beadSize;
                var begin = math.max(tail - (start - MergeGapRows * _beadSize) / BeadSide.Rush, 0f);
                _sides[side].FeederStart = begin;
                _sides[side].FeederCatch = math.max((start - tail - _beadSize + BeadSide.Rush * begin) / (BeadSide.Rush - 1f), begin);
                _sides[side].FeederQueue = tail + _beadSize - start;
                _span = math.max(_span, remaining + _sides[side].FeederQueue + feederLength);
            }
        }

        float ClearStart(SplineContainer spline, SplineContainer feeder, in BeadSide side)
        {
            var clearance = _beadsAcross * _beadSize;
            var rest = 0.5f * _beadSize;
            for (; rest < side.FeederLength; rest += _beadSize)
            {
                var position = feeder.EvaluatePosition(feeder.GetPercent(side.FeederFlow > 0f ? side.FeederLength - rest : rest));
                if (math.distance(position, spline.Project(position).Position) >= clearance) break;
            }
            return rest;
        }

        int LayRows(Bead[] rows)
        {
            var count = 0;
            var half = 0.5f * _beadSize;
            for (byte side = 0; side < Sides; side++)
            {
                var joined = _feeders[side] != null;
                var junction = _sides[side].Junction;
                for (var rest = junction - (joined ? _beadSize : half); rest >= HoleReach; rest -= _beadSize) count = Lay(rows, count, side, BeadLane.Main, rest);
                if (!joined) continue;
                var upstream = SideLength(side) - junction - half;
                for (var rest = 0f; rest <= upstream; rest += _beadSize) count = Lay(rows, count, side, BeadLane.Upstream, rest);
                var feeder = _sides[side].FeederLength - half;
                for (var rest = _feederStarts[side]; rest <= feeder; rest += _beadSize) count = Lay(rows, count, side, BeadLane.Feeder, rest);
            }
            return count;
        }

        static int Lay(Bead[] rows, int count, byte side, BeadLane lane, float rest)
        {
            if (rows != null) rows[count] = new Bead { Rest = rest, Lane = lane, Side = side };
            return count + 1;
        }

        void SortByArrival()
        {
            var arrivals = new float[_rows.Length];
            for (var i = 0; i < arrivals.Length; i++)
            {
                var row = _rows[i];
                var side = _sides[row.Side];
                var arrival = row.Rest;
                if (row.Lane != BeadLane.Main) arrival += side.Junction + (row.Lane == BeadLane.Feeder ? side.FeederQueue : 0f);
                arrivals[i] = row.Side * 2f * _span + arrival;
            }
            Array.Sort(arrivals, _rows);
        }

        public void ResetRound()
        {
            if (!_started) return;
            _round++;
            _travelled = 0f;
            _elapsed = 0f;
            _won = false;
            Arrange(math.hash(new uint2(_seed, _round)));
        }

        void Arrange(uint seed)
        {
            var random = new Random(seed | 1u);
            var colors = _colors.Length;
            for (var i = 0; i <= colors; i++) _colorStarts[i] = 0;
            var color = random.NextInt(colors);
            var run = 0;
            for (var row = 0; row < _rows.Length; row++)
            {
                if (run == 0 || _rows[row].Side != _rows[row - 1].Side)
                {
                    run = random.NextInt(math.min(_minRun, _maxRun), math.max(_minRun, _maxRun) + 1);
                    if (colors > 1) color = (color + 1 + random.NextInt(colors - 1)) % colors;
                }
                run--;
                _rowColors[row] = color;
                _colorStarts[color + 1] += _beadsAcross;
            }
            for (var i = 0; i < colors; i++)
            {
                _colorStarts[i + 1] += _colorStarts[i];
                _cursors[i] = _colorStarts[i];
            }
            for (var row = 0; row < _rows.Length; row++)
            {
                var bead = _rows[row];
                for (var i = 0; i < _beadsAcross; i++)
                {
                    bead.Lateral = (i - 0.5f * (_beadsAcross - 1)) * _beadSize;
                    _beads[_cursors[_rowColors[row]]++] = bead;
                }
            }
        }

        protected override void Run()
        {
            if (!_started) return;
            var dt = Time.deltaTime;
            if (_won) ResetRound();
            else
            {
                _elapsed += dt;
                _travelled += _speed * math.saturate(_elapsed / math.max(_rampTime, MinRampTime)) * dt;
                if (_travelled >= _span)
                {
                    _won = true;
                    _wins++;
                }
            }
            Place();
            Draw();
        }

        void Place()
        {
            var main = Spline.Native;
            new BeadPlaceJob
            {
                Main = main,
                FirstFeeder = _feeders[0] != null ? _feeders[0].Native : main,
                SecondFeeder = _feeders[1] != null ? _feeders[1].Native : main,
                Beads = _beads,
                Matrices = _matrices,
                First = _sides[0],
                Second = _sides[1],
                Hole = _holeDistance,
                HoleRadius = _holeRadius,
                Loop = _closed ? _length : 0f,
                Travelled = _travelled,
                Size = _beadSize,
                FallDepth = _fallDepth
            }.Schedule(_beads.Length, JobBatch).Complete();
        }

        void Draw()
        {
            for (var color = 0; color < _renderParams.Length; color++)
            {
                var end = _colorStarts[color + 1];
                for (var start = _colorStarts[color]; start < end; start += MaxInstancesPerDraw)
                {
                    Graphics.RenderMeshInstanced(_renderParams[color], _beadMesh, 0, _matrices, math.min(MaxInstancesPerDraw, end - start), start);
                }
            }
        }
    }
}
