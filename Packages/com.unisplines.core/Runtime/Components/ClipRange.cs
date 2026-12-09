using System;

namespace UniSplines
{
    [Serializable]
    public struct ClipRange
    {
        const double FullTolerance = 1e-9;

        public double From;
        public double To;

        public ClipRange(double from, double to)
        {
            From = from;
            To = to;
        }

        public static ClipRange Full => new ClipRange(0.0, 1.0);

        public bool Wraps => From > To;

        public double Span => Wraps ? 1.0 - From + To : To - From;

        internal bool IsFull => Span >= 1.0 - FullTolerance;

        internal ParameterWindow Window => ParameterWindow.Of(From, Span, Wraps);

        public double Unclip(double percent)
        {
            return Window.Unclip(percent);
        }

        public double Clip(double percent)
        {
            return Window.Clip(percent);
        }
    }
}
