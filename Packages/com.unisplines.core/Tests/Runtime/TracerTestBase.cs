using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public abstract class TracerTestBase
    {
        protected const float Frame = 1f / 60f;

        readonly List<GameObject> _objects = new List<GameObject>();
        SimulationMode _simulationMode;
        SimulationMode2D _simulationMode2D;

        [UnitySetUp]
        public IEnumerator SetUpTracers()
        {
            Time.captureDeltaTime = Frame;
            _simulationMode = Physics.simulationMode;
            _simulationMode2D = Physics2D.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Physics2D.simulationMode = SimulationMode2D.Script;
            yield return null;
        }

        [TearDown]
        public void TearDownTracers()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            Time.captureDeltaTime = 0f;
            Physics.simulationMode = _simulationMode;
            Physics2D.simulationMode = _simulationMode2D;
        }

        protected GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        protected SplineContainer CreateSpline(ControlPoint[] points, bool closed = false, SplineType type = SplineType.CatmullRom)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Type = type;
            spline.Closed = closed;
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        protected SplineMover CreateFollower(SplineContainer spline, float speed, FollowWrap wrap = FollowWrap.Default)
        {
            var follower = Create("Follower").AddComponent<SplineMover>();
            follower.Spline = spline;
            follower.Speed = speed;
            follower.Wrap = wrap;
            return follower;
        }

        protected static void Step(int count = 1)
        {
            for (var i = 0; i < count; i++) SplineSystem.Step(UpdateMode.Update);
        }

        protected static ControlPoint[] Uneven()
        {
            var xs = new[] { 0f, 0.1f, 0.15f, 5f, 5.2f, 12f, 12.05f, 12.1f, 20f, 26f };
            var points = new ControlPoint[xs.Length];
            for (var i = 0; i < xs.Length; i++) points[i] = new ControlPoint(new float3(xs[i], math.sin(xs[i] * 0.4f) * 2f, math.cos(xs[i] * 0.3f)));
            return points;
        }

        protected static ControlPoint[] Line(int count, float spacing)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i * spacing, 0f, 0f));
            return points;
        }

        protected static ControlPoint[] Ring(int count, float radius)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, 0f, math.sin(angle) * radius));
            }
            return points;
        }

        protected static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        protected static float3 Position(Component component)
        {
            return component.transform.position;
        }
    }
}
