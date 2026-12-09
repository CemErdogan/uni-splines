using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    public sealed unsafe class SampleBuffer : IDisposable
    {
        const double MinStep = 1e-12;

        NativeList<BakedSample> _samples;
        NativeList<float3> _ups;
        NativeList<float4> _colors;
        NativeList<double> _percents;
        bool _closed;

        public SampleBuffer()
        {
            _samples = new NativeList<BakedSample>(0, Allocator.Persistent);
            _ups = new NativeList<float3>(0, Allocator.Persistent);
            _colors = new NativeList<float4>(0, Allocator.Persistent);
            _percents = new NativeList<double>(0, Allocator.Persistent);
        }

        public ClipRange Clip { get; set; } = ClipRange.Full;

        public bool IsCreated => _samples.IsCreated;

        public int Count => _samples.IsCreated ? _samples.Length : 0;

        public bool Closed => _closed;

        public bool Loops => _closed && Clip.IsFull;

        public float Length => CalculateLength();

        public void Dispose()
        {
            if (!_samples.IsCreated) return;
            _samples.Dispose();
            _ups.Dispose();
            _colors.Dispose();
            _percents.Dispose();
        }

        internal void Clear()
        {
            _samples.Clear();
            _ups.Clear();
            _colors.Clear();
            _percents.Clear();
        }

        internal void CopyFrom(in NativeSpline spline, bool closed)
        {
            var count = spline.SampleCount;
            _samples.ResizeUninitialized(count);
            _ups.ResizeUninitialized(count);
            _colors.ResizeUninitialized(count);
            _percents.ResizeUninitialized(count);
            spline.BakedSamples.CopyTo(_samples.AsArray().AsSpan());
            spline.SampleUps.CopyTo(_ups.AsArray().AsSpan());
            spline.SampleColors.CopyTo(_colors.AsArray().AsSpan());
            spline.SampleParameters.CopyTo(_percents.AsArray().AsSpan());
            _closed = closed;
        }

        public CurveSample GetSample(int index)
        {
            var count = Count;
            if (count == 0) return default;
            index = math.clamp(index, 0, count - 1);
            var sample = Read(index);
            sample.Percent = Clip.Clip(sample.Percent);
            return sample;
        }

        public CurveSample Evaluate(double percent)
        {
            return Count == 0 ? default : View.Evaluate(percent);
        }

        public float3 EvaluatePosition(double percent)
        {
            return Count == 0 ? float3.zero : View.EvaluatePosition(percent);
        }

        public void Evaluate(Span<CurveSample> results, double from = 0.0, double to = 1.0)
        {
            if (Count == 0)
            {
                results.Clear();
                return;
            }
            var view = View;
            fixed (CurveSample* output = results)
            {
                SampleScan.EvaluateRange(view, from, to, output, results.Length);
            }
        }

        public void Evaluate(NativeArray<CurveSample> results, double from = 0.0, double to = 1.0)
        {
            Evaluate(results.AsSpan(), from, to);
        }

        public void EvaluatePositions(Span<float3> positions, double from = 0.0, double to = 1.0)
        {
            if (Count == 0)
            {
                positions.Clear();
                return;
            }
            var view = View;
            fixed (float3* output = positions)
            {
                SampleScan.EvaluatePositionRange(view, from, to, output, positions.Length);
            }
        }

        public void EvaluatePositions(NativeArray<float3> positions, double from = 0.0, double to = 1.0)
        {
            EvaluatePositions(positions.AsSpan(), from, to);
        }

        public int GetClippedSampleCount(out int startIndex, out int endIndex)
        {
            var count = Count;
            if (count < 2)
            {
                startIndex = 0;
                endIndex = 0;
                return count;
            }
            var view = View;
            var clip = Clip;
            startIndex = view.Locate(clip.From, out _);
            endIndex = view.Locate(clip.To, out var weight);
            if (weight > 0f) endIndex++;
            if (clip.Wraps) return math.min(count - startIndex + endIndex + 1, count);
            return math.max(endIndex - startIndex, 0) + 1;
        }

        public void GetSamplingValues(double percent, out int sampleIndex, out double lerp)
        {
            if (Count == 0)
            {
                sampleIndex = 0;
                lerp = 0.0;
                return;
            }
            var view = View;
            sampleIndex = view.Locate(view.Clip.Unclip(view.Wrap(percent)), out var weight);
            lerp = weight;
        }

        public float CalculateLength(double from = 0.0, double to = 1.0)
        {
            if (Count < 2) return 0f;
            return (float)math.abs(ClipDistance(SampleView.Wrap(to, Loops)) - ClipDistance(SampleView.Wrap(from, Loops)));
        }

        public double Travel(double start, float distance, Direction direction = Direction.Forward)
        {
            return Travel(start, distance, out _, direction);
        }

        public double Travel(double start, float distance, out float moved, Direction direction = Direction.Forward)
        {
            start = SampleView.Wrap(start, Loops);
            if (Count < 2)
            {
                moved = 0f;
                return start;
            }
            var length = ClipDistance(1.0);
            var origin = ClipDistance(start);
            var target = origin + (double)distance * (int)direction;
            if (Loops)
            {
                moved = distance;
                if (length > 0.0 && (target < 0.0 || target > length)) target -= math.floor(target / length) * length;
            }
            else
            {
                target = math.clamp(target, 0.0, length);
                moved = (float)((target - origin) * (int)direction);
            }
            return PercentAtClipDistance(target);
        }

        public CurveSample Project(float3 position)
        {
            var count = Count;
            if (count == 0) return default;
            if (count == 1) return GetSample(0);
            var chord = 0;
            var weight = 0f;
            var distanceSq = float.MaxValue;
            var clip = Clip;
            if (clip.Wraps)
            {
                ScanRange(clip.From, 1.0, position, ref chord, ref weight, ref distanceSq);
                ScanRange(0.0, clip.To, position, ref chord, ref weight, ref distanceSq);
            }
            else
            {
                ScanRange(clip.From, clip.To, position, ref chord, ref weight, ref distanceSq);
            }
            var percents = PercentPointer;
            var sample = CurveSample.Lerp(Read(chord), Read(chord + 1), weight);
            sample.Percent = clip.Clip(percents[chord] + (percents[chord + 1] - percents[chord]) * weight);
            return sample;
        }

        void ScanRange(double from, double to, float3 position, ref int chord, ref float weight, ref float distanceSq)
        {
            var first = Locate(from, out var firstWeight);
            var last = Locate(to, out var lastWeight);
            if (last < first) return;
            SampleScan.NearestChord(SamplePointer, first, last, firstWeight, lastWeight, position, ref chord, ref weight, ref distanceSq);
        }

        BakedSample* SamplePointer => _samples.GetUnsafeReadOnlyPtr();

        double* PercentPointer => _percents.GetUnsafeReadOnlyPtr();

        SampleView View => new SampleView
        {
            Samples = SamplePointer,
            Ups = _ups.GetUnsafeReadOnlyPtr(),
            Colors = _colors.GetUnsafeReadOnlyPtr(),
            Percents = PercentPointer,
            Count = Count,
            Clip = Clip.Window,
            Loops = Loops ? (byte)1 : (byte)0
        };

        CurveSample Read(int index)
        {
            return SampleView.Read(SamplePointer, _ups.GetUnsafeReadOnlyPtr(), _colors.GetUnsafeReadOnlyPtr(), PercentPointer, index);
        }

        int Locate(double global, out float weight)
        {
            return SampleView.Locate(PercentPointer, Count, global, out weight);
        }

        double DistanceAt(double global)
        {
            var samples = SamplePointer;
            var index = Locate(global, out var weight);
            double start = samples[index].ForwardDistance.w;
            return start + (samples[index + 1].ForwardDistance.w - start) * weight;
        }

        double TotalDistance => SamplePointer[Count - 1].ForwardDistance.w;

        double ClipDistance(double percent)
        {
            var clip = Clip;
            return clip.Window.Distance(DistanceAt(clip.Unclip(percent)), DistanceAt(clip.From), TotalDistance);
        }

        double PercentAtClipDistance(double distance)
        {
            var clip = Clip;
            var total = TotalDistance;
            var global = DistanceAt(clip.From) + distance;
            if (global > total && (clip.Wraps || Loops)) global -= total;
            var samples = SamplePointer;
            var percents = PercentPointer;
            var low = 0;
            var high = Count - 2;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (samples[middle].ForwardDistance.w <= global) low = middle;
                else high = middle - 1;
            }
            double start = samples[low].ForwardDistance.w;
            var length = samples[low + 1].ForwardDistance.w - start;
            var weight = length > MinStep ? math.saturate((global - start) / length) : 0.0;
            var percent = percents[low] + (percents[low + 1] - percents[low]) * weight;
            return Loops ? percent : clip.Clip(percent);
        }
    }
}
