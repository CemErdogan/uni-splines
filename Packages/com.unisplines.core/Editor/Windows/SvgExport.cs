using System;
using System.Globalization;
using System.Text;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class SvgExport
    {
        const double MarginRatio = 0.02;

        readonly StringBuilder _paths = new StringBuilder();
        double2 _min = new double2(double.MaxValue);
        double2 _max = new double2(double.MinValue);
        int _count;

        public int PathCount => _count;

        public void Add(SplineContainer container, SplineOps.Axis axis)
        {
            if (container == null || container.PointCount < 2) return;
            var native = container.Native;
            if (native.IsCreated) Add(native.Segments, container.Closed, axis, container.name);
        }

        public void Add(ReadOnlySpan<CubicSegment> segments, bool closed, SplineOps.Axis axis, string id)
        {
            if (segments.Length == 0) return;
            _paths.Append("  <path id=\"").Append(Escape(id ?? "spline" + _count)).Append("\" d=\"M ");
            var first = Project(segments[0].C0.xyz, axis);
            Pair(first);
            for (var s = 0; s < segments.Length; s++)
            {
                var c0 = segments[s].C0.xyz;
                var c1 = segments[s].C1.xyz;
                var c2 = segments[s].C2.xyz;
                var c3 = segments[s].C3.xyz;
                _paths.Append(" C ");
                Pair(Project(c0 + c1 / 3f, axis));
                _paths.Append(' ');
                Pair(Project(c0 + (2f * c1 + c2) / 3f, axis));
                _paths.Append(' ');
                var end = s + 1 < segments.Length ? segments[s + 1].C0.xyz : closed ? segments[0].C0.xyz : c0 + c1 + c2 + c3;
                Pair(Project(end, axis));
            }
            if (closed) _paths.Append(" Z");
            _paths.Append("\" fill=\"none\" stroke=\"black\" vector-effect=\"non-scaling-stroke\"/>\n");
            _count++;
        }

        public string Finish()
        {
            var builder = new StringBuilder();
            builder.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"");
            if (_count == 0)
            {
                builder.Append("0 0 1 1");
            }
            else
            {
                var size = math.max(_max - _min, 1e-6);
                var margin = math.cmax(size) * MarginRatio;
                builder.Append(Format(_min.x - margin)).Append(' ').Append(Format(_min.y - margin)).Append(' ');
                builder.Append(Format(size.x + 2.0 * margin)).Append(' ').Append(Format(size.y + 2.0 * margin));
            }
            builder.Append("\">\n").Append(_paths).Append("</svg>\n");
            return builder.ToString();
        }

        double2 Project(float3 world, SplineOps.Axis axis)
        {
            var drawing = DrawingPlane.ToDrawing(world, axis);
            var point = new double2(drawing.x, -drawing.y);
            _min = math.min(_min, point);
            _max = math.max(_max, point);
            return point;
        }

        void Pair(double2 point)
        {
            _paths.Append(Format(point.x)).Append(' ').Append(Format(point.y));
        }

        static string Format(double value)
        {
            return ((float)value).ToString("G9", CultureInfo.InvariantCulture);
        }

        static string Escape(string text)
        {
            return text.Replace("&", "&amp;").Replace("\"", "&quot;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
