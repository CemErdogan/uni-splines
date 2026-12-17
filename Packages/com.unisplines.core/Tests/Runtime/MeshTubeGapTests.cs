using System.Collections;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshTubeGapTests : MeshFixture
    {
        static readonly MeshCheck Capped = new MeshCheck { Winding = true, Tangents = true, MinArea = 1e-9f };

        SplineTube Tube(SplineContainer spline, TubeCapMode cap, int sides = 8)
        {
            var tube = CreateGenerator<SplineTube>(spline);
            tube.Sides = sides;
            tube.CapMode = cap;
            tube.RebuildImmediate();
            return tube;
        }

        SplineContainer Circle()
        {
            var points = new ControlPoint[6];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = 2f * math.PI * i / points.Length;
                points[i] = new ControlPoint(new float3(4f * math.cos(angle), 0f, 4f * math.sin(angle)));
            }
            return CreateSpline(points, SplineType.CatmullRom, 10, true);
        }

        static int CapTrianglesEach(SplineTube tube)
        {
            return tube.CapRows == 0 ? 0 : (tube.CapRows - 1) * tube.Sides * 2 + tube.Sides;
        }

        static void AssertCounts(SplineTube tube, int caps)
        {
            var capRows = tube.CapRows;
            Assert.That(tube.VertexCount, Is.EqualTo((tube.RingCount + caps * capRows) * (tube.Sides + 1) + (capRows > 0 ? caps : 0)));
            Assert.That(tube.TriangleCount, Is.EqualTo(Strips(tube) * tube.Sides * 2 + caps * CapTrianglesEach(tube)));
        }

        static int RingAt(SplineTube tube, double percent)
        {
            var rings = tube.RingArray;
            for (var i = 0; i < rings.Length; i++)
            {
                if (math.abs(rings[i].Percent - percent) < 1e-6) return i;
            }
            return -1;
        }

        static float3 RowCentre(SplineTube tube, int ring)
        {
            var vertices = tube.Vertices;
            var columns = tube.Sides + 1;
            var sum = float3.zero;
            for (var j = 0; j < tube.Sides; j++) sum += vertices[ring * columns + j].Position;
            return sum / tube.Sides;
        }

        static void AssertSameMesh(SplineTube expected, SplineTube actual)
        {
            var a = expected.Vertices.ToArray();
            var b = actual.Vertices.ToArray();
            Assert.That(b.Length, Is.EqualTo(a.Length));
            for (var i = 0; i < a.Length; i++)
            {
                Assert.That(math.all(a[i].Position == b[i].Position) && math.all(a[i].Normal == b[i].Normal) && math.all(a[i].Tangent == b[i].Tangent) && math.all(a[i].Uv == b[i].Uv) && a[i].Color == b[i].Color, Is.True, $"vertex {i}");
            }
            Assert.That(MeshTestUtility.AllIndices(actual.Mesh), Is.EqualTo(MeshTestUtility.AllIndices(expected.Mesh)));
            Assert.That(actual.Mesh.bounds, Is.EqualTo(expected.Mesh.bounds));
        }

        [Test]
        public void EmptyGapLeavesTheMeshUnchanged([Values] TubeCapMode cap, [Values(0, 1, 2)] int kind)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var plain = Tube(spline, cap);
            var gapped = Tube(spline, cap);
            if (kind == 1) gapped.SetGap(0.5, 0.5);
            if (kind == 2) gapped.SetGap(0.7, 0.3);
            gapped.RebuildImmediate();
            AssertSameMesh(plain, gapped);
        }

        [Test]
        public void GapSplitsTheTubeIntoTwoCappedPieces([Values] TubeCapMode cap, [Values(3, 8)] int sides)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var plain = Tube(spline, cap, sides);
            var tube = Tube(spline, cap, sides);
            tube.SetGap(0.4, 0.6);
            tube.RebuildImmediate();
            var head = RingAt(tube, 0.4);
            var tail = RingAt(tube, 0.6);
            Assert.That(tail, Is.EqualTo(head + 1));
            Assert.That(tube.RingArray[tail].Strip, Is.EqualTo(-1));
            Assert.That(tube.RingCount, Is.LessThan(plain.RingCount));
            Assert.That(Strips(tube), Is.EqualTo(tube.RingCount - 2));
            AssertCounts(tube, cap == TubeCapMode.None ? 0 : 4);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            if (cap != TubeCapMode.None) MeshTestUtility.AssertWatertight(tube.Mesh);
        }

        [Test]
        public void GapEdgesLieOnTheCurveAndMoveSmoothly()
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Wave(6)), TubeCapMode.None, 12);
            tube.SetGap(0.33, 0.57);
            tube.RebuildImmediate();
            var head = RingAt(tube, 0.33);
            var tail = RingAt(tube, 0.57);
            Assert.That(head, Is.GreaterThan(0));
            Assert.That(math.distance(RowCentre(tube, head), tube.EvaluatePosition(0.33)), Is.LessThan(0.02f));
            Assert.That(math.distance(RowCentre(tube, tail), tube.EvaluatePosition(0.57)), Is.LessThan(0.02f));
            var before = RowCentre(tube, head);
            tube.SetGap(0.3301, 0.57);
            tube.RebuildImmediate();
            var moved = math.distance(RowCentre(tube, RingAt(tube, 0.3301)), before);
            Assert.That(moved, Is.GreaterThan(0f));
            Assert.That(moved, Is.LessThan(0.01f));
        }

        [Test]
        public void CapsSitAtTheGapEdges([Values(TubeCapMode.Flat, TubeCapMode.Round)] TubeCapMode cap)
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Wave(6)), cap);
            tube.SetGap(0.4, 0.6);
            tube.RebuildImmediate();
            var rings = tube.RingArray;
            var vertices = tube.Vertices;
            var head = RingAt(tube, 0.4);
            var edges = new[] { 0, head, head + 1, rings.Length - 1 };
            for (var k = 0; k < 4; k++)
            {
                var ring = rings[edges[k]];
                var apex = vertices[vertices.Length - 4 + k].Position;
                var outward = k % 2 == 1 ? ring.Forward : -ring.Forward;
                var expected = cap == TubeCapMode.Round ? ring.Radius : 0f;
                Assert.That(math.dot(apex - ring.Position, outward), Is.EqualTo(expected).Within(1e-3f), $"cap {k}");
                Assert.That(math.length(math.cross(apex - ring.Position, outward)), Is.LessThan(1e-3f), $"cap {k}");
            }
        }

        [Test]
        public void SurvivingRingsKeepTheirUVs([Values] UVMode mode)
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var plain = Tube(spline, TubeCapMode.Flat);
            var tube = Tube(spline, TubeCapMode.Flat);
            plain.UVMode = mode;
            tube.UVMode = mode;
            plain.SetClipRange(0.1, 0.9);
            tube.SetClipRange(0.1, 0.9);
            tube.UVTwist = 0.5f;
            plain.UVTwist = 0.5f;
            tube.SetGap(0.3, 0.45);
            plain.RebuildImmediate();
            tube.RebuildImmediate();
            var columns = tube.Sides + 1;
            var before = plain.Vertices;
            var after = tube.Vertices;
            var head = RingAt(tube, 0.3);
            var offset = plain.RingCount - tube.RingCount;
            for (var ring = 0; ring < tube.RingCount; ring++)
            {
                if (ring == head || ring == head + 1) continue;
                var source = ring < head ? ring : ring + offset;
                Assert.That(tube.RingArray[ring].Percent, Is.EqualTo(plain.RingArray[source].Percent), $"ring {ring}");
                for (var j = 0; j < columns; j++) Assert.That(after[ring * columns + j].Uv, Is.EqualTo(before[source * columns + j].Uv), $"ring {ring} column {j}");
            }
            var edgeU = after[head * columns].Uv.x;
            Assert.That(edgeU, Is.GreaterThanOrEqualTo(after[(head - 1) * columns].Uv.x));
            Assert.That(edgeU, Is.LessThanOrEqualTo(before[(head) * columns].Uv.x));
            Assert.That(after[(head + 1) * columns].Uv.x, Is.LessThanOrEqualTo(after[(head + 2) * columns].Uv.x));
        }

        [Test]
        public void GapAtTheClipEndsShortensOnePiece([Values] TubeCapMode cap)
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Wave(6)), cap);
            var caps = cap == TubeCapMode.None ? 0 : 2;
            tube.SetGap(0.0, 0.3);
            tube.RebuildImmediate();
            Assert.That(tube.RingArray[0].Percent, Is.EqualTo(0.3f).Within(2e-5f));
            AssertCounts(tube, caps);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            tube.SetGap(0.7, 1.0);
            tube.RebuildImmediate();
            Assert.That(tube.RingArray[tube.RingCount - 1].Percent, Is.EqualTo(0.7f).Within(2e-5f));
            AssertCounts(tube, caps);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            tube.SetGap(0.0000001, 0.5);
            tube.RebuildImmediate();
            AssertCounts(tube, caps);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            tube.SetGap(-1.0, 2.0);
            Assert.That(tube.GapFrom, Is.EqualTo(0.0));
            Assert.That(tube.GapTo, Is.EqualTo(1.0));
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.EqualTo(0));
            Assert.That(tube.TriangleCount, Is.EqualTo(0));
            Assert.That(tube.Mesh.vertexCount, Is.EqualTo(0));
            tube.SetGap(0.0, 0.0);
            tube.RebuildImmediate();
            Assert.That(tube.VertexCount, Is.GreaterThan(0));
        }

        [Test]
        public void GapOpensAClosedLoop([Values] TubeCapMode cap)
        {
            var tube = Tube(Circle(), cap);
            Assert.That(tube.CapRows, Is.EqualTo(0));
            tube.SetGap(0.4, 0.6);
            tube.RebuildImmediate();
            var joined = cap == TubeCapMode.None ? 0 : 2;
            AssertCounts(tube, joined);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            if (cap != TubeCapMode.None) MeshTestUtility.AssertWatertight(tube.Mesh);
            var head = RingAt(tube, 0.4);
            var vertices = tube.Vertices;
            if (cap != TubeCapMode.None)
            {
                var rings = tube.RingArray;
                Assert.That(math.dot(vertices[vertices.Length - 2].Position - rings[head + 1].Position, rings[head + 1].Forward), Is.LessThanOrEqualTo(1e-4f));
                Assert.That(math.dot(vertices[vertices.Length - 1].Position - rings[head].Position, rings[head].Forward), Is.GreaterThanOrEqualTo(-1e-4f));
            }
            tube.SetGap(0.0, 0.2);
            tube.RebuildImmediate();
            AssertCounts(tube, joined);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            if (cap != TubeCapMode.None) MeshTestUtility.AssertWatertight(tube.Mesh);
            tube.SetGap(0.8, 1.0);
            tube.RebuildImmediate();
            AssertCounts(tube, joined);
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
        }

        [Test]
        public void GapOnAClosedSquareCapsItsMiteredSeam([Values(0.0, 0.8)] double from)
        {
            var points = new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(6f, 0f, 0f)), new ControlPoint(new float3(6f, 0f, 6f)), new ControlPoint(new float3(0f, 0f, 6f)) };
            var tube = Tube(CreateSpline(points, SplineType.Linear, 4, true), TubeCapMode.Flat);
            tube.SetGap(from, from + 0.2);
            tube.RebuildImmediate();
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            MeshTestUtility.AssertWatertight(tube.Mesh);
        }

        [Test]
        public void GapPercentsAreRelativeToTheClipRange()
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Wave(6)), TubeCapMode.None, 12);
            tube.SetClipRange(0.2, 0.8);
            tube.SetGap(0.3, 0.5);
            tube.RebuildImmediate();
            Assert.That(math.distance(RowCentre(tube, RingAt(tube, 0.3)), tube.EvaluatePosition(0.3)), Is.LessThan(0.02f));
            Assert.That(math.distance(RowCentre(tube, RingAt(tube, 0.5)), tube.EvaluatePosition(0.5)), Is.LessThan(0.02f));
        }

        [Test]
        public void MultithreadedMatchesSingleThreaded([Values(TubeCapMode.None, TubeCapMode.Round)] TubeCapMode cap)
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Wave(8)), cap, 16);
            tube.SetGap(0.25, 0.6);
            tube.Multithreaded = false;
            tube.RebuildImmediate();
            var single = tube.Vertices.ToArray();
            var indices = MeshTestUtility.AllIndices(tube.Mesh);
            tube.Multithreaded = true;
            tube.RebuildImmediate();
            var parallel = tube.Vertices.ToArray();
            Assert.That(MeshTestUtility.AllIndices(tube.Mesh), Is.EqualTo(indices));
            Assert.That(parallel.Length, Is.EqualTo(single.Length));
            for (var i = 0; i < single.Length; i++) Assert.That(math.all(parallel[i].Position == single[i].Position) && math.all(parallel[i].Normal == single[i].Normal) && math.all(parallel[i].Uv == single[i].Uv), Is.True, $"vertex {i}");
        }

        [Test]
        public void GapOnACornerStaysValid([Values(0.0, 0.5, 1.0)] double offset)
        {
            var tube = Tube(CreateSpline(MeshTestUtility.Corner(), SplineType.Linear, 4), TubeCapMode.Flat);
            var corner = 0.5 + offset * 1e-6;
            tube.SetGap(corner, 0.75);
            tube.RebuildImmediate();
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            MeshTestUtility.AssertWatertight(tube.Mesh);
            tube.SetGap(0.25, corner);
            tube.RebuildImmediate();
            MeshTestUtility.Validate(tube.Mesh, tube.TriangleCount, Capped);
            MeshTestUtility.AssertWatertight(tube.Mesh);
        }

        [Test]
        public void BoundsShrinkToTheRemainingPieces()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var plain = Tube(spline, TubeCapMode.Round);
            var tube = Tube(spline, TubeCapMode.Round);
            tube.SetGap(0.5, 1.0);
            tube.RebuildImmediate();
            var bounds = tube.Mesh.bounds;
            Assert.That(bounds.max.x, Is.LessThan(plain.Mesh.bounds.max.x - 1f));
            var vertices = tube.Mesh.vertices;
            var min = (float3)vertices[0];
            var max = min;
            for (var i = 1; i < vertices.Length; i++)
            {
                min = math.min(min, vertices[i]);
                max = math.max(max, vertices[i]);
            }
            Assert.That(math.distance(min, bounds.min), Is.LessThan(1e-4f));
            Assert.That(math.distance(max, bounds.max), Is.LessThan(1e-4f));
        }

        [Test]
        public void ColliderFollowsTheGap()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(6));
            var tube = CreateObject("Tube").AddComponent<SplineTube>();
            var collider = tube.gameObject.AddComponent<MeshCollider>();
            tube.ColliderUpdateInterval = 0f;
            tube.Spline = spline;
            tube.RebuildImmediate();
            var middle = (Vector3)tube.EvaluatePosition(0.5);
            var origin = middle + Vector3.up * 5f;
            Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin, Vector3.down), out _, 10f), Is.True);
            tube.SetGap(0.4, 0.6);
            tube.RebuildImmediate();
            Assert.That(collider.sharedMesh, Is.SameAs(tube.Mesh));
            Physics.SyncTransforms();
            Assert.That(collider.Raycast(new Ray(origin, Vector3.down), out _, 10f), Is.False);
        }

        [UnityTest]
        public IEnumerator TweeningTheGapEveryFrameAllocatesNothing()
        {
            var spline = CreateSpline(MeshTestUtility.Wave(12));
            var tubes = new SplineTube[4];
            for (var i = 0; i < tubes.Length; i++)
            {
                tubes[i] = Tube(spline, (TubeCapMode)(i % 3));
                tubes[i].Multithreaded = i % 2 == 0;
            }
            tubes[3].gameObject.AddComponent<MeshCollider>();
            tubes[3].ColliderUpdateInterval = 0f;
            var closed = Tube(Circle(), TubeCapMode.Round);
            var probe = CreateObject("Probe").AddComponent<PhaseProbe>();
            var frame = 0;
            var buildsBefore = 0;
            var window = new FrameAllocationWindow();
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                spline.SetPointPosition(frame % 12, new float3((frame % 12) * 2f, 1f + frame * 0.01f, 0f), SplineSpace.Local);
                var half = 0.5 * (frame % 40) / 40.0;
                for (var i = 0; i < tubes.Length; i++) tubes[i].SetGap(0.5 - half, 0.5 + half);
                closed.SetGap(0.3 - 0.5 * half, 0.3 + half);
                SplineSystem.Step(UpdateMode.Update);
                window.End();
            };
            for (var i = 0; i < 30; i++) yield return null;
            for (var i = 0; i < tubes.Length; i++) buildsBefore += tubes[i].GenerateCount;
            yield return window.Measure();
            probe.OnUpdate = null;
            var builds = -buildsBefore;
            for (var i = 0; i < tubes.Length; i++) builds += tubes[i].GenerateCount;
            Debug.Log($"[perf] playmode-tube-gap-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames, {builds} rebuilds");
            Assert.That(builds, Is.GreaterThanOrEqualTo(window.MeasuredFrames * tubes.Length));
            Assert.That(tubes[3].ColliderUpdateCount, Is.GreaterThan(60));
            window.AssertNoAllocation();
        }
    }
}
