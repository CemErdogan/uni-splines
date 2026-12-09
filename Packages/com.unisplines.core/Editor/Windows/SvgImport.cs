using System.Collections.Generic;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class SvgImport
    {
        const double CloseEpsilon = 1e-6;

        public static string Read(string svg, float scale, SplineOps.Axis facing, List<ImportedSpline> output)
        {
            var subpaths = new List<SvgSubpath>();
            var error = SvgDocument.Parse(svg, subpaths);
            output.Clear();
            for (var i = 0; i < subpaths.Count; i++)
            {
                var spline = ToSpline(subpaths[i], scale, facing);
                if (spline != null) output.Add(spline);
            }
            return error;
        }

        public static ImportedSpline ToSpline(SvgSubpath subpath, float scale, SplineOps.Axis facing)
        {
            var segments = subpath.SegmentCount;
            if (segments < 1) return null;
            var controls = subpath.Controls;
            var spline = new ImportedSpline { Name = subpath.Name, Type = SplineType.Bezier, Closed = subpath.Closed };
            var normal = DrawingPlane.Normal(facing);
            spline.Points.Add(Point(controls[0], normal, scale, facing));
            for (var k = 0; k < segments; k++)
            {
                var start = controls[3 * k];
                var end = controls[3 * k + 3];
                var previous = spline.Points[spline.Points.Count - 1];
                previous.TangentOut = Vector(controls[3 * k + 1] - start, scale, facing);
                spline.Points[spline.Points.Count - 1] = previous;
                var point = Point(end, normal, scale, facing);
                point.TangentIn = Vector(controls[3 * k + 2] - end, scale, facing);
                spline.Points.Add(point);
            }
            var count = spline.Points.Count;
            if (spline.Closed && count > 2 && math.distance(controls[0], controls[controls.Count - 1]) <= CloseEpsilon * math.max(1.0, Extent(controls)))
            {
                var first = spline.Points[0];
                first.TangentIn = spline.Points[count - 1].TangentIn;
                spline.Points[0] = first;
                spline.Points.RemoveAt(count - 1);
            }
            return spline;
        }

        static ControlPoint Point(double2 drawing, float3 normal, float scale, SplineOps.Axis facing)
        {
            return new ControlPoint(DrawingPlane.ToWorld(new double2(drawing.x, -drawing.y), facing) * scale)
            {
                Normal = normal,
                Mode = TangentMode.Broken
            };
        }

        static float3 Vector(double2 drawing, float scale, SplineOps.Axis facing)
        {
            return DrawingPlane.ToWorld(new double2(drawing.x, -drawing.y), facing) * scale;
        }

        static double Extent(List<double2> controls)
        {
            var min = controls[0];
            var max = controls[0];
            for (var i = 1; i < controls.Count; i++)
            {
                min = math.min(min, controls[i]);
                max = math.max(max, controls[i]);
            }
            return math.cmax(max - min);
        }
    }
}
