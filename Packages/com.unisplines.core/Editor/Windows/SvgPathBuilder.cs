using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public sealed class SvgPathBuilder
    {
        const double ArcEpsilon = 1e-12;

        readonly List<SvgSubpath> _output;
        SvgSubpath _current;
        double2 _start;

        public SvgPathBuilder(List<SvgSubpath> output)
        {
            _output = output;
        }

        public double2 Current { get; private set; }

        public string Name { get; set; }

        public void MoveTo(double2 point)
        {
            Finish();
            Current = point;
            _start = point;
        }

        public void LineTo(double2 point)
        {
            Begin();
            _current.Controls.Add(Current);
            _current.Controls.Add(point);
            _current.Controls.Add(point);
            Current = point;
        }

        public void CubicTo(double2 control1, double2 control2, double2 point)
        {
            Begin();
            _current.Controls.Add(control1);
            _current.Controls.Add(control2);
            _current.Controls.Add(point);
            Current = point;
        }

        public void QuadraticTo(double2 control, double2 point)
        {
            var start = Current;
            CubicTo(start + (control - start) * (2.0 / 3.0), point + (control - point) * (2.0 / 3.0), point);
        }

        public void ArcTo(double rx, double ry, double rotationDegrees, bool largeArc, bool sweep, double2 point)
        {
            var start = Current;
            if (math.all(start == point)) return;
            rx = math.abs(rx);
            ry = math.abs(ry);
            if (rx < ArcEpsilon || ry < ArcEpsilon)
            {
                LineTo(point);
                return;
            }
            var phi = rotationDegrees * Math.PI / 180.0;
            var cos = math.cos(phi);
            var sin = math.sin(phi);
            var half = (start - point) * 0.5;
            var x1 = cos * half.x + sin * half.y;
            var y1 = -sin * half.x + cos * half.y;
            var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
            if (lambda > 1.0)
            {
                var scale = math.sqrt(lambda);
                rx *= scale;
                ry *= scale;
            }
            var rx2 = rx * rx;
            var ry2 = ry * ry;
            var denominator = rx2 * y1 * y1 + ry2 * x1 * x1;
            var coefficient = denominator > 0.0 ? math.sqrt(math.max(0.0, (rx2 * ry2 - denominator) / denominator)) : 0.0;
            if (largeArc == sweep) coefficient = -coefficient;
            var cx1 = coefficient * rx * y1 / ry;
            var cy1 = -coefficient * ry * x1 / rx;
            var mid = (start + point) * 0.5;
            var center = new double2(cos * cx1 - sin * cy1 + mid.x, sin * cx1 + cos * cy1 + mid.y);
            var theta = Angle(new double2(1.0, 0.0), new double2((x1 - cx1) / rx, (y1 - cy1) / ry));
            var delta = Angle(new double2((x1 - cx1) / rx, (y1 - cy1) / ry), new double2((-x1 - cx1) / rx, (-y1 - cy1) / ry));
            if (!sweep && delta > 0.0) delta -= 2.0 * Math.PI;
            else if (sweep && delta < 0.0) delta += 2.0 * Math.PI;
            var pieces = math.max(1, (int)math.ceil(math.abs(delta) / (Math.PI * 0.5) - 1e-9));
            var step = delta / pieces;
            var k = 4.0 / 3.0 * math.tan(step * 0.25);
            for (var i = 0; i < pieces; i++)
            {
                var a = theta + step * i;
                var b = a + step;
                var from = Ellipse(center, rx, ry, cos, sin, a);
                var to = i == pieces - 1 ? point : Ellipse(center, rx, ry, cos, sin, b);
                CubicTo(from + Derivative(rx, ry, cos, sin, a) * k, to - Derivative(rx, ry, cos, sin, b) * k, to);
            }
        }

        public void Close()
        {
            if (_current != null && _current.SegmentCount > 0) _current.Closed = true;
            Finish();
            Current = _start;
        }

        public void Finish()
        {
            if (_current != null && _current.SegmentCount > 0) _output.Add(_current);
            _current = null;
        }

        void Begin()
        {
            if (_current != null) return;
            _current = new SvgSubpath { Name = Name };
            _current.Controls.Add(Current);
            _start = Current;
        }

        static double Angle(double2 u, double2 v)
        {
            return math.atan2(u.x * v.y - u.y * v.x, math.dot(u, v));
        }

        static double2 Ellipse(double2 center, double rx, double ry, double cos, double sin, double angle)
        {
            var x = rx * math.cos(angle);
            var y = ry * math.sin(angle);
            return center + new double2(cos * x - sin * y, sin * x + cos * y);
        }

        static double2 Derivative(double rx, double ry, double cos, double sin, double angle)
        {
            var x = -rx * math.sin(angle);
            var y = ry * math.cos(angle);
            return new double2(cos * x - sin * y, sin * x + cos * y);
        }
    }
}
