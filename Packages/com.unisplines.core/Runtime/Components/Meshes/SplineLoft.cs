using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Loft")]
    public sealed unsafe class SplineLoft : SplineMeshGenerator
    {
        const int ParallelBatch = 16;

        [SerializeField] List<SplineContainer> _rails = new List<SplineContainer>();
        [SerializeField] int _subdivisions = 4;
        [SerializeField] LoftInterpolation _interpolation = LoftInterpolation.CatmullRom;
        [SerializeField] bool _automaticNormals = true;
        [SerializeField] bool _separateMaterialIds;

        NativeList<CurveSample> _railSamples;
        NativeList<float3> _positions;
        NativeList<float3> _ups;
        NativeList<float4> _colors;
        NativeList<float> _across;
        NativeList<uint> _railVersions;
        int _railCount;
        int _columns;
        int _rows;

        public int RailCount => _rails.Count;

        public SplineContainer GetRail(int index)
        {
            return (uint)index < (uint)_rails.Count ? _rails[index] : null;
        }

        public void AddRail(SplineContainer rail)
        {
            _rails.Add(rail);
            Rebuild();
        }

        public void SetRail(int index, SplineContainer rail)
        {
            if ((uint)index >= (uint)_rails.Count || ReferenceEquals(_rails[index], rail)) return;
            _rails[index] = rail;
            Rebuild();
        }

        public void RemoveRail(int index)
        {
            if ((uint)index >= (uint)_rails.Count) return;
            _rails.RemoveAt(index);
            Rebuild();
        }

        public int Subdivisions
        {
            get => _subdivisions;
            set => SetValue(ref _subdivisions, math.max(value, 0));
        }

        public LoftInterpolation Interpolation
        {
            get => _interpolation;
            set
            {
                if (_interpolation == value) return;
                _interpolation = value;
                Rebuild();
            }
        }

        public bool AutomaticNormals
        {
            get => _automaticNormals;
            set => SetValue(ref _automaticNormals, value);
        }

        public bool SeparateMaterialIds
        {
            get => _separateMaterialIds;
            set => SetValue(ref _separateMaterialIds, value);
        }

        public int RowCount => _rows;

        public int ColumnCount => _columns;

        internal override bool InputsChanged
        {
            get
            {
                if (!_railVersions.IsCreated) return false;
                var used = 0;
                for (var i = 0; i < _rails.Count; i++)
                {
                    var rail = _rails[i];
                    if (rail == null) continue;
                    if (used >= _railVersions.Length || _railVersions[used] != rail.CurrentVersion) return true;
                    used++;
                }
                return used != _railVersions.Length;
            }
        }

        internal override void SyncInputs()
        {
            _railVersions.Clear();
            for (var i = 0; i < _rails.Count; i++)
            {
                if (_rails[i] != null) _railVersions.Add(_rails[i].CurrentVersion);
            }
        }

        protected override void OnEnable()
        {
            _railSamples = new NativeList<CurveSample>(0, Allocator.Persistent);
            _positions = new NativeList<float3>(0, Allocator.Persistent);
            _ups = new NativeList<float3>(0, Allocator.Persistent);
            _colors = new NativeList<float4>(0, Allocator.Persistent);
            _across = new NativeList<float>(0, Allocator.Persistent);
            _railVersions = new NativeList<uint>(0, Allocator.Persistent);
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (_railSamples.IsCreated) _railSamples.Dispose();
            if (_positions.IsCreated) _positions.Dispose();
            if (_ups.IsCreated) _ups.Dispose();
            if (_colors.IsCreated) _colors.Dispose();
            if (_across.IsCreated) _across.Dispose();
            if (_railVersions.IsCreated) _railVersions.Dispose();
        }

        protected override void OnValidate()
        {
            _subdivisions = math.max(_subdivisions, 0);
            if (_rails == null) _rails = new List<SplineContainer>();
            base.OnValidate();
        }

        internal override MeshCounts Prepare(NativeArray<CurveSample> samples)
        {
            _columns = samples.Length;
            var valid = 0;
            for (var i = 0; i < _rails.Count; i++)
            {
                if (_rails[i] != null && _rails[i].PointCount >= 2) valid++;
            }
            _railCount = 1 + valid;
            _rows = 0;
            if (_railCount < 2 || _columns < 2) return default;
            _railSamples.ResizeUninitialized(_railCount * _columns);
            EvaluateUniform(0.0, 1.0, _railSamples.AsArray().GetSubArray(0, _columns));
            var slot = 1;
            for (var i = 0; i < _rails.Count; i++)
            {
                var rail = _rails[i];
                if (rail == null || rail.PointCount < 2) continue;
                rail.EvaluateUniform(0.0, 1.0, _railSamples.AsArray().GetSubArray(slot * _columns, _columns));
                slot++;
            }
            _rows = (_railCount - 1) * (_subdivisions + 1) + 1;
            var vertices = _rows * _columns;
            _positions.ResizeUninitialized(vertices);
            _ups.ResizeUninitialized(vertices);
            _colors.ResizeUninitialized(vertices);
            _across.ResizeUninitialized(vertices);
            var stripIndices = (_subdivisions + 1) * (_columns - 1) * 6;
            if (_separateMaterialIds)
            {
                SubMeshStarts.Clear();
                for (var strip = 0; strip < _railCount - 1; strip++) SubMeshStarts.Add(strip * stripIndices);
            }
            return new MeshCounts
            {
                Vertices = vertices,
                Indices = (_rows - 1) * (_columns - 1) * 6
            };
        }

        internal override JobHandle Generate(in MeshTarget target, bool parallel)
        {
            var positions = new LoftPositionJob
            {
                Rails = _railSamples.GetUnsafePtr(),
                Positions = _positions.GetUnsafePtr(),
                Ups = _ups.GetUnsafePtr(),
                Colors = _colors.GetUnsafePtr(),
                Across = _across.GetUnsafePtr(),
                RailCount = _railCount,
                Columns = _columns,
                Rows = _rows,
                Subdivisions = _subdivisions,
                Interpolation = _interpolation
            };
            var surface = CreateSurfaceJob(target);
            if (!parallel)
            {
                positions.Run();
                surface.Run();
                return default;
            }
            var placed = positions.ScheduleParallel(_columns, ParallelBatch, default);
            return surface.ScheduleParallel(_rows, 4, placed);
        }

        internal LoftSurfaceJob CreateSurfaceJob(in MeshTarget target)
        {
            var color = Color;
            return new LoftSurfaceJob
            {
                Positions = _positions.GetUnsafePtr(),
                Ups = _ups.GetUnsafePtr(),
                Colors = _colors.GetUnsafePtr(),
                Across = _across.GetUnsafePtr(),
                Target = target,
                Color = new float4(color.r, color.g, color.b, color.a),
                Columns = _columns,
                Rows = _rows,
                AutomaticNormals = _automaticNormals,
                Uniform = UVMode == UVMode.UniformClip || UVMode == UVMode.UniformClamp
            };
        }
    }
}
