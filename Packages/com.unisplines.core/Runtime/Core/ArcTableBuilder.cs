using Unity.Burst.CompilerServices;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace UniSplines
{
    static unsafe class ArcTableBuilder
    {
        const int InitialPieces = 4;
        const int MaxLeaves = 1024;
        const double IrregularSpeedRatio = 0.01;
        const int MaxSolveIterations = 64;
        const double SolveTolerance = 1e-10;
        const int CellChecks = 4;
        const int MaxChecks = SegmentArc.CellCount * (CellChecks - 1);
        const double CellTolerance = 1e-5;
        const double RelativeTolerance = 1e-6;
        const double GradedSpeedRatio = 0.25;
        const int MaxBreakpoints = 6;
        const int ReservedLeaves = 64;

        [SkipLocalsInit]
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static void Build(in CubicSegment segment, SegmentArc* arc, bool cells)
        {
            arc->SolveCells = 0;
            arc->Padding = 0;
            arc->QuarterOffsets = double3.zero;
            arc->QuarterCorrections = float4.zero;
            if (math.all(segment.C2.xyz == 0f) && math.all(segment.C3.xyz == 0f))
            {
                arc->Length = (float)math.length(new double3(segment.C1.xyz));
                arc->SplitU = 0f;
                SetUniformCells(arc->Cells);
                return;
            }
            var check = new ArcCheckCurve(segment);
            if (check.Quarters(out var quarters, out var quarterScales))
            {
                BuildSmooth(segment, check, quarters, quarterScales, arc, cells);
                return;
            }
            var curve = new ArcLength(segment);
            var minima = stackalloc double[ArcLength.SpeedSamples + 1];
            var minimaSq = stackalloc double[ArcLength.SpeedSamples + 1];
            var minimumCount = curve.Minima(minima, minimaSq, out var lowest, out var largestSq);
            var split = (double)(float)minima[lowest];
            var minimumSpeed = math.sqrt(math.max(minimaSq[lowest], 0.0));
            var starts = stackalloc double[MaxLeaves + 1];
            var distances = stackalloc double[MaxLeaves + 1];
            var scales = stackalloc double[MaxLeaves];
            var leaves = new ArcLeaves { Starts = starts, Distances = distances, Scales = scales };
            distances[0] = 0.0;
            var points = stackalloc double[MaxBreakpoints];
            var low = stackalloc bool[MaxBreakpoints];
            var pointCount = Breakpoints(curve, split, GradedSpeedRatio * GradedSpeedRatio * largestSq, minima, minimaSq, minimumCount, points, low);
            for (var i = 0; i + 1 < pointCount; i++) AddInterval(curve, points[i], points[i + 1], low[i], low[i + 1], ref leaves);
            var total = distances[leaves.Count];
            starts[leaves.Count] = 1.0;
            var fullLength = (float)total;
            arc->Length = fullLength;
            arc->SplitU = (float)split;
            var length = (double)fullLength;
            if (length <= 0.0)
            {
                SetUniformCells(arc->Cells);
                return;
            }
            if (!cells)
            {
                SkipCells(arc);
                return;
            }
            var step = length / SegmentArc.CellCount;
            var nodes = stackalloc double[SegmentArc.CellCount + 1];
            var speeds = stackalloc double[SegmentArc.CellCount + 1];
            SolveNodes(curve, leaves, step, split, nodes, speeds);
            FillCells(curve, check, leaves, arc, nodes, speeds, step, length, split, minimumSpeed);
        }

        [SkipLocalsInit]
        static void BuildSmooth(in CubicSegment segment, in ArcCheckCurve check, double4 quarters, double4 quarterScales, SegmentArc* arc, bool cells)
        {
            var starts = stackalloc double[InitialPieces + 1];
            var distances = stackalloc double[InitialPieces + 1];
            var scales = stackalloc double[InitialPieces];
            distances[0] = 0.0;
            for (var i = 0; i < InitialPieces; i++)
            {
                starts[i] = 0.25 * i;
                scales[i] = quarterScales[i];
                distances[i + 1] = distances[i] + quarters[i];
            }
            starts[InitialPieces] = 1.0;
            var length = (double)(float)distances[InitialPieces];
            arc->Length = (float)length;
            arc->SplitU = 0f;
            arc->QuarterOffsets = new double3(distances[1], distances[2], distances[3]);
            arc->QuarterCorrections = (float4)(quarterScales - 1.0);
            if (!cells)
            {
                SkipCells(arc);
                return;
            }
            var leaves = new ArcLeaves { Starts = starts, Distances = distances, Scales = scales, Count = InitialPieces };
            var step = length / SegmentArc.CellCount;
            var curve = new ArcLength(segment);
            var nodes = stackalloc double[SegmentArc.CellCount + 1];
            var speeds = stackalloc double[SegmentArc.CellCount + 1];
            SolveNodes(curve, leaves, step, 0.0, nodes, speeds);
            FillCells(curve, check, leaves, arc, nodes, speeds, step, length, 0.0, double.MaxValue);
        }

        static void SkipCells(SegmentArc* arc)
        {
            UnsafeUtility.MemClear(arc->Cells, SegmentArc.CellCount * 4 * sizeof(float));
            arc->SolveCells = SegmentArc.NoCells;
        }

        static int Breakpoints(in ArcLength curve, double split, double lowSq, double* minima, double* minimaSq, int minimumCount, double* points, bool* low)
        {
            points[0] = 0.0;
            low[0] = curve.SpeedSq(0.0) < lowSq;
            var count = 1;
            for (var i = 0; i < minimumCount && count < MaxBreakpoints - 1; i++)
            {
                var u = (double)(float)minima[i];
                if (u <= points[count - 1] || u >= 1.0 || u != split && minimaSq[i] >= lowSq) continue;
                points[count] = u;
                low[count++] = minimaSq[i] < lowSq;
            }
            points[count] = 1.0;
            low[count++] = curve.SpeedSq(1.0) < lowSq;
            return count;
        }

        static void AddInterval(in ArcLength curve, double from, double to, bool lowStart, bool lowEnd, ref ArcLeaves leaves)
        {
            var quarters = new double4(0.0, 0.25, 0.5, 0.75);
            var width = to - from;
            var innerFrom = lowStart ? from + 0.25 * width : from;
            var innerTo = lowEnd ? to - 0.25 * width : to;
            if (lowStart) AddPieces(curve, from, innerFrom, new double4(0.0, 0.125, 0.25, 0.5), ref leaves);
            AddPieces(curve, innerFrom, innerTo, quarters, ref leaves);
            if (lowEnd) AddPieces(curve, innerTo, to, new double4(0.0, 0.5, 0.75, 0.875), ref leaves);
        }

        static void AddPieces(in ArcLength curve, double from, double to, double4 fractions, ref ArcLeaves leaves)
        {
            var starts = math.mad(fractions, to - from, from);
            var ends = new double4(starts.yzw, to);
            var mids = 0.5 * (starts + ends);
            var wholes = curve.Gauss5(starts, ends);
            var halves = curve.Gauss4(starts, mids) + curve.Gauss4(mids, ends);
            var converged = math.abs(wholes - halves) <= RelativeTolerance * halves;
            for (var i = 0; i < InitialPieces; i++)
            {
                if (converged[i]) AddLeaf(starts[i], halves[i], wholes[i], true, ref leaves);
                else
                {
                    AddAdaptive(curve, starts[i], mids[i], 1, ref leaves);
                    AddAdaptive(curve, mids[i], ends[i], 1, ref leaves);
                }
            }
        }

        static void AddLeaf(double start, double halves, double whole, bool converged, ref ArcLeaves leaves)
        {
            var index = leaves.Count++;
            leaves.Starts[index] = start;
            leaves.Scales[index] = !converged ? 0.0 : whole > 0.0 ? halves / whole : 1.0;
            leaves.Distances[index + 1] = leaves.Distances[index] + halves;
        }

        static void AddAdaptive(in ArcLength curve, double from, double to, int depth, ref ArcLeaves leaves)
        {
            var converged = curve.Converged(from, to, out var halves, out var whole);
            if (converged || depth >= ArcLength.MaxDepth || leaves.Count >= MaxLeaves - ReservedLeaves)
            {
                AddLeaf(from, halves, whole, converged, ref leaves);
                return;
            }
            var mid = 0.5 * (from + to);
            AddAdaptive(curve, from, mid, depth + 1, ref leaves);
            AddAdaptive(curve, mid, to, depth + 1, ref leaves);
        }

        [SkipLocalsInit]
        static void SolveNodes(in ArcLength curve, in ArcLeaves leaves, double step, double split, double* nodes, double* speeds)
        {
            var tolerance = SolveTolerance * step;
            var regularSpeed = IrregularSpeedRatio * SegmentArc.CellCount * step;
            var lanes = new double4(1.0, 2.0, 3.0, 4.0);
            var first = new ArcNodeLanes(curve, leaves, lanes * step, tolerance, regularSpeed);
            var second = new ArcNodeLanes(curve, leaves, (lanes + 4.0) * step, tolerance, regularSpeed);
            for (var i = 0; i < MaxSolveIterations && !(first.Finished && second.Finished); i++)
            {
                first.Step(curve);
                second.Step(curve);
            }
            var firstU = first.Finish(curve, split);
            var secondU = second.Finish(curve, split);
            secondU.w = 1.0;
            var firstSpeeds = curve.Speed(firstU);
            var secondSpeeds = curve.Speed(secondU);
            nodes[0] = 0.0;
            speeds[0] = curve.Speed(0.0);
            for (var k = 0; k < 4; k++)
            {
                nodes[k + 1] = firstU[k];
                nodes[k + 5] = secondU[k];
                speeds[k + 1] = firstSpeeds[k];
                speeds[k + 5] = secondSpeeds[k];
            }
        }

        [SkipLocalsInit]
        static void FillCells(in ArcLength curve, in ArcCheckCurve check, in ArcLeaves leaves, SegmentArc* arc, double* nodes, double* speeds, double step, double length, double split, double minimumSpeed)
        {
            var threshold = IrregularSpeedRatio * length;
            var cells = arc->Cells;
            var checkCells = stackalloc int[MaxChecks];
            var checkU = stackalloc double[MaxChecks];
            var checkDistances = stackalloc double[MaxChecks];
            var checks = 0;
            for (var k = 0; k < SegmentArc.CellCount; k++)
            {
                var previousU = nodes[k];
                var nextU = nodes[k + 1];
                var interiorMinimum = minimumSpeed < threshold && split >= previousU && split <= nextU;
                if (speeds[k] < threshold || speeds[k + 1] < threshold || interiorMinimum)
                {
                    arc->SolveCells |= 1 << k;
                    SetCell(cells, k, previousU, nextU - previousU, 0.0, 0.0);
                    continue;
                }
                var d0 = step / speeds[k];
                var d1 = step / speeds[k + 1];
                var delta = nextU - previousU;
                var c2 = 3.0 * delta - 2.0 * d0 - d1;
                var c3 = d0 + d1 - 2.0 * delta;
                SetCell(cells, k, previousU, d0, c2, c3);
                for (var i = 1; i < CellChecks; i++)
                {
                    var w = (double)i / CellChecks;
                    checkCells[checks] = k;
                    checkU[checks] = math.saturate(previousU + w * (d0 + w * (c2 + w * c3)));
                    checkDistances[checks] = (k + w) * step;
                    checks++;
                }
            }
            var tolerance = CellTolerance * length;
            for (var c = 0; c < checks; c += 4)
            {
                var i1 = math.min(c + 1, checks - 1);
                var i2 = math.min(c + 2, checks - 1);
                var i3 = math.min(c + 3, checks - 1);
                var reached = DistanceAt(curve, check, leaves, split, new double4(checkU[c], checkU[i1], checkU[i2], checkU[i3]));
                var expected = new double4(checkDistances[c], checkDistances[i1], checkDistances[i2], checkDistances[i3]);
                var failed = math.abs(reached - expected) > tolerance;
                if (failed.x) arc->SolveCells |= 1 << checkCells[c];
                if (failed.y) arc->SolveCells |= 1 << checkCells[i1];
                if (failed.z) arc->SolveCells |= 1 << checkCells[i2];
                if (failed.w) arc->SolveCells |= 1 << checkCells[i3];
            }
        }

        static double4 DistanceAt(in ArcLength curve, in ArcCheckCurve check, in ArcLeaves leaves, double split, double4 u)
        {
            var count = leaves.Count;
            var j0 = ArcLeaves.Locate(leaves.Starts, count, u.x);
            var j1 = ArcLeaves.Locate(leaves.Starts, count, u.y);
            var j2 = ArcLeaves.Locate(leaves.Starts, count, u.z);
            var j3 = ArcLeaves.Locate(leaves.Starts, count, u.w);
            var starts = leaves.Starts;
            var distances = leaves.Distances;
            var scales = leaves.Scales;
            var start = new double4(starts[j0], starts[j1], starts[j2], starts[j3]);
            var distance = new double4(distances[j0], distances[j1], distances[j2], distances[j3]);
            var scale = new double4(scales[j0], scales[j1], scales[j2], scales[j3]);
            var reached = distance + scale * check.Gauss5((float4)start, (float4)u);
            var exact = scale == 0.0;
            if (!math.any(exact)) return reached;
            for (var lane = 0; lane < 4; lane++)
            {
                if (exact[lane]) reached[lane] = distance[lane] + curve.Between(start[lane], u[lane], split);
            }
            return reached;
        }

        static void SetUniformCells(float* cells)
        {
            for (var k = 0; k < SegmentArc.CellCount; k++) SetCell(cells, k, (double)k / SegmentArc.CellCount, 1.0 / SegmentArc.CellCount, 0.0, 0.0);
        }

        static void SetCell(float* cells, int k, double c0, double c1, double c2, double c3)
        {
            cells[k * 4] = (float)c0;
            cells[k * 4 + 1] = (float)c1;
            cells[k * 4 + 2] = (float)c2;
            cells[k * 4 + 3] = (float)c3;
        }
    }
}
