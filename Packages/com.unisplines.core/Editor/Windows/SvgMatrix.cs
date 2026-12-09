using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace UniSplines.Editor
{
    public struct SvgMatrix
    {
        public double A;
        public double B;
        public double C;
        public double D;
        public double E;
        public double F;

        public SvgMatrix(double a, double b, double c, double d, double e, double f)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            E = e;
            F = f;
        }

        public static SvgMatrix Identity => new SvgMatrix(1.0, 0.0, 0.0, 1.0, 0.0, 0.0);

        public double2 Apply(double2 point)
        {
            return new double2(A * point.x + C * point.y + E, B * point.x + D * point.y + F);
        }

        public static SvgMatrix operator *(SvgMatrix l, SvgMatrix r)
        {
            return new SvgMatrix(
                l.A * r.A + l.C * r.B,
                l.B * r.A + l.D * r.B,
                l.A * r.C + l.C * r.D,
                l.B * r.C + l.D * r.D,
                l.A * r.E + l.C * r.F + l.E,
                l.B * r.E + l.D * r.F + l.F);
        }

        public static SvgMatrix Parse(string text)
        {
            var result = Identity;
            if (string.IsNullOrEmpty(text)) return result;
            var reader = new SvgReader(text);
            var values = new List<double>(6);
            while (true)
            {
                reader.SkipSeparators();
                if (reader.AtEnd) break;
                var nameStart = reader.Position;
                while (!reader.AtEnd && char.IsLetter(reader.Current)) reader.Advance();
                var name = text.Substring(nameStart, reader.Position - nameStart);
                reader.SkipSeparators();
                if (reader.AtEnd || reader.Current != '(')
                {
                    if (name.Length == 0) reader.Advance();
                    continue;
                }
                reader.Advance();
                values.Clear();
                while (true)
                {
                    reader.SkipSeparators();
                    if (reader.AtEnd || reader.Current == ')') break;
                    if (reader.TryNumber(out var value)) values.Add(value);
                    else reader.Advance();
                }
                if (!reader.AtEnd) reader.Advance();
                result = result * Of(name, values);
            }
            return result;
        }

        static SvgMatrix Of(string name, List<double> v)
        {
            var count = v.Count;
            switch (name)
            {
                case "matrix":
                    return count >= 6 ? new SvgMatrix(v[0], v[1], v[2], v[3], v[4], v[5]) : Identity;
                case "translate":
                    return count >= 1 ? new SvgMatrix(1.0, 0.0, 0.0, 1.0, v[0], count >= 2 ? v[1] : 0.0) : Identity;
                case "scale":
                    return count >= 1 ? new SvgMatrix(v[0], 0.0, 0.0, count >= 2 ? v[1] : v[0], 0.0, 0.0) : Identity;
                case "rotate":
                    if (count < 1) return Identity;
                    var radians = v[0] * Math.PI / 180.0;
                    var cos = Math.Cos(radians);
                    var sin = Math.Sin(radians);
                    var rotation = new SvgMatrix(cos, sin, -sin, cos, 0.0, 0.0);
                    if (count < 3) return rotation;
                    return new SvgMatrix(1.0, 0.0, 0.0, 1.0, v[1], v[2]) * rotation * new SvgMatrix(1.0, 0.0, 0.0, 1.0, -v[1], -v[2]);
                case "skewX":
                    return count >= 1 ? new SvgMatrix(1.0, 0.0, Math.Tan(v[0] * Math.PI / 180.0), 1.0, 0.0, 0.0) : Identity;
                case "skewY":
                    return count >= 1 ? new SvgMatrix(1.0, Math.Tan(v[0] * Math.PI / 180.0), 0.0, 1.0, 0.0, 0.0) : Identity;
                default:
                    return Identity;
            }
        }
    }
}
