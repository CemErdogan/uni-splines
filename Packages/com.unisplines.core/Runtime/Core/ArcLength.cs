using Unity.Mathematics;

namespace UniSplines
{
    readonly struct ArcLength
    {
        const double RelativeTolerance = 1e-6;
        public const int MaxDepth = 6;
        public const int SpeedSamples = 16;
        const int MaxMinimumIterations = 40;
        const double MinimumTolerance = 1e-13;
        const int MaxSolveIterations = 64;

        const double Gauss3Node1 = 0.7745966692414834;
        const double Gauss3Weight0 = 0.8888888888888889;
        const double Gauss3Weight1 = 0.5555555555555556;
        const double Gauss5Node1 = 0.5384693101056831;
        const double Gauss5Node2 = 0.9061798459386640;
        const double Gauss5Weight0 = 0.5688888888888889;
        const double Gauss5Weight1 = 0.4786286704993665;
        const double Gauss5Weight2 = 0.2369268850561891;
        const double Gauss4Node0 = 0.3399810435848563;
        const double Gauss4Node1 = 0.8611363115940526;
        const double Gauss4Weight0 = 0.6521451548625461;
        const double Gauss4Weight1 = 0.3478548451374538;

        static readonly double4 Gauss4Nodes = new double4(-Gauss4Node1, -Gauss4Node0, Gauss4Node0, Gauss4Node1);
        static readonly double4 Gauss4Weights = new double4(Gauss4Weight1, Gauss4Weight0, Gauss4Weight0, Gauss4Weight1);
        static readonly double4 Gauss5Nodes = new double4(-Gauss5Node2, -Gauss5Node1, Gauss5Node1, Gauss5Node2);
        static readonly double4 Gauss5Weights = new double4(Gauss5Weight2, Gauss5Weight1, Gauss5Weight1, Gauss5Weight2);

        readonly double _q0;
        readonly double _q1;
        readonly double _q2;
        readonly double _q3;
        readonly double _q4;

        public ArcLength(in CubicSegment segment)
        {
            var a = new double3(segment.C1.xyz);
            var b = new double3(segment.C2.xyz) * 2.0;
            var c = new double3(segment.C3.xyz) * 3.0;
            _q0 = math.dot(a, a);
            _q1 = 2.0 * math.dot(a, b);
            _q2 = math.dot(b, b) + 2.0 * math.dot(a, c);
            _q3 = 2.0 * math.dot(b, c);
            _q4 = math.dot(c, c);
        }

        public double SpeedSq(double u)
        {
            return math.mad(math.mad(math.mad(math.mad(_q4, u, _q3), u, _q2), u, _q1), u, _q0);
        }

        public double Speed(double u)
        {
            return math.sqrt(math.max(SpeedSq(u), 0.0));
        }

        public double4 Speed(double4 u)
        {
            var square = math.mad(math.mad(math.mad(math.mad(_q4, u, _q3), u, _q2), u, _q1), u, _q0);
            return math.sqrt(math.max(square, 0.0));
        }

        public double Gauss5(double from, double to)
        {
            var half = 0.5 * (to - from);
            var mid = from + half;
            return (Gauss5Weight0 * Speed(mid) + math.dot(Gauss5Weights, Speed(math.mad(half, Gauss5Nodes, mid)))) * half;
        }

        public double4 Gauss5(double4 from, double4 to)
        {
            var half = 0.5 * (to - from);
            var mid = from + half;
            var sum = Gauss5Weight0 * Speed(mid)
                + Gauss5Weight1 * (Speed(mid - half * Gauss5Node1) + Speed(mid + half * Gauss5Node1))
                + Gauss5Weight2 * (Speed(mid - half * Gauss5Node2) + Speed(mid + half * Gauss5Node2));
            return sum * half;
        }

        public double4 Gauss3(double4 from, double4 to)
        {
            var half = 0.5 * (to - from);
            var mid = from + half;
            var sum = Gauss3Weight0 * Speed(mid) + Gauss3Weight1 * (Speed(mid - half * Gauss3Node1) + Speed(mid + half * Gauss3Node1));
            return sum * half;
        }

        public double4 Gauss4(double4 from, double4 to)
        {
            var half = 0.5 * (to - from);
            var mid = from + half;
            var sum = Gauss4Weight0 * (Speed(mid - half * Gauss4Node0) + Speed(mid + half * Gauss4Node0))
                + Gauss4Weight1 * (Speed(mid - half * Gauss4Node1) + Speed(mid + half * Gauss4Node1));
            return sum * half;
        }

        double Gauss4(double from, double to)
        {
            var half = 0.5 * (to - from);
            return math.dot(Gauss4Weights, Speed(math.mad(half, Gauss4Nodes, from + half))) * half;
        }

        public bool Converged(double from, double to, out double halves, out double whole)
        {
            var mid = 0.5 * (from + to);
            whole = Gauss5(from, to);
            halves = Gauss4(from, mid) + Gauss4(mid, to);
            return math.abs(whole - halves) <= RelativeTolerance * halves;
        }

        double Adaptive(double from, double to, int depth)
        {
            if (Converged(from, to, out var halves, out _) || depth >= MaxDepth) return halves;
            var mid = 0.5 * (from + to);
            return Adaptive(from, mid, depth + 1) + Adaptive(mid, to, depth + 1);
        }

        public double Between(double from, double to, double split)
        {
            if (to <= from) return 0.0;
            if (split > from && split < to) return Adaptive(from, split, 0) + Adaptive(split, to, 0);
            return Adaptive(from, to, 0);
        }

        public unsafe int Minima(double* minima, double* minimaSq, out int lowest, out double largestSq)
        {
            var samples = stackalloc double[SpeedSamples + 1];
            largestSq = 0.0;
            for (var i = 0; i <= SpeedSamples; i++)
            {
                samples[i] = SpeedSq((double)i / SpeedSamples);
                largestSq = math.max(largestSq, samples[i]);
            }
            var count = 0;
            lowest = 0;
            for (var i = 0; i <= SpeedSamples; i++)
            {
                var sample = samples[i];
                if (i > 0 && sample > samples[i - 1] || i < SpeedSamples && sample > samples[i + 1]) continue;
                var u = (double)i / SpeedSamples;
                var refined = SlopeRoot(math.max(i - 1, 0) / (double)SpeedSamples, math.min(i + 1, SpeedSamples) / (double)SpeedSamples, u);
                var refinedSq = SpeedSq(refined);
                if (refinedSq < sample)
                {
                    u = refined;
                    sample = refinedSq;
                }
                if (count > 0 && u <= minima[count - 1]) continue;
                minima[count] = u;
                minimaSq[count] = sample;
                if (sample < minimaSq[lowest]) lowest = count;
                count++;
            }
            return count;
        }

        double SpeedSqSlope(double u)
        {
            return math.mad(math.mad(math.mad(4.0 * _q4, u, 3.0 * _q3), u, 2.0 * _q2), u, _q1);
        }

        double SpeedSqCurvature(double u)
        {
            return math.mad(math.mad(12.0 * _q4, u, 6.0 * _q3), u, 2.0 * _q2);
        }

        public double SlopeRoot(double low, double high, double guess)
        {
            if (SpeedSqSlope(low) >= 0.0) return low;
            if (SpeedSqSlope(high) <= 0.0) return high;
            var u = guess > low && guess < high ? guess : 0.5 * (low + high);
            for (var i = 0; i < MaxMinimumIterations && high - low > MinimumTolerance; i++)
            {
                var slope = SpeedSqSlope(u);
                if (slope > 0.0) high = u;
                else low = u;
                var curvature = SpeedSqCurvature(u);
                var next = u - slope / math.max(curvature, 1e-300);
                var previous = u;
                u = curvature > 0.0 && next > low && next < high ? next : 0.5 * (low + high);
                if (math.abs(u - previous) <= MinimumTolerance) break;
            }
            return u;
        }

        public double Solve(double from, double upper, double distance, double split, double guess, double tolerance)
        {
            if (distance <= 0.0) return from;
            var low = from;
            var high = upper;
            var u = guess > low && guess < high ? guess : 0.5 * (low + high);
            for (var i = 0; i < MaxSolveIterations; i++)
            {
                var error = Between(from, u, split) - distance;
                if (math.abs(error) <= tolerance) break;
                if (error > 0.0) high = u;
                else low = u;
                if (high - low <= 1e-15) break;
                var speed = Speed(u);
                var next = u - error / math.max(speed, 1e-300);
                u = speed > 0.0 && next > low && next < high ? next : 0.5 * (low + high);
            }
            return u;
        }
    }
}
