using Unity.Entities;
using Unity.Mathematics;

namespace UniSplines
{
    public unsafe struct SplineRef : IComponentData
    {
        public NativeSpline Spline;

        public bool IsCreated => Spline.IsCreated;

        public float Length => Spline.IsCreated ? Spline.Length : 0f;

        public CurveSample Evaluate(double percent)
        {
            if (!Spline.IsCreated) return default;
            Spline.Evaluate(percent, out var sample);
            return sample;
        }

        public float3 EvaluatePosition(double percent)
        {
            return Spline.IsCreated ? Spline.EvaluatePosition(percent) : float3.zero;
        }

        public CurveSample EvaluateAtDistance(double distance)
        {
            CurveSample sample = default;
            if (Spline.IsCreated) Spline.EvaluateAtDistance(&distance, &sample, 1);
            return sample;
        }

        public double GetDistance(double percent)
        {
            return Spline.IsCreated ? Spline.GetDistance(percent) : 0.0;
        }

        public double GetPercent(double distance)
        {
            return Spline.IsCreated ? Spline.GetPercent(distance) : 0.0;
        }

        public double Travel(double start, float distance)
        {
            return Spline.IsCreated ? Spline.Travel(start, distance) : start;
        }

        public double Project(float3 position)
        {
            return Spline.IsCreated ? Spline.Project(position) : 0.0;
        }

        public void Project(float3 position, out CurveSample sample)
        {
            sample = default;
            if (Spline.IsCreated) Spline.Project(position, out sample);
        }

        public void ProjectNear(float3 position, double hint, out CurveSample sample)
        {
            sample = default;
            if (Spline.IsCreated) Spline.ProjectNear(position, hint, out sample);
        }
    }
}
