using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class ArcTierTests
    {
        const double Bound = 1e-6;

        static ControlPoint[] Rope(uint seed, int count, float spacing, float sway, float scale)
        {
            var random = new Unity.Mathematics.Random(seed);
            var phase = random.NextFloat(0f, 6.2f);
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var sag = 0.6f * math.sin(math.PI * i / (count - 1));
                var bend = sway * math.sin(phase + i * 0.4f);
                points[i] = new ControlPoint(scale * new float3(i * spacing, -sag + 0.05f * math.cos(phase * 1.7f + i), bend));
            }
            return points;
        }

        static ControlPoint[] ThirdHandles(uint seed, int count, float noise)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = TestSplines.RandomPoints(seed, count);
            for (var i = 0; i < count; i++)
            {
                points[i].TangentIn = i > 0 ? (points[i - 1].Position - points[i].Position) / 3f + random.NextFloat3(-noise, noise) : float3.zero;
                points[i].TangentOut = i + 1 < count ? (points[i + 1].Position - points[i].Position) / 3f + random.NextFloat3(-noise, noise) : float3.zero;
            }
            return points;
        }

        static ControlPoint[] MidpointHandles(uint seed, int count)
        {
            var points = TestSplines.RandomPoints(seed, count);
            for (var i = 0; i < count; i++)
            {
                points[i].TangentIn = i > 0 ? 0.5f * (points[i - 1].Position - points[i].Position) : float3.zero;
                points[i].TangentOut = i + 1 < count ? 0.5f * (points[i + 1].Position - points[i].Position) : float3.zero;
            }
            return points;
        }

        static ControlPoint[] Loops(uint seed, int count)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var size = random.NextFloat(1f, 4f);
                points[i] = new ControlPoint(new float3(i * 2f, 0f, random.NextFloat(-0.5f, 0.5f)))
                {
                    Mode = TangentMode.Broken,
                    TangentOut = new float3(size * 2f, size * 2f, random.NextFloat(-1f, 1f)),
                    TangentIn = new float3(size * 2f, -size * 2f, random.NextFloat(-1f, 1f))
                };
            }
            return points;
        }

        static ControlPoint[] NearDuplicates(uint seed, int count)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = new ControlPoint[count];
            var position = float3.zero;
            for (var i = 0; i < count; i++)
            {
                position += i % 3 == 1 ? random.NextFloat3(-1e-5f, 1e-5f) : random.NextFloat3(-2f, 2f);
                points[i] = new ControlPoint(position) { Mode = TangentMode.Broken, TangentIn = random.NextFloat3(-0.3f, 0.3f), TangentOut = random.NextFloat3(-0.3f, 0.3f) };
            }
            return points;
        }

        static void Check(string name, ControlPoint[] points, SplineType type, float alpha, int minimumSmooth)
        {
            using var owner = TestSplines.Create(points, type, false, alpha);
            var spline = owner;
            spline.SampleRate = 7;
            spline.Rebuild();
            var data = spline.Data;
            var starts = spline.SegmentSampleStarts;
            var smooth = 0;
            var measured = 0;
            var smoothLength = 0.0;
            var exactLength = 0.0;
            var nodes = 0.0;
            var baked = 0.0;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var segment = spline.Segments[s];
                var arc = spline.Arcs[s];
                var reference = ArcNodeAccuracyTests.Build(segment);
                var length = reference.Cumulative[reference.Cumulative.Count - 1];
                if (length <= 1e-12) continue;
                measured++;
                var isSmooth = !(math.all(segment.C2 == 0f) && math.all(segment.C3 == 0f)) && new ArcCheckCurve(segment).Quarters(out _, out _);
                if (isSmooth) smooth++;
                var lengthError = math.abs(arc.Length - length) / length;
                Assert.That(lengthError, Is.LessThan(Bound), $"{name} segment={s} length smooth={isSmooth}");
                if (isSmooth) smoothLength = math.max(smoothLength, lengthError);
                else exactLength = math.max(exactLength, lengthError);
                for (var k = 1; k < SegmentArc.CellCount; k++)
                {
                    var error = math.abs(ArcNodeAccuracyTests.At(segment, reference, arc.Cells[k * 4]) - k * (double)arc.Length / SegmentArc.CellCount) / length;
                    nodes = math.max(nodes, error);
                    Assert.That(error, Is.LessThan(Bound), $"{name} segment={s} node={k} smooth={isSmooth}");
                }
                var count = starts[s + 1] - starts[s];
                for (var k = 0; k < count; k++)
                {
                    var local = data->SampleLocalDistances.Ptr[starts[s] + k];
                    var error = math.abs(local - ArcNodeAccuracyTests.At(segment, reference, (double)k / count)) / length;
                    baked = math.max(baked, error);
                    Assert.That(error, Is.LessThan(Bound), $"{name} segment={s} sample={k} smooth={isSmooth}");
                }
            }
            Debug.Log($"[accuracy] arc-tier-{name} smooth={smooth}/{measured} length-max smooth={smoothLength:E2} exact={exactLength:E2} nodes-max={nodes:E2} baked-max={baked:E2}");
            Assert.That(smooth, Is.GreaterThanOrEqualTo(minimumSmooth), name);
        }

        [Test]
        public void SmoothTierMatchesReferenceOnRopes()
        {
            Check("rope", Rope(1, 40, 0.25f, 0.15f, 1f), SplineType.CatmullRom, 0.5f, 30);
            Check("rope-tight", Rope(2, 40, 0.25f, 0.6f, 1f), SplineType.CatmullRom, 0.5f, 1);
            Check("rope-tiny", Rope(3, 40, 0.25f, 0.15f, 1e-4f), SplineType.CatmullRom, 0.5f, 30);
            Check("rope-huge", Rope(4, 40, 0.25f, 0.15f, 1e4f), SplineType.CatmullRom, 0.5f, 30);
            Check("rope-uniform", Rope(5, 40, 0.25f, 0.3f, 1f), SplineType.CatmullRom, 0f, 1);
            Check("rope-chordal", Rope(6, 40, 0.25f, 0.3f, 1f), SplineType.CatmullRom, 1f, 1);
            Check("rope-bspline", Rope(7, 40, 0.25f, 0.3f, 1f), SplineType.BSpline, 0.5f, 30);
        }

        [Test]
        public void SmoothTierMatchesReferenceOnWildSegments()
        {
            Check("catmull-rom-alpha0", TestSplines.RandomPoints(601, 120), SplineType.CatmullRom, 0f, 0);
            Check("catmull-rom-alpha05", TestSplines.RandomPoints(602, 120), SplineType.CatmullRom, 0.5f, 0);
            Check("catmull-rom-alpha1", TestSplines.RandomPoints(603, 120), SplineType.CatmullRom, 1f, 0);
            Check("bspline", TestSplines.RandomPoints(604, 120), SplineType.BSpline, 0.5f, 0);
            Check("linear", TestSplines.RandomPoints(605, 60), SplineType.Linear, 0.5f, 0);
            Check("bezier-short-handles", ArcNodeAccuracyTests.Wild(606, 120, 1.5f, 0f), SplineType.Bezier, 0.5f, 0);
            Check("bezier-third-handles", ThirdHandles(614, 120, 0.4f), SplineType.Bezier, 0.5f, 30);
            Check("bezier-wild", ArcNodeAccuracyTests.Wild(607, 120, 15f, 0f), SplineType.Bezier, 0.5f, 0);
            Check("bezier-huge-handles", ArcNodeAccuracyTests.Wild(608, 120, 300f, 0f), SplineType.Bezier, 0.5f, 0);
            Check("bezier-one-sided", ArcNodeAccuracyTests.Wild(609, 120, 5f, 0.5f), SplineType.Bezier, 0.5f, 0);
            Check("bezier-midpoint-handles", MidpointHandles(610, 60), SplineType.Bezier, 0.5f, 0);
            Check("bezier-loops", Loops(611, 60), SplineType.Bezier, 0.5f, 0);
            Check("catmull-rom-near-duplicates", NearDuplicates(612, 90), SplineType.CatmullRom, 0.5f, 0);
            Check("bezier-near-duplicates", NearDuplicates(613, 90), SplineType.Bezier, 0.5f, 0);
        }

        [Test]
        public void SmoothTierMatchesReferenceNearTheGate()
        {
            Check("bezier-third-handles-noisy", ThirdHandles(621, 400, 0.8f), SplineType.Bezier, 0.5f, 10);
            Check("bezier-third-handles-noisier", ThirdHandles(622, 400, 1.5f), SplineType.Bezier, 0.5f, 1);
            Check("rope-bends", Rope(623, 400, 0.25f, 1.2f, 1f), SplineType.CatmullRom, 0.5f, 30);
            Check("rope-coils", Rope(624, 400, 0.08f, 0.5f, 1f), SplineType.CatmullRom, 0.5f, 1);
        }

        [Test]
        public void SegmentsWithASlowPointUseTheExactTier()
        {
            var cusp = new[]
            {
                new ControlPoint(new float3(1f, -1f, 0f)) { TangentOut = new float3(-4f / 3f, 2f, 0f) },
                new ControlPoint(new float3(1f, 1f, 0f)) { TangentIn = new float3(-4f / 3f, -2f, 0f) }
            };
            var zeroEnd = new[]
            {
                new ControlPoint(new float3(0f)) { TangentOut = float3.zero },
                new ControlPoint(new float3(3f, 0f, 0f)) { TangentIn = new float3(-1f, 2f, 0f) }
            };
            var loop = new[]
            {
                new ControlPoint(new float3(0f)) { Mode = TangentMode.Broken, TangentOut = new float3(4f, 4f, 0f) },
                new ControlPoint(new float3(1f, 0f, 0f)) { Mode = TangentMode.Broken, TangentIn = new float3(-4f, 4f, 0f) }
            };
            var tiny = new[] { new ControlPoint(new float3(0f)) { TangentOut = new float3(1e-17f, 0f, 0f) }, new ControlPoint(new float3(1e-16f, 1e-16f, 0f)) { TangentIn = new float3(0f, -1e-17f, 0f) } };
            var sets = new[] { cusp, zeroEnd, loop, tiny };
            for (var i = 0; i < sets.Length; i++)
            {
                using var spline = TestSplines.Create(sets[i], SplineType.Bezier, false);
                Assert.That(new ArcCheckCurve(spline.Segments[0]).Quarters(out _, out _), Is.False, $"set {i}");
            }
        }

        static NativeSpline WithoutCells(ControlPoint[] points, SplineType type, bool closed)
        {
            var spline = new NativeSpline(Allocator.Persistent) { Type = type, Closed = closed, InverseCells = false };
            spline.SetPoints(points);
            spline.Rebuild();
            return spline;
        }

        static ControlPoint[] QueryPoints(int set)
        {
            if (set == 0) return TestSplines.RandomPoints(701, 8);
            if (set == 1) return Rope(702, 12, 0.25f, 0.2f, 1f);
            return ArcNodeAccuracyTests.Wild(703, 8, 15f, 0.5f);
        }

        [Test]
        public void QueriesWithoutCellsMatchQueriesWithCells([Values] SplineType type, [Values(false, true)] bool closed, [Values(0, 1, 2)] int set)
        {
            var points = QueryPoints(set);
            using var cellsOwner = TestSplines.Create(points, type, closed);
            using var bareOwner = WithoutCells(points, type, closed);
            var cells = cellsOwner;
            var bare = bareOwner;
            var length = cells.Length;
            Assert.That(bare.Length, Is.EqualTo(length));
            var curved = false;
            for (var s = 0; s < bare.SegmentCount; s++)
            {
                Assert.That(bare.Arcs[s].Length, Is.EqualTo(cells.Arcs[s].Length), $"segment {s}");
                var segment = bare.Segments[s];
                if (math.all(segment.C2 == 0f) && math.all(segment.C3 == 0f)) continue;
                curved = true;
                Assert.That(bare.Arcs[s].SolveCells, Is.EqualTo(SegmentArc.NoCells), $"segment {s}");
            }
            Assert.That(bare.Data->CellsDemanded, Is.EqualTo(0));
            var distances = new double[61];
            for (var i = 0; i < distances.Length; i++) distances[i] = (i / 60.0 * 1.2 - 0.1) * length;
            var samples = new CurveSample[distances.Length];
            bare.EvaluateAtDistance(distances, samples);
            var tolerance = 2e-5f * length;
            for (var i = 0; i < distances.Length; i++)
            {
                var percent = bare.GetPercent(distances[i]);
                Assert.That(math.distance(bare.EvaluatePosition(percent), cells.EvaluatePosition(cells.GetPercent(distances[i]))), Is.LessThan(tolerance), $"distance {i}");
                Assert.That(math.distance(samples[i].Position, bare.EvaluatePosition(percent)), Is.LessThan(1e-5f * length), $"batch {i}");
                var t = i / 60.0;
                Assert.That(bare.GetDistance(t), Is.EqualTo(cells.GetDistance(t)).Within(2e-6 * length), $"percent {i}");
                var travelled = bare.Travel(t, 0.37f * length, out var moved);
                cells.Travel(t, 0.37f * length, out var cellsMoved);
                Assert.That(moved, Is.EqualTo(cellsMoved).Within(1e-5f * length), $"moved {i}");
                Assert.That(math.distance(bare.EvaluatePosition(travelled), cells.EvaluatePosition(cells.Travel(t, 0.37f * length))), Is.LessThan(tolerance), $"travel {i}");
            }
            Assert.That(bare.CalculateLength(0.21, 0.83), Is.EqualTo(cells.CalculateLength(0.21, 0.83)).Within(2e-6f * length));
            Assert.That(bare.Data->CellsDemanded, Is.EqualTo(curved ? 1 : 0));
        }

        [Test]
        public void InverseWithoutCellsMatchesReference([Values] SplineType type, [Values(false, true)] bool refine)
        {
            var points = TestSplines.RandomPoints(711, 7);
            using var owner = WithoutCells(points, type, false);
            var spline = owner;
            spline.RefineArcLength = refine;
            var limit = refine ? 3e-6 : 2e-5;
            var random = new Unity.Mathematics.Random(712);
            var distances = spline.SegmentDistances;
            var worst = 0.0;
            for (var s = 0; s < spline.SegmentCount; s++)
            {
                var length = distances[s + 1] - distances[s];
                for (var q = 0; q < 24; q++)
                {
                    var local = length * random.NextDouble(0.001, 0.999);
                    var scaled = spline.GetPercent(distances[s] + local) * spline.SegmentCount;
                    var segment = math.min((int)math.floor(scaled), spline.SegmentCount - 1);
                    Assert.That(segment, Is.EqualTo(s));
                    var reached = ReferenceCurves.ArcLength(points, type, false, 0.5, s, 0.0, scaled - segment, 128);
                    var error = math.abs(reached - local) / length;
                    worst = math.max(worst, error);
                    Assert.That(error, Is.LessThan(limit), $"{type} segment={s}");
                }
            }
            Debug.Log($"[accuracy] inverse-without-cells-{type}{(refine ? "-refined" : "")} max={worst:E2}");
        }

        [Test]
        public void DemandedCellsAreBuiltOnTheNextRebuild()
        {
            var points = TestSplines.RandomPoints(721, 9);
            using var owner = WithoutCells(points, SplineType.CatmullRom, false);
            var spline = owner;
            var lengths = new float[spline.SegmentCount];
            for (var s = 0; s < lengths.Length; s++) lengths[s] = spline.Arcs[s].Length;
            var expected = spline.GetPercent(0.4 * spline.Length);
            Assert.That(spline.Data->CellsDemanded, Is.EqualTo(1));
            var version = spline.Version;
            Assert.That(spline.Rebuild(), Is.False);
            Assert.That(spline.Version, Is.EqualTo(version));
            using var reference = TestSplines.Create(points, SplineType.CatmullRom, false);
            for (var s = 0; s < lengths.Length; s++)
            {
                Assert.That(spline.Arcs[s].SolveCells, Is.Not.EqualTo(SegmentArc.NoCells));
                Assert.That(spline.Arcs[s].Length, Is.EqualTo(lengths[s]));
                Assert.That(SameBytes(spline.Arcs[s], reference.Arcs[s]), Is.True, $"segment {s}");
            }
            Assert.That(spline.GetPercent(0.4 * spline.Length), Is.EqualTo(expected));
            Assert.That(spline.Data->MissingCells, Is.False);
            Assert.That(spline.Rebuild(), Is.False);
        }

        [Test]
        public void DemandFromDistanceToPercentFillsCells([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(722, 9);
            using var owner = WithoutCells(points, type, closed);
            var spline = owner;
            var percents = new double[41];
            var distances = new double[41];
            for (var i = 0; i < percents.Length; i++) distances[i] = spline.GetDistance(i / 40.0);
            var length = spline.CalculateLength(0.13, 0.71);
            var curved = spline.Data->CellsDemanded != 0;
            for (var i = 0; i < percents.Length; i++) percents[i] = spline.GetPercent(distances[i]);
            Assert.That(spline.Rebuild(), Is.False);
            using var reference = TestSplines.Create(points, type, closed);
            for (var s = 0; s < spline.SegmentCount; s++) Assert.That(SameBytes(spline.Arcs[s], reference.Arcs[s]), Is.True, $"segment {s}");
            for (var i = 0; i < percents.Length; i++)
            {
                Assert.That(spline.GetDistance(i / 40.0), Is.EqualTo(distances[i]), $"distance {i}");
                Assert.That(spline.GetPercent(distances[i]), Is.EqualTo(percents[i]), $"percent {i}");
            }
            Assert.That(spline.CalculateLength(0.13, 0.71), Is.EqualTo(length));
            Assert.That(curved, Is.EqualTo(type != SplineType.Linear));
        }

        static bool SameBytes(SegmentArc a, SegmentArc b)
        {
            return UnsafeUtility.MemCmp(&a, &b, sizeof(SegmentArc)) == 0;
        }

        [Test]
        public void UniformModeAlwaysBuildsCells()
        {
            var points = TestSplines.RandomPoints(731, 9);
            using var owner = WithoutCells(points, SplineType.CatmullRom, false);
            var spline = owner;
            Assert.That(spline.Arcs[2].SolveCells, Is.EqualTo(SegmentArc.NoCells));
            spline.SampleMode = SampleMode.Uniform;
            spline.Rebuild();
            for (var s = 0; s < spline.SegmentCount; s++) Assert.That(spline.Arcs[s].SolveCells, Is.Not.EqualTo(SegmentArc.NoCells));
            Assert.That(spline.Data->CellsDemanded, Is.EqualTo(0));
        }

        [Test]
        public void PartialRebuildWithoutCellsEqualsFullRebuild([Values] SplineType type, [Values(false, true)] bool closed)
        {
            var points = TestSplines.RandomPoints(741, 10);
            using var partialOwner = WithoutCells(points, type, closed);
            var partial = partialOwner;
            points[4].Position += new float3(0.7f, -0.3f, 0.2f);
            partial.SetPoint(4, points[4]);
            partial.Rebuild();
            using var full = WithoutCells(points, type, closed);
            for (var s = 0; s < full.SegmentCount; s++)
            {
                var a = partial.Arcs[s];
                var b = full.Arcs[s];
                Assert.That(a.Length, Is.EqualTo(b.Length), $"segment {s}");
                Assert.That(a.SplitU, Is.EqualTo(b.SplitU), $"segment {s}");
                Assert.That(a.SolveCells, Is.EqualTo(b.SolveCells), $"segment {s}");
                for (var k = 0; k < SegmentArc.CellCount * 4; k++) Assert.That(a.Cells[k], Is.EqualTo(b.Cells[k]), $"segment {s} cell {k}");
            }
            for (var i = 0; i < full.SampleCount; i++) Assert.That(partial.BakedSamples[i], Is.EqualTo(full.BakedSamples[i]), $"sample {i}");
        }
    }
}
