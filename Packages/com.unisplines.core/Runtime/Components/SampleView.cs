using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    unsafe struct SampleView
    {
        const double MinStep = 1e-12;

        public BakedSample* Samples;
        public float3* Ups;
        public float4* Colors;
        public double* Percents;
        public int Count;
        public ParameterWindow Clip;
        public byte Loops;

        public double Wrap(double percent)
        {
            return Wrap(percent, Loops != 0);
        }

        public static double Wrap(double percent, bool loops)
        {
            if (!loops) return math.clamp(percent, 0.0, 1.0);
            return percent < 0.0 || percent > 1.0 ? percent - math.floor(percent) : percent;
        }

        public int Locate(double global, out float weight)
        {
            return Locate(Percents, Count, global, out weight);
        }

        public static int Locate(double* percents, int count, double global, out float weight)
        {
            if (count < 2)
            {
                weight = 0f;
                return 0;
            }
            var low = 0;
            var high = count - 2;
            while (low < high)
            {
                var middle = (low + high + 1) >> 1;
                if (percents[middle] <= global) low = middle;
                else high = middle - 1;
            }
            var step = percents[low + 1] - percents[low];
            weight = step > MinStep ? (float)math.saturate((global - percents[low]) / step) : 0f;
            return low;
        }

        public CurveSample Read(int index)
        {
            return Read(Samples, Ups, Colors, Percents, index);
        }

        public static CurveSample Read(BakedSample* samples, float3* ups, float4* colors, double* percents, int index)
        {
            var baked = samples[index];
            var color = colors[index];
            return new CurveSample
            {
                Position = baked.PositionSize.xyz,
                Forward = baked.ForwardDistance.xyz,
                Up = ups[index],
                Size = baked.PositionSize.w,
                Color = new Color(color.x, color.y, color.z, color.w),
                Percent = percents[index]
            };
        }

        public CurveSample Evaluate(double percent)
        {
            percent = Wrap(percent);
            var index = Locate(Clip.Unclip(percent), out var weight);
            var sample = Count == 1 ? Read(0) : CurveSample.Lerp(Read(index), Read(index + 1), weight);
            sample.Percent = percent;
            return sample;
        }

        public float3 EvaluatePosition(double percent)
        {
            var index = Locate(Clip.Unclip(Wrap(percent)), out var weight);
            if (Count == 1) return Samples[0].PositionSize.xyz;
            return math.lerp(Samples[index].PositionSize.xyz, Samples[index + 1].PositionSize.xyz, weight);
        }
    }
}
