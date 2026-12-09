using Unity.Mathematics;

namespace UniSplines
{
    struct ParameterWindow
    {
        const double MinSpan = 1e-9;

        public double From;
        public double Span;
        public byte Wraps;
        public byte Active;

        public static ParameterWindow None => default;

        public static ParameterWindow Of(double from, double span, bool wraps)
        {
            return new ParameterWindow { From = from, Span = span, Wraps = wraps ? (byte)1 : (byte)0, Active = 1 };
        }

        public double Unclip(double percent)
        {
            if (Active == 0) return percent;
            var global = Unwrap(percent);
            return global > 1.0 ? global - 1.0 : global;
        }

        public double Unwrap(double percent)
        {
            return From + math.clamp(percent, 0.0, 1.0) * Span;
        }

        public double Distance(double distance, double origin, double total)
        {
            distance -= origin;
            return Wraps != 0 && distance < 0.0 ? distance + total : distance;
        }

        public double Label(double percent, double evaluated)
        {
            return Active == 0 ? evaluated : math.clamp(percent, 0.0, 1.0);
        }

        public double Clip(double percent)
        {
            if (Active == 0) return percent;
            if (Span < MinSpan) return 0.0;
            var offset = percent - From;
            if (Wraps == 0) return math.clamp(offset / Span, 0.0, 1.0);
            if (offset < 0.0) offset += 1.0;
            if (offset <= Span) return offset / Span;
            return offset - Span < 1.0 - offset ? 1.0 : 0.0;
        }
    }
}
