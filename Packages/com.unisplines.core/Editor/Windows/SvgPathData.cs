using Unity.Mathematics;

namespace UniSplines.Editor
{
    public static class SvgPathData
    {
        public static void Parse(string data, SvgPathBuilder builder)
        {
            var reader = new SvgReader(data);
            var command = '\0';
            var previous = '\0';
            var lastCubic = double2.zero;
            var lastQuadratic = double2.zero;
            builder.MoveTo(double2.zero);
            while (true)
            {
                reader.SkipSeparators();
                if (reader.AtEnd) break;
                var c = reader.Current;
                if (char.IsLetter(c))
                {
                    reader.Advance();
                    command = IsCommand(c) ? c : '\0';
                    if (command == 'Z' || command == 'z')
                    {
                        builder.Close();
                        previous = 'Z';
                        command = '\0';
                    }
                    continue;
                }
                if (command == '\0' || !Execute(reader, builder, ref command, ref previous, ref lastCubic, ref lastQuadratic))
                {
                    if (!reader.AtEnd && !char.IsLetter(reader.Current)) reader.Advance();
                }
            }
            builder.Finish();
        }

        static bool IsCommand(char c)
        {
            return "MmLlHhVvCcSsQqTtAaZz".IndexOf(c) >= 0;
        }

        static bool Execute(SvgReader reader, SvgPathBuilder builder, ref char command, ref char previous, ref double2 lastCubic, ref double2 lastQuadratic)
        {
            var relative = char.IsLower(command);
            var origin = relative ? builder.Current : double2.zero;
            var upper = char.ToUpperInvariant(command);
            double2 a, b, p;
            switch (upper)
            {
                case 'M':
                    if (!Pair(reader, origin, out p)) return false;
                    builder.MoveTo(p);
                    command = relative ? 'l' : 'L';
                    break;
                case 'L':
                    if (!Pair(reader, origin, out p)) return false;
                    builder.LineTo(p);
                    break;
                case 'H':
                    if (!reader.TryNumber(out var x)) return false;
                    builder.LineTo(new double2(relative ? builder.Current.x + x : x, builder.Current.y));
                    break;
                case 'V':
                    if (!reader.TryNumber(out var y)) return false;
                    builder.LineTo(new double2(builder.Current.x, relative ? builder.Current.y + y : y));
                    break;
                case 'C':
                    if (!Pair(reader, origin, out a) || !Pair(reader, origin, out b) || !Pair(reader, origin, out p)) return false;
                    builder.CubicTo(a, b, p);
                    lastCubic = b;
                    break;
                case 'S':
                    if (!Pair(reader, origin, out b) || !Pair(reader, origin, out p)) return false;
                    a = previous == 'C' || previous == 'S' ? 2.0 * builder.Current - lastCubic : builder.Current;
                    builder.CubicTo(a, b, p);
                    lastCubic = b;
                    break;
                case 'Q':
                    if (!Pair(reader, origin, out a) || !Pair(reader, origin, out p)) return false;
                    builder.QuadraticTo(a, p);
                    lastQuadratic = a;
                    break;
                case 'T':
                    if (!Pair(reader, origin, out p)) return false;
                    a = previous == 'Q' || previous == 'T' ? 2.0 * builder.Current - lastQuadratic : builder.Current;
                    builder.QuadraticTo(a, p);
                    lastQuadratic = a;
                    break;
                case 'A':
                    if (!reader.TryNumber(out var rx) || !reader.TryNumber(out var ry) || !reader.TryNumber(out var rotation)) return false;
                    if (!reader.TryFlag(out var large) || !reader.TryFlag(out var sweep) || !Pair(reader, origin, out p)) return false;
                    builder.ArcTo(rx, ry, rotation, large, sweep, p);
                    break;
                default:
                    return false;
            }
            previous = upper;
            return true;
        }

        static bool Pair(SvgReader reader, double2 origin, out double2 point)
        {
            point = origin;
            if (!reader.TryNumber(out var x) || !reader.TryNumber(out var y)) return false;
            point = origin + new double2(x, y);
            return true;
        }
    }
}
