using System;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    sealed class ControllerTestScene
    {
        readonly List<Object> _objects = new List<Object>();

        public GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        public T Track<T>(T target) where T : Object
        {
            _objects.Add(target);
            return target;
        }

        public void Clear()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        public SplineContainer Line(float length, bool closed = false)
        {
            var spline = Create("Line").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(length, 0f, 0f)) }, SplineSpace.Local);
            spline.Closed = closed;
            spline.RebuildImmediate();
            return spline;
        }

        public SplineContainer Wave(int count, bool closed = false)
        {
            var spline = Create("Wave").AddComponent<SplineContainer>();
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i * 0.9f) * 2f, math.cos(i * 0.4f)));
            spline.Closed = closed;
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        public static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-3f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        public static void AssertNoAllocation(NUnit.Framework.TestDelegate call)
        {
            call();
            call();
            NoAllocation.Assert(call);
        }

        public static long SumCounts(ProfilerRecorder recorder)
        {
            long sum = 0;
            for (var i = 0; i < recorder.Count; i++) sum += recorder.GetSample(i).Count;
            return sum;
        }
    }
}
