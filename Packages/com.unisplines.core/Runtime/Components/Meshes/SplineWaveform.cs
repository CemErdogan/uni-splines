using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Waveform")]
    public sealed unsafe class SplineWaveform : SplineMeshGenerator
    {
        const int MinSlices = 1;

        [SerializeField] WaveformAxis _axis = WaveformAxis.Y;
        [SerializeField] bool _symmetry;
        [SerializeField] int _slices = 1;
        [SerializeField] WaveformUVWrap _uvWrap = WaveformUVWrap.Clamp;

        public WaveformAxis Axis
        {
            get => _axis;
            set
            {
                if (_axis == value) return;
                _axis = value;
                Rebuild();
            }
        }

        public bool Symmetry
        {
            get => _symmetry;
            set => SetValue(ref _symmetry, value);
        }

        public int Slices
        {
            get => _slices;
            set => SetValue(ref _slices, math.max(value, MinSlices));
        }

        public WaveformUVWrap UVWrap
        {
            get => _uvWrap;
            set
            {
                if (_uvWrap == value) return;
                _uvWrap = value;
                Rebuild();
            }
        }

        public float3 WorldAxis
        {
            get
            {
                var local = _axis == WaveformAxis.X ? Vector3.right : _axis == WaveformAxis.Y ? Vector3.up : Vector3.forward;
                return math.normalizesafe((float3)transform.TransformDirection(local), new float3(0f, 1f, 0f));
            }
        }

        protected override void OnValidate()
        {
            _slices = math.max(_slices, MinSlices);
            base.OnValidate();
        }

        int _ringCount;

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            _ringCount = BuildRings(samples, true, false, false, false, out var strips);
            return new MeshCounts
            {
                Vertices = _ringCount * (_slices + 1),
                Indices = strips * _slices * 6,
                DynamicIndexCount = true
            };
        }

        internal override JobHandle Generate(in MeshTarget target, bool parallel)
        {
            CreateJob(target).Run();
            return default;
        }

        internal WaveformMeshJob CreateJob(in MeshTarget target)
        {
            return new WaveformMeshJob
            {
                Rings = RingPointer,
                Target = target,
                Origin = transform.position,
                Axis = WorldAxis,
                Count = _ringCount,
                Slices = _slices,
                Wrap = _uvWrap,
                Symmetry = _symmetry
            };
        }
    }
}
