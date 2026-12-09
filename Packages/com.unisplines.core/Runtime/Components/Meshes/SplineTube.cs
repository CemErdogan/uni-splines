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
        const int ParallelBatch = 16;

        [SerializeField] int _sides = 12;
        [SerializeField] TubeCapMode _capMode = TubeCapMode.None;
        [SerializeField] float _revolve = FullRevolve;
        [SerializeField] float _uvTwist;
        [SerializeField] float _capUVScale = 1f;

        int _ringCount;
        int _stripCount;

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

        TubeCapMode ActiveCapMode => LoopsFully ? TubeCapMode.None : _capMode;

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
            base.OnValidate();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            if (_revolve <= MinRevolve)
            {
                _ringCount = 0;
                _stripCount = 0;
                return default;
            }
            _ringCount = BuildRings(samples, true, true, false, true, out _stripCount);
            var columns = _sides + 1;
            var capRows = CapRows;
            var rows = _ringCount + 2 * capRows;
            var capped = capRows > 0;
            var welded = WeldsLoop(_ringCount);
            return new MeshCounts
            {
                Vertices = rows * columns + (capped ? 2 : 0),
                Indices = _stripCount * _sides * 6 + (capped ? 2 * CapIndexCount() : 0),
                SeamRowWidth = columns,
                SeamRowCount = _revolve >= FullRevolve ? rows : 0,
                LoopRowWidth = welded ? columns : 0
            };
        }

        int CapIndexCount()
        {
            return (CapRows - 1) * _sides * 6 + _sides * 3;
        }

        internal override unsafe JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var revolve = math.radians(_revolve);
            var job = new TubeMeshJob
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
                CapIndexCount = ActiveCapMode == TubeCapMode.None ? 0 : CapIndexCount(),
                BodyIndexCount = _stripCount * _sides * 6
            };
            if (!parallel)
            {
                job.Run();
                return default;
            }
            return job.ScheduleParallel(job.ItemCount, ParallelBatch, default);
        }
    }
}
