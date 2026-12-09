using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Random = Unity.Mathematics.Random;

namespace UniSplines.Samples.Beads
{
    public sealed class BeadSorter : SplineConsumer
    {
        const int JobBatch = 32;
        const int Streams = 2;
        const int MergeGapRows = 2;
        const float MinTime = 1e-3f;
        const float MinBeadSize = 1e-2f;

        [SerializeField] SortTray[] _trays;
        [SerializeField] Mesh _beadMesh;
        [SerializeField] Material[] _colors;
        [SerializeField] float _beadSize = 0.28f;
        [SerializeField] int _beadsAcross = 6;
        [SerializeField] int _rows = 6;
        [SerializeField] int _layers = 3;
        [SerializeField] float _slotEdge = 9f;
        [SerializeField] float _blockHeight = 0.33f;
        [SerializeField] float _lift = 0.05f;
        [SerializeField] float _speed = 5f;
        [SerializeField] float _rampTime = 0.6f;
        [SerializeField] float _meltTime = 0.7f;
        [SerializeField] float _holdTime = 1f;
        [SerializeField] float _gateFade = 0.4f;
        [SerializeField] int _laps = 1;
        [SerializeField] float _spread = 0.45f;
        [SerializeField] float _wander = 0.5f;
        [SerializeField] float _surge = 0.9f;
        [SerializeField] float _flatten = 0.6f;
        [SerializeField] float _loosen = 2f;
        [SerializeField] uint _seed = 11;

        readonly SortStream[] _streams = new SortStream[Streams];
        readonly float[] _clocks = new float[Streams];
        readonly float[] _fused = new float[Streams];
        readonly float[] _ends = new float[Streams];
        readonly float[] _melts = new float[Streams];
        readonly bool[] _active = new bool[Streams];
        readonly Vector3[] _blockTops = new Vector3[Streams];
        NativeArray<SortBead> _beads;
        NativeArray<Matrix4x4> _matrices;
        RenderParams[] _renderParams;
        float _length;
        float _secondStart;
        float _time;
        uint _round;
        bool _started;

        public int BeadCount => _beads.IsCreated ? _beads.Length : 0;

        public NativeArray<Matrix4x4>.ReadOnly Matrices => _matrices.AsReadOnly();

        public uint Round => _round;

        public bool Sorted => (_round & 1u) == 0u;

        public float Length => _length;

        public float Progress(int stream) => _streams[stream].Progress;

        public float End(int stream) => _ends[stream];

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        void Start()
        {
            var road = Spline;
            if (!Application.isPlaying || road == null || road.PointCount < 2) return;
            if (_beadMesh == null || _trays == null || _trays.Length != Streams || _colors == null || _colors.Length != Streams) return;
            for (var i = 0; i < Streams; i++)
            {
                var tray = _trays[i];
                if (tray.Entry == null || tray.Exit == null || tray.Block == null || tray.Surface == null || tray.Renderer == null) return;
            }
            _beadSize = math.max(_beadSize, MinBeadSize);
            _beadsAcross = math.max(_beadsAcross, 1);
            _rows = math.max(_rows, 1);
            _layers = math.max(_layers, 1);
            _length = road.Length;
            var park = _slotEdge - 0.5f * _beadSize;
            var settle = (_rows - 1) * math.max(_spread, 0f);
            var train = _rows * _beadSize + settle;
            for (var i = 0; i < Streams; i++)
            {
                var source = _trays[i];
                var target = _trays[1 - i];
                var join = RoadDistance(road, source.Exit, 1.0);
                var leave = source.Exit.Length - park;
                var run = Wrap(RoadDistance(road, target.Entry, 0.0) - join) + (i == 0 ? math.max(_laps, 0) * _length : 0f);
                var end = leave + run + target.Entry.Length - _slotEdge + (_rows - 0.5f) * _beadSize;
                _streams[i] = new SortStream { Park = park, Leave = leave, Arrive = leave + run, Join = join, End = end };
                _ends[i] = end + settle;
            }
            var behind = Wrap(_streams[1].Join - _streams[0].Join) + train + MergeGapRows * _beadSize;
            _secondStart = _streams[0].Leave + behind - _streams[1].Leave - _speed * _meltTime;
            var perLayer = _rows * _beadsAcross;
            var perStream = perLayer * _layers;
            _beads = new NativeArray<SortBead>(Streams * perStream, Allocator.Persistent);
            _matrices = new NativeArray<Matrix4x4>(_beads.Length, Allocator.Persistent);
            var random = new Random(_seed | 1u);
            for (var i = 0; i < _beads.Length; i++)
            {
                var slot = i % perStream % perLayer;
                _beads[i] = new SortBead
                {
                    Offset = slot / _beadsAcross * _beadSize,
                    Delay = slot / _beadsAcross * math.max(_spread, 0f),
                    Height = i % perStream / perLayer * _beadSize,
                    Phase = random.NextFloat4(0f, 2f * math.PI),
                    Rate = random.NextFloat4(1.2f, 3.4f),
                    Lateral = (slot % _beadsAcross - 0.5f * (_beadsAcross - 1)) * _beadSize,
                    Stream = (byte)(i / perStream)
                };
            }
            _renderParams = new RenderParams[Streams];
            for (var i = 0; i < Streams; i++)
            {
                _renderParams[i] = new RenderParams(_colors[i])
                {
                    layer = gameObject.layer,
                    shadowCastingMode = ShadowCastingMode.On,
                    receiveShadows = true
                };
            }
            _started = true;
            for (var i = 0; i < Streams; i++)
            {
                _melts[i] = -1f;
                _blockTops[i] = _trays[i].Surface.transform.localPosition;
            }
            NextRound();
            for (var i = 0; i < Streams; i++) _trays[i].Renderer.sharedMaterial = _colors[ColorOf(i)];
        }

        void OnDestroy()
        {
            if (_beads.IsCreated) _beads.Dispose();
            if (_matrices.IsCreated) _matrices.Dispose();
        }

        float RoadDistance(SplineContainer road, SplineContainer branch, double percent)
        {
            return (float)road.GetDistance(road.Project(branch.EvaluatePosition(percent)).Percent);
        }

        float Wrap(float distance)
        {
            return distance - _length * math.floor(distance / _length);
        }

        int ColorOf(int stream)
        {
            return (stream + (int)(_round & 1u)) & 1;
        }

        void NextRound()
        {
            _round++;
            for (var i = 0; i < Streams; i++)
            {
                _streams[i].Progress = 0f;
                _clocks[i] = 0f;
                _fused[i] = 0f;
                _active[i] = false;
            }
            _active[0] = true;
            _clocks[0] = -_holdTime;
        }

        protected override void Run()
        {
            if (!_started) return;
            var dt = Time.deltaTime;
            _time += dt;
            if (!_active[1] && _streams[0].Progress >= _secondStart) _active[1] = true;
            for (var i = 0; i < Streams; i++) Advance(i, dt);
            if (_fused[0] >= 1f && _fused[1] >= 1f) NextRound();
            for (var i = 0; i < Streams; i++) Shape(i);
            Place();
            Draw();
        }

        void Advance(int index, float dt)
        {
            if (!_active[index]) return;
            _clocks[index] += dt;
            var moving = _clocks[index] - _meltTime;
            if (moving <= 0f) return;
            var end = _ends[index];
            if (_streams[index].Progress >= end)
            {
                _fused[index] = math.min(_fused[index] + dt / math.max(_meltTime, MinTime), 1f);
                return;
            }
            var progress = _streams[index].Progress + _speed * math.saturate(moving / math.max(_rampTime, MinTime)) * dt;
            _streams[index].Progress = math.min(progress, end);
            if (progress >= end) _trays[1 - index].Renderer.sharedMaterial = _colors[ColorOf(index)];
        }

        void Shape(int index)
        {
            var melt = math.saturate(_clocks[index] / math.max(_meltTime, MinTime)) * (1f - _fused[1 - index]);
            if (melt == _melts[index]) return;
            _melts[index] = melt;
            var tray = _trays[index];
            var level = 1f - math.smoothstep(0.5f, 1f, melt);
            tray.Block.SetWeight(1, math.smoothstep(0f, 0.5f, melt));
            tray.Renderer.enabled = level > 0f;
            if (level > 0f) tray.Surface.transform.localPosition = _blockTops[index] - new Vector3(0f, _blockHeight * (1f - level), 0f);
        }

        void Place()
        {
            new SortPlaceJob
            {
                Road = Spline.Native,
                FirstExit = _trays[0].Exit.Native,
                FirstEntry = _trays[0].Entry.Native,
                SecondExit = _trays[1].Exit.Native,
                SecondEntry = _trays[1].Entry.Native,
                Beads = _beads,
                Matrices = _matrices,
                First = _streams[0],
                Second = _streams[1],
                Loop = _length,
                GateFade = math.max(_gateFade, MinBeadSize),
                Loosen = math.max(_loosen, MinBeadSize),
                Time = _time,
                Wander = _wander,
                Surge = _surge,
                Flatten = _flatten,
                Size = _beadSize,
                Lift = _lift
            }.Schedule(_beads.Length, JobBatch).Complete();
        }

        void Draw()
        {
            var perStream = _beads.Length / Streams;
            for (var i = 0; i < Streams; i++)
            {
                Graphics.RenderMeshInstanced(_renderParams[ColorOf(i)], _beadMesh, 0, _matrices, perStream, i * perStream);
            }
        }
    }
}
