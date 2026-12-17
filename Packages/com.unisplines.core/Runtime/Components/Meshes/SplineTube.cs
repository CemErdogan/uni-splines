using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Tube")]
    public sealed class SplineTube : SplineMeshGenerator
    {
        const int MinSides = 3;
        const int MaxSides = 4096;
        const float MinRevolve = 0f;
        const float FullRevolve = 360f;

        [SerializeField] int _sides = 12;
        [SerializeField] TubeCapMode _capMode = TubeCapMode.None;
        [SerializeField] float _revolve = FullRevolve;
        [SerializeField] float _uvTwist;
        [SerializeField] float _capUVScale = 1f;
        [SerializeField] double _gapFrom;
        [SerializeField] double _gapTo;

        int _ringCount;
        int _stripCount;
        int4 _capRings;
        int _capCount;

        public int Sides
        {
            get => _sides;
            set => SetValue(ref _sides, math.clamp(value, MinSides, MaxSides));
        }

        public TubeCapMode CapMode
        {
            get => _capMode;
            set
            {
                if (_capMode == value) return;
                _capMode = value;
                Rebuild();
            }
        }

        public float Revolve
        {
            get => _revolve;
            set => SetValue(ref _revolve, math.clamp(value, MinRevolve, FullRevolve));
        }

        public float UVTwist
        {
            get => _uvTwist;
            set => SetValue(ref _uvTwist, value);
        }

        public float CapUVScale
        {
            get => _capUVScale;
            set => SetValue(ref _capUVScale, value);
        }

        public double GapFrom
        {
            get => _gapFrom;
            set => SetGap(value, _gapTo);
        }

        public double GapTo
        {
            get => _gapTo;
            set => SetGap(_gapFrom, value);
        }

        public void SetGap(double from, double to)
        {
            from = math.clamp(from, 0.0, 1.0);
            to = math.clamp(to, 0.0, 1.0);
            if (from == _gapFrom && to == _gapTo) return;
            _gapFrom = from;
            _gapTo = to;
            Rebuild();
        }

        bool Gapped => _gapFrom < _gapTo;

        internal override bool WritesBounds => true;

        TubeCapMode ActiveCapMode => LoopsFully && !Gapped ? TubeCapMode.None : _capMode;

        public int CapRows
        {
            get
            {
                var mode = ActiveCapMode;
                return mode == TubeCapMode.Round ? math.max(2, (_sides + 3) / 4) : mode == TubeCapMode.Flat ? 1 : 0;
            }
        }

        protected override void OnValidate()
        {
            _sides = math.clamp(_sides, MinSides, MaxSides);
            _revolve = math.clamp(_revolve, MinRevolve, FullRevolve);
            _gapFrom = math.clamp(_gapFrom, 0.0, 1.0);
            _gapTo = math.clamp(_gapTo, 0.0, 1.0);
            base.OnValidate();
        }

        internal override unsafe MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            if (_revolve <= MinRevolve)
            {
                _ringCount = 0;
                _stripCount = 0;
                return default;
            }
            _ringCount = BuildRings(samples, true, true, false, true, out _stripCount);
            var gapped = Gapped;
            var head = _ringCount;
            if (gapped)
            {
                TubeGap.Cut(RingList, (float)_gapFrom, (float)_gapTo, out head, out _stripCount);
                _ringCount = RingList->Length;
                if (_stripCount == 0) return default;
            }
            var capRows = CapRows;
            PlaceCaps(head, gapped && LoopsFully, capRows > 0);
            if (gapped) SquareCapRings();
            var columns = _sides + 1;
            var rows = _ringCount + _capCount * capRows;
            var welded = !gapped && WeldsLoop(_ringCount);
            return new MeshCounts
            {
                Vertices = rows * columns + _capCount,
                Indices = _stripCount * _sides * 6 + _capCount * CapIndexCount(),
                SeamRowWidth = columns,
                SeamRowCount = _revolve >= FullRevolve ? rows : 0,
                LoopRowWidth = welded ? columns : 0
            };
        }

        void PlaceCaps(int head, bool joined, bool capped)
        {
            var last = _ringCount - 1;
            _capCount = 0;
            if (!capped) return;
            if (joined && head > 0 && head <= last)
            {
                _capRings = new int4(head, head - 1, 0, 0);
                _capCount = 2;
                return;
            }
            if (head > 0)
            {
                _capRings[_capCount++] = 0;
                _capRings[_capCount++] = head - 1;
            }
            if (head <= last)
            {
                _capRings[_capCount++] = head;
                _capRings[_capCount++] = last;
            }
        }

        unsafe void SquareCapRings()
        {
            var rings = RingPointer;
            for (var k = 0; k < _capCount; k++)
            {
                rings[_capRings[k]].Miter = float3.zero;
                rings[_capRings[k]].MiterLimit = 0f;
            }
        }

        int CapIndexCount()
        {
            return (CapRows - 1) * _sides * 6 + _sides * 3;
        }

        internal override unsafe JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var job = CreateJob(target);
            if (!parallel)
            {
                TubeMeshJob.RunDirect(&job);
                return default;
            }
            return job.ScheduleParallel(job.ChunkCount, 1, default);
        }

        internal unsafe TubeMeshJob CreateJob(in MeshTarget target)
        {
            var revolve = math.radians(_revolve);
            return new TubeMeshJob
            {
                Rings = RingPointer,
                Target = target,
                RingCount = _ringCount,
                Sides = _sides,
                StartAngle = -0.5f * math.PI - 0.5f * revolve,
                Revolve = revolve,
                UVTwist = _uvTwist,
                CapUVScale = _capUVScale,
                CapMode = ActiveCapMode,
                CapRows = CapRows,
                CapIndexCount = _capCount == 0 ? 0 : CapIndexCount(),
                BodyIndexCount = _stripCount * _sides * 6,
                CapRings = _capRings,
                CapCount = _capCount
            };
        }
    }
}
