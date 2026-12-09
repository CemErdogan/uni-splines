using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class Collider2DPlayModeTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer Line(float length)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(length, 0f, 0f)) });
            spline.RebuildImmediate();
            return spline;
        }

        SplineContainer Ring(float radius)
        {
            var spline = Create("Ring").AddComponent<SplineContainer>();
            var points = new ControlPoint[8];
            for (var i = 0; i < points.Length; i++)
            {
                var angle = i * math.PI * 2f / points.Length;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, math.sin(angle) * radius, 0f)) { Normal = new float3(0f, 0f, -1f) };
            }
            spline.Closed = true;
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        T CreateUser<T>(SplineContainer spline) where T : SplineConsumer
        {
            var user = Create("Collider").AddComponent<T>();
            user.Spline = spline;
            user.RebuildImmediate();
            return user;
        }

        static float SignedArea(Vector2[] points)
        {
            var area = 0f;
            for (var i = 0; i < points.Length; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Length];
                area += a.x * b.y - b.x * a.y;
            }
            return area * 0.5f;
        }

        static void AssertClose(Vector2 expected, Vector2 actual, float tolerance = 1e-4f)
        {
            Assert.That(Vector2.Distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void PathModeOutlinesTheSplineWithTheGivenWidth()
        {
            var user = CreateUser<SplinePolygonCollider2D>(Line(10f));
            user.Size = 2f;
            user.RebuildImmediate();
            var collider = user.Collider;
            var count = user.SampleCount;
            Assert.That(collider.pathCount, Is.EqualTo(1));
            var path = collider.GetPath(0);
            Assert.That(path.Length, Is.EqualTo(2 * count));
            AssertClose(new Vector2(0f, 1f), path[0]);
            AssertClose(new Vector2(10f, 1f), path[count - 1]);
            AssertClose(new Vector2(10f, -1f), path[count]);
            AssertClose(new Vector2(0f, -1f), path[2 * count - 1]);
            for (var i = 0; i < path.Length; i++) Assert.That(math.abs(path[i].y), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(SignedArea(path), Is.EqualTo(-20f).Within(1e-3f));
            user.Offset = 0.5f;
            user.RebuildImmediate();
            path = collider.GetPath(0);
            AssertClose(new Vector2(0f, 0.5f), path[0]);
            AssertClose(new Vector2(0f, -1.5f), path[2 * count - 1]);
        }

        [Test]
        public void ClosedSplineInPathModeMakesARingWithAHole()
        {
            var user = CreateUser<SplinePolygonCollider2D>(Ring(3f));
            user.Size = 0.5f;
            user.RebuildImmediate();
            var collider = user.Collider;
            Assert.That(collider.pathCount, Is.EqualTo(2));
            var left = collider.GetPath(0);
            var right = collider.GetPath(1);
            Assert.That(left.Length, Is.EqualTo(user.SampleCount - 1));
            Assert.That(right.Length, Is.EqualTo(user.SampleCount - 1));
            var area = math.abs(math.abs(SignedArea(left)) - math.abs(SignedArea(right)));
            var expected = math.PI * (3.25f * 3.25f - 2.75f * 2.75f);
            Assert.That(area, Is.EqualTo(expected).Within(expected * 0.05f));
        }

        [Test]
        public void SurfaceModeIsTheSplinePolyline()
        {
            var spline = Ring(3f);
            var colliderObject = Create("Surface");
            colliderObject.transform.position = new Vector3(1f, 2f, 0f);
            var user = colliderObject.AddComponent<SplinePolygonCollider2D>();
            user.Mode = PolygonColliderMode.Surface;
            user.Spline = spline;
            user.RebuildImmediate();
            var path = user.Collider.GetPath(0);
            Assert.That(user.Collider.pathCount, Is.EqualTo(1));
            Assert.That(path.Length, Is.EqualTo(user.SampleCount - 1));
            for (var i = 0; i < path.Length; i++)
            {
                user.GetSample(i, out var sample);
                AssertClose(new Vector2(sample.Position.x - 1f, sample.Position.y - 2f), path[i]);
            }
        }

        [Test]
        public void EdgeColliderFollowsTheSplineWithOffset()
        {
            var user = CreateUser<SplineEdgeCollider2D>(Line(6f));
            var points = user.Collider.points;
            Assert.That(points.Length, Is.EqualTo(user.SampleCount));
            for (var i = 0; i < points.Length; i++)
            {
                user.GetSample(i, out var sample);
                AssertClose(new Vector2(sample.Position.x, sample.Position.y), points[i]);
            }
            user.Offset = 0.5f;
            user.RebuildImmediate();
            points = user.Collider.points;
            for (var i = 0; i < points.Length; i++) Assert.That(points[i].y, Is.EqualTo(-0.5f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator UpdateIntervalThrottlesRuntimeUpdates()
        {
            var spline = Line(6f);
            var user = CreateUser<SplineEdgeCollider2D>(spline);
            user.UpdateInterval = 1000f;
            yield return null;
            var initial = user.Collider.points[user.Collider.pointCount - 1];
            spline.SetPointPosition(1, new float3(6f, 3f, 0f));
            for (var i = 0; i < 5; i++) yield return null;
            AssertClose(initial, user.Collider.points[user.Collider.pointCount - 1]);
            user.UpdateInterval = 0.05f;
            var frames = 0;
            while (frames < 600 && Vector2.Distance(user.Collider.points[user.Collider.pointCount - 1], new Vector2(6f, 3f)) > 1e-3f)
            {
                frames++;
                yield return null;
            }
            AssertClose(new Vector2(6f, 3f), user.Collider.points[user.Collider.pointCount - 1]);
        }

        [UnityTest]
        public IEnumerator UpdatesDoNotAllocateAfterWarmUp()
        {
            var spline = Ring(3f);
            spline.SampleRate = 30;
            var polygon = CreateUser<SplinePolygonCollider2D>(spline);
            var surface = CreateUser<SplinePolygonCollider2D>(spline);
            surface.Mode = PolygonColliderMode.Surface;
            var edge = CreateUser<SplineEdgeCollider2D>(spline);
            var probe = Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            var frame = 0;
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                spline.SetPointPosition(2, new float3(frame % 3, 3f, 0f));
                SplineSystem.Step(UpdateMode.Update);
                window.End();
            };
            for (var i = 0; i < 10; i++) yield return null;
            yield return window.Measure();
            probe.OnUpdate = null;
            Debug.Log($"[perf] collider2d-update-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(polygon.Collider.GetPath(0)[2].x, Is.Not.EqualTo(0f));
            Assert.That(edge.Collider.pointCount, Is.EqualTo(edge.SampleCount));
            window.AssertNoAllocation();
        }
    }
}
