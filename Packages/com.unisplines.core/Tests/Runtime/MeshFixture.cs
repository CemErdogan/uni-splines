using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace UniSplines.Tests
{
    public abstract class MeshFixture
    {
        readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDownObjects()
        {
            for (var i = 0; i < _objects.Count; i++)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        protected GameObject CreateObject(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        protected SplineContainer CreateSpline(ControlPoint[] points, SplineType type = SplineType.CatmullRom, int sampleRate = 10, bool closed = false)
        {
            var spline = CreateObject("Spline").AddComponent<SplineContainer>();
            spline.Type = type;
            spline.SampleRate = sampleRate;
            spline.Closed = closed;
            spline.SetPoints(points, SplineSpace.Local);
            spline.RebuildImmediate();
            return spline;
        }

        protected T CreateGenerator<T>(SplineContainer spline) where T : SplineMeshGenerator
        {
            var generator = CreateObject(typeof(T).Name).AddComponent<T>();
            generator.Spline = spline;
            generator.RebuildImmediate();
            return generator;
        }

        protected static int Copies(SplineMeshGenerator generator)
        {
            return generator.DoubleSided ? 2 : 1;
        }

        protected static int CapTriangles(SplineTube tube)
        {
            if (tube.CapRows == 0) return 0;
            return 2 * ((tube.CapRows - 1) * tube.Sides * 2 + tube.Sides);
        }

        protected static int Strips(SplineMeshGenerator generator)
        {
            var rings = generator.RingArray;
            var strips = 0;
            for (var i = 0; i < rings.Length; i++) strips += rings[i].Strip >= 0 ? 1 : 0;
            return strips;
        }
    }
}
