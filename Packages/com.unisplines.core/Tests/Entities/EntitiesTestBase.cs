using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace UniSplines.Tests
{
    public abstract class EntitiesTestBase
    {
        protected const float Frame = 1f / 60f;

        readonly List<GameObject> _objects = new List<GameObject>();
        readonly List<BlobAssetReference<SplineBlob>> _blobs = new List<BlobAssetReference<SplineBlob>>();
        double _elapsed;

        protected World World;
        protected EntityManager Manager;

        [SetUp]
        public void SetUpWorld()
        {
            World = new World("UniSplines Entities Test");
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, typeof(SplineMirrorSystem), typeof(BakedSplineSystem), typeof(SplineFollowSystem));
            Manager = World.EntityManager;
            _elapsed = 0.0;
        }

        [TearDown]
        public void TearDownWorld()
        {
            DisposeWorld();
            for (var i = 0; i < _blobs.Count; i++) _blobs[i].Dispose();
            _blobs.Clear();
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        protected void DisposeWorld()
        {
            if (World != null && World.IsCreated) World.Dispose();
            World = null;
        }

        protected void Step(float deltaTime = Frame)
        {
            _elapsed += deltaTime;
            World.SetTime(new TimeData(_elapsed, deltaTime));
            World.Update();
        }

        protected GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        protected SplineContainer CreateContainer(ControlPoint[] points, SplineType type, bool closed)
        {
            var gameObject = Create("Spline");
            gameObject.transform.SetPositionAndRotation(new Vector3(2f, 1f, -3f), Quaternion.Euler(15f, 30f, 45f));
            var container = gameObject.AddComponent<SplineContainer>();
            container.Type = type;
            container.Closed = closed;
            container.SetPoints(points, SplineSpace.Local);
            container.RebuildImmediate();
            return container;
        }

        protected Entity CreateBakedSpline(SplineContainer container)
        {
            var blob = SplineBlob.Create(container, Allocator.Persistent);
            _blobs.Add(blob);
            var entity = Manager.CreateEntity(typeof(BakedSpline));
            Manager.SetComponentData(entity, new BakedSpline { Blob = blob });
            return entity;
        }

        protected Entity CreateFollower(in SplineFollow follow)
        {
            var entity = Manager.CreateEntity(typeof(SplineFollow), typeof(LocalTransform));
            Manager.SetComponentData(entity, follow);
            Manager.SetComponentData(entity, LocalTransform.Identity);
            return entity;
        }

        protected NativeSpline SplineOf(Entity entity)
        {
            return Manager.GetComponentData<SplineRef>(entity).Spline;
        }

        protected static double StartDistance(in NativeSpline spline, double clipFrom, double clipTo, double percent)
        {
            return FollowStep.DistanceAtClipPercent(spline, new SplineFollow { ClipFrom = clipFrom, ClipTo = clipTo }, percent, out _);
        }

        protected static ControlPoint[] RandomPoints(uint seed, int count)
        {
            var random = new Unity.Mathematics.Random(seed);
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var point = new ControlPoint(new float3(i * 4f, random.NextFloat(-3f, 3f), random.NextFloat(-3f, 3f)))
                {
                    Normal = random.NextFloat3Direction(),
                    Size = random.NextFloat(0.5f, 2f),
                    Mode = TangentMode.Broken
                };
                point.TangentIn = random.NextFloat3(-1.5f, 1.5f);
                point.TangentOut = random.NextFloat3(-1.5f, 1.5f);
                points[i] = point;
            }
            return points;
        }

        protected static ControlPoint[] Ring(int count, float radius)
        {
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++)
            {
                var angle = i * 2f * math.PI / count;
                points[i] = new ControlPoint(new float3(math.cos(angle) * radius, math.sin(angle * 3f), math.sin(angle) * radius));
            }
            return points;
        }
    }
}
