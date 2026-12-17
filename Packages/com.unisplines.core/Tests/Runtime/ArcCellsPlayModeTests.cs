using NUnit.Framework;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace UniSplines.Tests
{
    public class ArcCellsPlayModeTests : MeshFixture
    {
        static int MissingCells(SplineContainer spline)
        {
            var arcs = spline.Native.Arcs;
            var missing = 0;
            for (var s = 0; s < arcs.Length; s++)
            {
                if (arcs[s].SolveCells == SegmentArc.NoCells) missing++;
            }
            return missing;
        }

        [Test]
        public void SplineReadOnlyByMeshesSkipsCellsUntilADistanceQueryNeedsThem()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(8));
            Assert.That(MissingCells(spline), Is.EqualTo(0));
            CreateGenerator<SplineTube>(spline);
            spline.SetPointPosition(3, new float3(6f, 2f, 0.5f), SplineSpace.Local);
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(4));
            spline.SetPoints(MeshTestUtility.Wave(8, 2.5f), SplineSpace.Local);
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(spline.Native.SegmentCount));
            var length = spline.Length;
            var distance = 0.37 * length;
            var before = spline.EvaluatePosition(spline.GetPercent(distance));
            var travelled = spline.EvaluatePosition(spline.Travel(0.2, 0.3f * length));
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(0));
            Assert.That(spline.Length, Is.EqualTo(length));
            Assert.That(math.distance(spline.EvaluatePosition(spline.GetPercent(distance)), before), Is.LessThan(1e-5f * length));
            Assert.That(math.distance(spline.EvaluatePosition(spline.Travel(0.2, 0.3f * length)), travelled), Is.LessThan(1e-5f * length));
            spline.SetPointPosition(4, new float3(8f, -1f, 0.5f), SplineSpace.Local);
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(0));
        }

        [Test]
        public void OtherConsumersKeepCells()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(8));
            CreateGenerator<SplineTube>(spline);
            CreateObject("Length").AddComponent<SplineLength>().Spline = spline;
            spline.SetPointPosition(3, new float3(6f, 2f, 0.5f), SplineSpace.Local);
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(0));
        }

        [Test]
        public void UniformSplineKeepsCellsWithMeshesOnly()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(8));
            spline.SampleMode = SampleMode.Uniform;
            CreateGenerator<SplineTube>(spline);
            spline.SetPointPosition(3, new float3(6f, 2f, 0.5f), SplineSpace.Local);
            spline.RebuildImmediate();
            Assert.That(MissingCells(spline), Is.EqualTo(0));
        }

        [BurstCompile(FloatPrecision.Medium, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance, CompileSynchronously = true, DisableSafetyChecks = true)]
        struct DistanceJob : IJob
        {
            public NativeSpline Spline;
            public NativeArray<double> Percents;
            public NativeArray<double> Distances;

            public void Execute()
            {
                var length = Spline.Length;
                for (var i = 0; i < Percents.Length; i++)
                {
                    Percents[i] = Spline.GetPercent(length * (i + 0.5) / Percents.Length);
                    Distances[i] = Spline.GetDistance((i + 0.5) / Percents.Length);
                }
            }
        }

        SplineContainer StaticMeshOnlySpline(out SplineTube tube)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(8));
            tube = CreateGenerator<SplineTube>(spline);
            spline.SetPoints(MeshTestUtility.Wave(8, 2.5f), SplineSpace.Local);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(spline.NativeHandle.MissingCells, Is.True);
            Assert.That(spline.NativeHandle.CellsDemanded, Is.False);
            return spline;
        }

        static int Missing(SplineContainer spline)
        {
            var arcs = spline.NativeHandle.Arcs;
            var missing = 0;
            for (var s = 0; s < arcs.Length; s++)
            {
                if (arcs[s].SolveCells == SegmentArc.NoCells) missing++;
            }
            return missing;
        }

        [Test]
        public void StaticMeshOnlySplineHealsOnTheNextMainThreadQuery()
        {
            var spline = StaticMeshOnlySpline(out var tube);
            var builds = tube.GenerateCount;
            var version = spline.Version;
            var length = spline.Length;
            var percents = new double[9];
            var distances = new double[9];
            var positions = new float3[9];
            for (var i = 0; i < percents.Length; i++)
            {
                percents[i] = spline.GetPercent(length * i / 8.0);
                distances[i] = spline.GetDistance(i / 8.0);
                positions[i] = spline.EvaluatePositionAtDistance(length * i / 8.0);
            }
            Assert.That(Missing(spline), Is.EqualTo(0));
            Assert.That(spline.NativeHandle.MissingCells, Is.False);
            for (var i = 0; i < percents.Length; i++)
            {
                Assert.That(spline.GetPercent(length * i / 8.0), Is.EqualTo(percents[i]), $"percent {i}");
                Assert.That(spline.GetDistance(i / 8.0), Is.EqualTo(distances[i]), $"distance {i}");
                Assert.That(spline.EvaluatePositionAtDistance(length * i / 8.0), Is.EqualTo(positions[i]), $"position {i}");
            }
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(spline.Version, Is.EqualTo(version));
            Assert.That(tube.GenerateCount, Is.EqualTo(builds));
        }

        [Test]
        public void StaticMeshOnlySplineHealsOnTheNextStepAfterAJobQuery()
        {
            var spline = StaticMeshOnlySpline(out var tube);
            var builds = tube.GenerateCount;
            var version = spline.Version;
            using var percents = new NativeArray<double>(32, Allocator.TempJob);
            using var distances = new NativeArray<double>(32, Allocator.TempJob);
            using var percentsAfter = new NativeArray<double>(32, Allocator.TempJob);
            using var distancesAfter = new NativeArray<double>(32, Allocator.TempJob);
            new DistanceJob { Spline = spline.Native, Percents = percents, Distances = distances }.Schedule().Complete();
            Assert.That(spline.NativeHandle.CellsDemanded, Is.True);
            Assert.That(Missing(spline), Is.GreaterThan(0));
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(Missing(spline), Is.EqualTo(0));
            Assert.That(spline.Version, Is.EqualTo(version));
            new DistanceJob { Spline = spline.NativeHandle, Percents = percentsAfter, Distances = distancesAfter }.Schedule().Complete();
            for (var i = 0; i < percents.Length; i++)
            {
                Assert.That(percentsAfter[i], Is.EqualTo(percents[i]), $"percent {i}");
                Assert.That(distancesAfter[i], Is.EqualTo(distances[i]), $"distance {i}");
            }
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(tube.GenerateCount, Is.EqualTo(builds));
        }

        [Test]
        public void SubscribingADistanceReaderFillsCells()
        {
            var spline = StaticMeshOnlySpline(out _);
            CreateObject("Length").AddComponent<SplineLength>().Spline = spline;
            Assert.That(Missing(spline), Is.EqualTo(0));
            Assert.That(spline.NativeHandle.MissingCells, Is.False);
        }

        [Test]
        public void LoftAndClippedUniformClampTubeCountAsDistanceReaders()
        {
            var loftSpline = CreateSpline(MeshTestUtility.Wave(8));
            CreateGenerator<SplineLoft>(loftSpline);
            loftSpline.SetPoints(MeshTestUtility.Wave(8, 2.5f), SplineSpace.Local);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(Missing(loftSpline), Is.EqualTo(0));
            var tubeSpline = CreateSpline(MeshTestUtility.Wave(8));
            var tube = CreateGenerator<SplineTube>(tubeSpline);
            tube.UVMode = UVMode.UniformClamp;
            tube.ClipFrom = 0.2;
            tubeSpline.SetPoints(MeshTestUtility.Wave(8, 2.5f), SplineSpace.Local);
            SplineSystem.Step(UpdateMode.Update);
            Assert.That(Missing(tubeSpline), Is.EqualTo(0));
        }

        [Test]
        public void UnclippedUniformClampTubeNeedsNoCells()
        {
            var spline = StaticMeshOnlySpline(out var tube);
            tube.UVMode = UVMode.UniformClamp;
            SplineSystem.Step(UpdateMode.Update);
            tube.RebuildImmediate();
            Assert.That(spline.NativeHandle.CellsDemanded, Is.False);
            Assert.That(Missing(spline), Is.GreaterThan(0));
        }
    }
}
