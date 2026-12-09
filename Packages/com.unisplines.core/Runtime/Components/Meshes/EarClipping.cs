using Unity.Burst;
using Unity.Mathematics;

namespace UniSplines
{
    [BurstCompile]
    static unsafe class EarClipping
    {
        const double SineTolerance = 1e-6;
        const double DuplicateTolerance = 1e-6;

        public static void Triangulate(double2* points, int count, int* previous, int* next, byte* reflex, int* triangles, out int triangleCount)
        {
            triangleCount = 0;
            if (count < 3) return;
            var min = points[0];
            var max = points[0];
            for (var i = 1; i < count; i++)
            {
                min = math.min(min, points[i]);
                max = math.max(max, points[i]);
            }
            var extent = math.cmax(max - min);
            if (extent <= 0.0) return;
            var duplicateSq = DuplicateTolerance * extent * (DuplicateTolerance * extent);
            var flatSine = SineTolerance;
            var first = -1;
            var last = -1;
            var remaining = 0;
            for (var i = 0; i < count; i++)
            {
                if (last >= 0 && math.distancesq(points[i], points[last]) <= duplicateSq) continue;
                if (first < 0) first = i;
                else next[last] = i;
                previous[i] = last;
                last = i;
                remaining++;
            }
            while (remaining > 1 && math.distancesq(points[last], points[first]) <= duplicateSq)
            {
                last = previous[last];
                remaining--;
            }
            if (remaining < 3) return;
            next[last] = first;
            previous[first] = last;
            var area = 0.0;
            var v = first;
            for (var i = 0; i < remaining; i++)
            {
                var n = next[v];
                area += points[v].x * points[n].y - points[n].x * points[v].y;
                v = n;
            }
            var sign = area < 0.0 ? -1.0 : 1.0;
            var reflexCount = 0;
            v = first;
            for (var i = 0; i < remaining; i++)
            {
                reflex[v] = Turn(points, previous[v], v, next[v], sign) > flatSine ? (byte)0 : (byte)1;
                reflexCount += reflex[v];
                v = next[v];
            }
            var misses = 0;
            var guard = 0;
            var guardLimit = (long)remaining * remaining + 16;
            v = first;
            while (remaining > 3 && guard++ < guardLimit)
            {
                var p = previous[v];
                var n = next[v];
                var turn = Turn(points, p, v, n, sign);
                if (math.abs(turn) <= flatSine)
                {
                    Remove(points, previous, next, reflex, ref reflexCount, v, sign, flatSine);
                    remaining--;
                    v = p;
                    misses = 0;
                    continue;
                }
                if (turn > flatSine && (reflexCount == 0 || IsEmpty(points, next, reflex, p, v, n, sign, duplicateSq)))
                {
                    Emit(triangles, ref triangleCount, p, v, n, sign);
                    Remove(points, previous, next, reflex, ref reflexCount, v, sign, flatSine);
                    remaining--;
                    v = p;
                    misses = 0;
                    continue;
                }
                v = n;
                if (++misses < remaining) continue;
                var best = Best(points, previous, next, v, remaining, sign);
                var bestTurn = Turn(points, previous[best], best, next[best], sign);
                if (bestTurn > flatSine) Emit(triangles, ref triangleCount, previous[best], best, next[best], sign);
                v = previous[best];
                Remove(points, previous, next, reflex, ref reflexCount, best, sign, flatSine);
                remaining--;
                misses = 0;
            }
            if (remaining == 3 && Turn(points, previous[v], v, next[v], sign) > flatSine) Emit(triangles, ref triangleCount, previous[v], v, next[v], sign);
        }

        static double Turn(double2* points, int a, int b, int c, double sign)
        {
            var first = points[b] - points[a];
            var second = points[c] - points[b];
            var scale = math.lengthsq(first) * math.lengthsq(second);
            if (scale <= 0.0) return 0.0;
            return sign * (first.x * second.y - first.y * second.x) * math.rsqrt(scale);
        }

        static void Emit(int* triangles, ref int triangleCount, int a, int b, int c, double sign)
        {
            var output = triangles + triangleCount * 3;
            output[0] = a;
            output[1] = sign > 0.0 ? b : c;
            output[2] = sign > 0.0 ? c : b;
            triangleCount++;
        }

        static void Remove(double2* points, int* previous, int* next, byte* reflex, ref int reflexCount, int v, double sign, double flatSine)
        {
            var p = previous[v];
            var n = next[v];
            next[p] = n;
            previous[n] = p;
            reflexCount -= reflex[v];
            reflex[v] = 0;
            Refresh(points, previous, next, reflex, ref reflexCount, p, sign, flatSine);
            Refresh(points, previous, next, reflex, ref reflexCount, n, sign, flatSine);
        }

        static void Refresh(double2* points, int* previous, int* next, byte* reflex, ref int reflexCount, int v, double sign, double flatSine)
        {
            var value = Turn(points, previous[v], v, next[v], sign) > flatSine ? (byte)0 : (byte)1;
            reflexCount += value - reflex[v];
            reflex[v] = value;
        }

        static bool IsEmpty(double2* points, int* next, byte* reflex, int p, int v, int n, double sign, double duplicateSq)
        {
            var a = points[p];
            var b = points[v];
            var c = points[n];
            var r = next[n];
            while (r != p)
            {
                if (reflex[r] != 0)
                {
                    var point = points[r];
                    if (math.distancesq(point, a) > duplicateSq && math.distancesq(point, b) > duplicateSq && math.distancesq(point, c) > duplicateSq && Inside(a, b, c, point, sign)) return false;
                }
                r = next[r];
            }
            return true;
        }

        static bool Inside(double2 a, double2 b, double2 c, double2 point, double sign)
        {
            var ab = sign * Cross(b - a, point - a);
            var bc = sign * Cross(c - b, point - b);
            var ca = sign * Cross(a - c, point - c);
            return ab >= 0.0 && bc >= 0.0 && ca >= 0.0;
        }

        static double Cross(double2 first, double2 second)
        {
            return first.x * second.y - first.y * second.x;
        }

        static int Best(double2* points, int* previous, int* next, int start, int remaining, double sign)
        {
            var best = start;
            var bestTurn = double.MinValue;
            var v = start;
            for (var i = 0; i < remaining; i++)
            {
                var turn = Turn(points, previous[v], v, next[v], sign);
                if (turn > bestTurn)
                {
                    bestTurn = turn;
                    best = v;
                }
                v = next[v];
            }
            return best;
        }
    }
}
