using System.Collections.Generic;

namespace UniSplines.Editor
{
    public sealed class ImportedSpline
    {
        public readonly List<ControlPoint> Points = new List<ControlPoint>();
        public string Name;
        public SplineType Type = SplineType.Bezier;
        public bool Closed;

        public void Scale(float factor)
        {
            for (var i = 0; i < Points.Count; i++)
            {
                var point = Points[i];
                point.Position *= factor;
                point.TangentIn *= factor;
                point.TangentOut *= factor;
                Points[i] = point;
            }
        }
    }
}
