using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    public unsafe partial struct NativeSpline : IDisposable
    {
        [NativeDisableUnsafePtrRestriction]
        SplineData* _data;

        const int DefaultSampleRate = 10;
        const float DefaultAdaptiveAngle = 5f;
        const float MinAdaptiveAngle = 0.01f;
        const float MaxAdaptiveAngle = 180f;

        public NativeSpline(AllocatorManager.AllocatorHandle allocator)
        {
            _data = AllocatorManager.Allocate<SplineData>(allocator);
            *_data = new SplineData
            {
                Points = new UnsafeList<ControlPoint>(0, allocator),
                Segments = new UnsafeList<CubicSegment>(0, allocator),
                Attributes = new UnsafeList<SegmentAttributes>(0, allocator),
                RigidSegments = new UnsafeList<CubicSegment>(0, allocator),
                RigidAttributes = new UnsafeList<SegmentAttributes>(0, allocator),
                Arcs = new UnsafeList<SegmentArc>(0, allocator),
                DirectionThresholds = new UnsafeList<float>(0, allocator),
                Boxes = new UnsafeList<SegmentBox>(0, allocator),
                BlockBoxes = new UnsafeList<SegmentBox>(0, allocator),
                Distances = new UnsafeList<double>(1, allocator),
                Buckets = new UnsafeList<int>(1, allocator),
                ValueEase = new UnsafeList<float>(0, allocator),
                NormalEase = new UnsafeList<float>(0, allocator),
                Samples = new UnsafeList<BakedSample>(0, allocator),
                SampleUps = new UnsafeList<float3>(0, allocator),
                RigidSamples = new UnsafeList<BakedSample>(0, allocator),
                RigidSampleUps = new UnsafeList<float3>(0, allocator),
                SampleColors = new UnsafeList<float4>(0, allocator),
                SampleParameters = new UnsafeList<double>(0, allocator),
                SampleLocalDistances = new UnsafeList<float>(0, allocator),
                SegmentSampleStarts = new UnsafeList<int>(0, allocator),
                Frames = new UnsafeList<SegmentFrame>(0, allocator),
                RigidFrames = new UnsafeList<SegmentFrame>(0, allocator),
                Allocator = allocator,
                LocalToWorld = float4x4.identity,
                Transform = TransformParts.Identity,
                ShapeFallbackForward = new float3(0f, 0f, 1f),
                ShapePlaneUp = new float3(0f, 0f, -1f),
                WorldFallbackForward = new float3(0f, 0f, 1f),
                WorldPlaneUp = new float3(0f, 0f, -1f),
                Type = SplineType.CatmullRom,
                KnotParameterization = 0.5f,
                SampleRate = DefaultSampleRate,
                AdaptiveAngle = DefaultAdaptiveAngle,
                BakeSamples = true,
                InverseCells = true
            };
            _data->Distances.Add(0.0);
            _data->Buckets.Add(0);
            _data->ClearDirty();
        }

        public bool IsCreated => _data != null;

        internal SplineData* Data => _data;

        public void Dispose()
        {
            if (_data == null) return;
            var allocator = _data->Allocator;
            _data->Points.Dispose();
            _data->Segments.Dispose();
            _data->Attributes.Dispose();
            _data->RigidSegments.Dispose();
            _data->RigidAttributes.Dispose();
            _data->Arcs.Dispose();
            _data->DirectionThresholds.Dispose();
            _data->Boxes.Dispose();
            _data->BlockBoxes.Dispose();
            _data->Distances.Dispose();
            _data->Buckets.Dispose();
            _data->ValueEase.Dispose();
            _data->NormalEase.Dispose();
            _data->Samples.Dispose();
            _data->SampleUps.Dispose();
            _data->RigidSamples.Dispose();
            _data->RigidSampleUps.Dispose();
            _data->SampleColors.Dispose();
            _data->SampleParameters.Dispose();
            _data->SampleLocalDistances.Dispose();
            _data->SegmentSampleStarts.Dispose();
            _data->Frames.Dispose();
            _data->RigidFrames.Dispose();
            AllocatorManager.Free(allocator, _data);
            _data = null;
        }

        public uint Version => _data->Version;

        public int PointCount => _data->Points.Length;

        public int SegmentCount => _data->Segments.Length;

        public ReadOnlySpan<ControlPoint> Points => new ReadOnlySpan<ControlPoint>(_data->Points.Ptr, _data->Points.Length);

        public ReadOnlySpan<CubicSegment> Segments => new ReadOnlySpan<CubicSegment>(_data->WorldSegments, _data->Segments.Length);

        internal ReadOnlySpan<SegmentAttributes> Attributes => new ReadOnlySpan<SegmentAttributes>(_data->WorldAttributes, _data->Attributes.Length);

        public ReadOnlySpan<SegmentArc> Arcs => new ReadOnlySpan<SegmentArc>(_data->Arcs.Ptr, _data->Arcs.Length);

        public ReadOnlySpan<double> SegmentDistances => new ReadOnlySpan<double>(_data->Distances.Ptr, _data->Distances.Length);

        public float Length => (float)SplineLocator.TotalLength(_data);

        public int SampleCount => _data->Samples.Length;

        public ReadOnlySpan<BakedSample> BakedSamples => new ReadOnlySpan<BakedSample>(_data->WorldSamples, _data->Samples.Length);

        public ReadOnlySpan<float3> SampleUps => new ReadOnlySpan<float3>(_data->WorldSampleUps, _data->Samples.Length);

        public ReadOnlySpan<float4> SampleColors => new ReadOnlySpan<float4>(_data->SampleColors.Ptr, _data->SampleColors.Length);

        public ReadOnlySpan<double> SampleParameters => new ReadOnlySpan<double>(_data->SampleParameters.Ptr, _data->SampleParameters.Length);

        internal ReadOnlySpan<int> SegmentSampleStarts => new ReadOnlySpan<int>(_data->SegmentSampleStarts.Ptr, _data->SegmentSampleStarts.Length);

        public float4x4 LocalToWorld => _data->LocalToWorld;

        public void SetTransform(in float4x4 localToWorld)
        {
            ref var current = ref _data->LocalToWorld;
            if (SplineMath.Same(current, localToWorld)) return;
            current = localToWorld;
            _data->TransformChanged = true;
        }

        public int SampleRate
        {
            get => _data->SampleRate;
            set
            {
                value = math.max(value, 1);
                if (_data->SampleRate == value) return;
                _data->SampleRate = value;
                _data->OutputChanged = true;
            }
        }

        public float AdaptiveAngle
        {
            get => _data->AdaptiveAngle;
            set
            {
                value = math.clamp(value, MinAdaptiveAngle, MaxAdaptiveAngle);
                if (_data->AdaptiveAngle == value) return;
                _data->AdaptiveAngle = value;
                _data->OutputChanged = true;
            }
        }

        public bool BakeSamples
        {
            get => _data->BakeSamples;
            set
            {
                if (_data->BakeSamples == value) return;
                _data->BakeSamples = value;
                _data->OutputChanged = true;
                if (value) return;
                ReleaseSamples();
            }
        }

        void ReleaseSamples()
        {
            _data->Samples.Clear();
            _data->Samples.TrimExcess();
            _data->SampleUps.Clear();
            _data->SampleUps.TrimExcess();
            _data->RigidSamples.Clear();
            _data->RigidSamples.TrimExcess();
            _data->RigidSampleUps.Clear();
            _data->RigidSampleUps.TrimExcess();
            _data->SampleColors.Clear();
            _data->SampleColors.TrimExcess();
            _data->SampleParameters.Clear();
            _data->SampleParameters.TrimExcess();
            _data->SampleLocalDistances.Clear();
            _data->SampleLocalDistances.TrimExcess();
            _data->SegmentSampleStarts.Clear();
            _data->SegmentSampleStarts.TrimExcess();
        }

        public SampleMode SampleMode
        {
            get => _data->SampleMode;
            set
            {
                if (_data->SampleMode == value) return;
                _data->SampleMode = value;
                _data->OutputChanged = true;
            }
        }

        internal bool InverseCells
        {
            get => _data->InverseCells;
            set => _data->InverseCells = value;
        }

        internal bool MissingCells => _data->MissingCells;

        internal bool CellsDemanded => _data->CellsDemanded != 0;

        internal void FillMissingCells()
        {
            SplineBuilder.FillMissingCells(_data);
        }

        public bool RefineArcLength
        {
            get => _data->RefineArcLength;
            set
            {
                if (_data->RefineArcLength == value) return;
                _data->RefineArcLength = value;
                _data->OutputChanged = true;
            }
        }

        public FrameMode FrameMode
        {
            get => _data->FrameMode;
            set
            {
                if (_data->FrameMode == value) return;
                _data->FrameMode = value;
                _data->AllDirty = true;
                FrameTransport.Reserve(_data, _data->Segments.Length);
            }
        }

        public SplineType Type
        {
            get => _data->Type;
            set
            {
                if (_data->Type == value) return;
                _data->Type = value;
                _data->AllDirty = true;
            }
        }

        public bool Closed
        {
            get => _data->Closed;
            set
            {
                if (_data->Closed == value) return;
                _data->Closed = value;
                _data->AllDirty = true;
            }
        }

        public float KnotParameterization
        {
            get => _data->KnotParameterization;
            set
            {
                value = math.saturate(value);
                if (_data->KnotParameterization == value) return;
                _data->KnotParameterization = value;
                _data->AllDirty = true;
            }
        }

        public bool LinearAverageDirection
        {
            get => _data->LinearAverageDirection;
            set
            {
                if (_data->LinearAverageDirection == value) return;
                _data->LinearAverageDirection = value;
                _data->AllDirty = true;
            }
        }

        public bool Is2D
        {
            get => _data->Is2D;
            set
            {
                if (_data->Is2D == value) return;
                _data->Is2D = value;
                _data->AllDirty = true;
            }
        }

        public void SetPoints(ReadOnlySpan<ControlPoint> points)
        {
            _data->Points.Resize(points.Length, NativeArrayOptions.UninitializedMemory);
            fixed (ControlPoint* source = points)
            {
                UnsafeUtility.MemCpy(_data->Points.Ptr, source, (long)points.Length * sizeof(ControlPoint));
            }
            _data->AllDirty = true;
        }

        public void SetPoint(int index, in ControlPoint point)
        {
            if ((uint)index >= (uint)_data->Points.Length) return;
            ref var current = ref _data->Points.ElementAt(index);
            if (current.Equals(point)) return;
            current = point;
            _data->MarkPointDirty(index);
        }

        public void InsertPoint(int index, in ControlPoint point)
        {
            SplineEditing.InsertPoint(_data, math.clamp(index, 0, _data->Points.Length), point);
        }

        public void RemovePoint(int index)
        {
            if ((uint)index >= (uint)_data->Points.Length) return;
            SplineEditing.RemovePoint(_data, index);
        }

        public ControlPoint GetPointWorld(int index)
        {
            var count = _data->Points.Length;
            var point = count == 0 ? new ControlPoint(float3.zero) : _data->Points.Ptr[math.clamp(index, 0, count - 1)];
            PointTransform.ToWorld(_data->LocalToWorld, &point, 1);
            return point;
        }

        public void SetPointWorld(int index, in ControlPoint point)
        {
            if ((uint)index >= (uint)_data->Points.Length) return;
            var local = point;
            PointTransform.ToLocal(_data->LocalToWorld, &local, 1);
            SetPoint(index, local);
        }

        public void SetValueEase(ReadOnlySpan<float> table)
        {
            CopyTable(ref _data->ValueEase, table);
        }

        public void SetNormalEase(ReadOnlySpan<float> table)
        {
            CopyTable(ref _data->NormalEase, table);
        }

        void CopyTable(ref UnsafeList<float> destination, ReadOnlySpan<float> table)
        {
            fixed (float* source = table)
            {
                var bytes = (long)table.Length * sizeof(float);
                if (destination.Length == table.Length && (bytes == 0 || UnsafeUtility.MemCmp(destination.Ptr, source, bytes) == 0)) return;
                destination.Resize(table.Length, NativeArrayOptions.UninitializedMemory);
                UnsafeUtility.MemCpy(destination.Ptr, source, bytes);
            }
            _data->OutputChanged = true;
        }

        public bool Rebuild()
        {
            var version = _data->Version;
            SplineBuilder.Rebuild(_data);
            return _data->Version != version;
        }

        public void Evaluate(double t, out CurveSample sample)
        {
            SplineEvaluator.Evaluate(_data, t, out sample);
        }

        public CurveSample Evaluate(double t)
        {
            SplineEvaluator.Evaluate(_data, t, out var sample);
            return sample;
        }

        public float3 EvaluatePosition(double t)
        {
            SplineEvaluator.EvaluatePosition(_data, t, out var position);
            return position;
        }

        public CurveSample EvaluateAtPoint(int pointIndex)
        {
            SplineEvaluator.EvaluateAtPoint(_data, pointIndex, out var sample);
            return sample;
        }

        public void Evaluate(double* t, CurveSample* samples, int count)
        {
            SplineEvaluator.EvaluateBatch(_data, t, samples, count);
        }

        public void Evaluate(ReadOnlySpan<double> t, Span<CurveSample> samples)
        {
            fixed (double* input = t)
            fixed (CurveSample* output = samples)
            {
                SplineEvaluator.EvaluateBatch(_data, input, output, math.min(t.Length, samples.Length));
            }
        }

        public void Evaluate(NativeArray<double> t, NativeArray<CurveSample> samples)
        {
            Evaluate(t.AsReadOnlySpan(), samples.AsSpan());
        }

        public void EvaluatePositions(double* t, float3* positions, int count)
        {
            SplineEvaluator.EvaluatePositionBatch(_data, t, positions, count);
        }

        public void EvaluatePositions(ReadOnlySpan<double> t, Span<float3> positions)
        {
            fixed (double* input = t)
            fixed (float3* output = positions)
            {
                SplineEvaluator.EvaluatePositionBatch(_data, input, output, math.min(t.Length, positions.Length));
            }
        }

        public void EvaluatePositions(NativeArray<double> t, NativeArray<float3> positions)
        {
            EvaluatePositions(t.AsReadOnlySpan(), positions.AsSpan());
        }

        public void GetSample(int index, out CurveSample sample)
        {
            var count = _data->Samples.Length;
            if (count == 0)
            {
                SplineEvaluator.Evaluate(_data, 0.0, out sample);
                return;
            }
            sample = SplineCache.ReadSample(_data, math.clamp(index, 0, count - 1));
        }

        public float3 EvaluateCachedPosition(double t)
        {
            SplineCache.EvaluateCachedPosition(_data, t, out var position);
            return position;
        }

        public void EvaluateCachedPositions(double* t, float3* positions, int count)
        {
            SplineCache.EvaluateCachedPositionBatch(_data, t, positions, count);
        }

        public void EvaluateCachedPositions(ReadOnlySpan<double> t, Span<float3> positions)
        {
            fixed (double* input = t)
            fixed (float3* output = positions)
            {
                SplineCache.EvaluateCachedPositionBatch(_data, input, output, math.min(t.Length, positions.Length));
            }
        }

        public void EvaluateCachedPositions(NativeArray<double> t, NativeArray<float3> positions)
        {
            EvaluateCachedPositions(t.AsReadOnlySpan(), positions.AsSpan());
        }

        public void EvaluateCached(double t, out CurveSample sample)
        {
            SplineCache.EvaluateCached(_data, t, out sample);
        }

        public CurveSample EvaluateCached(double t)
        {
            SplineCache.EvaluateCached(_data, t, out var sample);
            return sample;
        }

        public void EvaluateCached(double* t, CurveSample* samples, int count)
        {
            SplineCache.EvaluateCachedBatch(_data, t, samples, count);
        }

        public void EvaluateCached(ReadOnlySpan<double> t, Span<CurveSample> samples)
        {
            fixed (double* input = t)
            fixed (CurveSample* output = samples)
            {
                SplineCache.EvaluateCachedBatch(_data, input, output, math.min(t.Length, samples.Length));
            }
        }

        public void EvaluateCached(NativeArray<double> t, NativeArray<CurveSample> samples)
        {
            EvaluateCached(t.AsReadOnlySpan(), samples.AsSpan());
        }

        public void EvaluateUniform(double from, double to, CurveSample* samples, int count)
        {
            SplineEvaluator.EvaluateUniformBatch(_data, from, to, samples, count);
        }

        public void EvaluateUniform(double from, double to, Span<CurveSample> samples)
        {
            fixed (CurveSample* output = samples)
            {
                SplineEvaluator.EvaluateUniformBatch(_data, from, to, output, samples.Length);
            }
        }

        public void EvaluateUniform(double from, double to, NativeArray<CurveSample> samples)
        {
            EvaluateUniform(from, to, samples.AsSpan());
        }

        public float CalculateLength(double from = 0.0, double to = 1.0)
        {
            SplineDistance.CalculateLength(_data, from, to, out var length);
            return length;
        }

        public double GetDistance(double percent)
        {
            SplineDistance.GetDistance(_data, percent, out var distance);
            return distance;
        }

        public double GetPercent(double distance)
        {
            SplineDistance.GetPercent(_data, distance, out var percent);
            return percent;
        }

        public double Travel(double start, float distance, out float moved)
        {
            SplineDistance.Travel(_data, start, distance, out var percent, out moved);
            return percent;
        }

        public double Travel(double start, float distance)
        {
            SplineDistance.Travel(_data, start, distance, out var percent, out _);
            return percent;
        }

        public void GetPercents(double* distances, double* percents, int count)
        {
            SplineDistance.GetPercentBatch(_data, distances, percents, count);
        }

        public void GetPercents(ReadOnlySpan<double> distances, Span<double> percents)
        {
            fixed (double* input = distances)
            fixed (double* output = percents)
            {
                SplineDistance.GetPercentBatch(_data, input, output, math.min(distances.Length, percents.Length));
            }
        }

        public void GetPercents(NativeArray<double> distances, NativeArray<double> percents)
        {
            GetPercents(distances.AsReadOnlySpan(), percents.AsSpan());
        }

        public void EvaluateAtDistance(double* distances, CurveSample* samples, int count)
        {
            SplineEvaluator.EvaluateAtDistanceBatch(_data, distances, samples, count);
        }

        public void EvaluateAtDistance(ReadOnlySpan<double> distances, Span<CurveSample> samples)
        {
            fixed (double* input = distances)
            fixed (CurveSample* output = samples)
            {
                SplineEvaluator.EvaluateAtDistanceBatch(_data, input, output, math.min(distances.Length, samples.Length));
            }
        }

        public void EvaluateAtDistance(NativeArray<double> distances, NativeArray<CurveSample> samples)
        {
            EvaluateAtDistance(distances.AsReadOnlySpan(), samples.AsSpan());
        }

        public void EvaluatePositionsAtDistance(double* distances, float3* positions, int count)
        {
            SplineEvaluator.EvaluatePositionAtDistanceBatch(_data, distances, positions, count);
        }

        public void EvaluatePositionsAtDistance(ReadOnlySpan<double> distances, Span<float3> positions)
        {
            fixed (double* input = distances)
            fixed (float3* output = positions)
            {
                SplineEvaluator.EvaluatePositionAtDistanceBatch(_data, input, output, math.min(distances.Length, positions.Length));
            }
        }

        public void EvaluatePositionsAtDistance(NativeArray<double> distances, NativeArray<float3> positions)
        {
            EvaluatePositionsAtDistance(distances.AsReadOnlySpan(), positions.AsSpan());
        }
    }
}
