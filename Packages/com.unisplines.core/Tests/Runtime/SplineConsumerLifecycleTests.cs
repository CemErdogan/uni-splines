using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineConsumerLifecycleTests
    {
        public enum Loss
        {
            Unassigned,
            Disabled,
            Destroyed,
            SinglePoint
        }

        readonly ControllerTestScene _scene = new ControllerTestScene();

        [TearDown]
        public void TearDown()
        {
            _scene.Clear();
        }

        static void Step(int count = 3)
        {
            for (var i = 0; i < count; i++)
            {
                SplineSystem.Step(UpdateMode.Update);
                SplineSystem.Step(UpdateMode.LateUpdate);
            }
        }

        SplineContainer Wave()
        {
            return _scene.Wave(6);
        }

        static void Lose(SplineConsumer user, SplineContainer spline, Loss loss)
        {
            switch (loss)
            {
                case Loss.Unassigned:
                    user.Spline = null;
                    break;
                case Loss.Disabled:
                    spline.enabled = false;
                    break;
                case Loss.Destroyed:
                    Object.DestroyImmediate(spline.gameObject);
                    break;
                default:
                    spline.SetPoints(new[] { new ControlPoint(new float3(1f, 2f, 3f)) }, SplineSpace.Local);
                    break;
            }
            Assert.DoesNotThrow(() => Step());
        }

        static bool Restore(SplineConsumer user, SplineContainer spline, Loss loss)
        {
            switch (loss)
            {
                case Loss.Unassigned:
                    user.Spline = spline;
                    break;
                case Loss.Disabled:
                    spline.enabled = true;
                    break;
                case Loss.Destroyed:
                    return false;
                default:
                    var points = new ControlPoint[6];
                    for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 2f, math.sin(i * 0.9f) * 2f, 0f));
                    spline.SetPoints(points, SplineSpace.Local);
                    break;
            }
            Step();
            return true;
        }

        [Test]
        public void InstancesDrawNothingWithoutAUsableSpline([Values] Loss loss)
        {
            var spline = Wave();
            var instances = _scene.Create("Instances").AddComponent<SplineInstances>();
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            instances.Mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            instances.Count = 20;
            instances.Spline = spline;
            Step();
            Assert.That(instances.InstanceCount, Is.EqualTo(20));
            Lose(instances, spline, loss);
            Assert.That(instances.InstanceCount, Is.EqualTo(0));
            Assert.That(instances.PoseCount, Is.EqualTo(0));
            Assert.DoesNotThrow(() => instances.Draw(null));
            if (Restore(instances, spline, loss)) Assert.That(instances.InstanceCount, Is.EqualTo(20));
        }

        [Test]
        public void ObjectsKeepTheirLastPoseWithoutAUsableSpline([Values] Loss loss)
        {
            var spline = Wave();
            var objects = _scene.Create("Objects").AddComponent<SplineObjects>();
            objects.Prefabs = new[] { _scene.Create("Prefab") };
            objects.Count = 5;
            objects.Spline = spline;
            Step();
            Assert.That(objects.PoseCount, Is.EqualTo(5));
            var last = objects.GetObject(4).position;
            Lose(objects, spline, loss);
            Assert.That(objects.PoseCount, Is.EqualTo(0));
            Assert.That(objects.ObjectCount, Is.EqualTo(5));
            Assert.That(objects.GetObject(4).position, Is.EqualTo(last));
            if (Restore(objects, spline, loss)) Assert.That(objects.PoseCount, Is.EqualTo(5));
        }

        [Test]
        public void ParticlesStopFollowingWithoutAUsableSpline([Values] Loss loss)
        {
            var spline = Wave();
            var system = _scene.Create("Particles").AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            var particles = system.gameObject.AddComponent<SplineParticles>();
            particles.MotionType = MotionType.FollowForward;
            particles.Spline = spline;
            Step();
            system.Simulate(0.2f, true, true, false);
            Assert.That(particles.SampleCount, Is.GreaterThan(1));
            Lose(particles, spline, loss);
            Assert.That(particles.SampleCount, Is.EqualTo(0));
            Assert.DoesNotThrow(() => system.Simulate(0.2f, true, false, false));
            if (Restore(particles, spline, loss)) Assert.That(particles.SampleCount, Is.GreaterThan(1));
        }

        [Test]
        public void LengthIsZeroWithoutAUsableSpline([Values] Loss loss)
        {
            var spline = Wave();
            var length = _scene.Create("Length").AddComponent<SplineLength>();
            length.Spline = spline;
            Step();
            Assert.That(length.Length, Is.GreaterThan(1f));
            Lose(length, spline, loss);
            Assert.That(length.Length, Is.EqualTo(0f));
            if (Restore(length, spline, loss)) Assert.That(length.Length, Is.GreaterThan(1f));
        }

        [Test]
        public void ColliderChainDeactivatesWithoutAUsableSpline([Values] Loss loss, [Values] bool capsules)
        {
            var spline = Wave();
            var owner = _scene.Create("Chain");
            SplineConsumer chain = capsules ? owner.AddComponent<SplineCapsuleColliders>() : owner.AddComponent<SplineBoxColliders>();
            chain.Spline = spline;
            Step();
            Assert.That(Count(chain), Is.GreaterThan(2));
            Lose(chain, spline, loss);
            Assert.That(Count(chain), Is.EqualTo(0));
            for (var i = 0; i < owner.transform.childCount; i++) Assert.That(owner.transform.GetChild(i).gameObject.activeSelf, Is.False);
            if (Restore(chain, spline, loss)) Assert.That(Count(chain), Is.GreaterThan(2));
        }

        static int Count(SplineConsumer chain)
        {
            return chain is SplineBoxColliders box ? box.ColliderCount : ((SplineCapsuleColliders)chain).ColliderCount;
        }

        [Test]
        public void Colliders2DKeepTheirLastShapeWithoutAUsableSpline([Values] Loss loss, [Values] bool edge)
        {
            var spline = Wave();
            var owner = _scene.Create("Collider2D");
            SplineConsumer user = edge ? owner.AddComponent<SplineEdgeCollider2D>() : owner.AddComponent<SplinePolygonCollider2D>();
            user.Spline = spline;
            Step();
            var before = edge ? owner.GetComponent<EdgeCollider2D>().pointCount : owner.GetComponent<PolygonCollider2D>().GetTotalPointCount();
            Assert.That(before, Is.GreaterThan(2));
            Lose(user, spline, loss);
            var after = edge ? owner.GetComponent<EdgeCollider2D>().pointCount : owner.GetComponent<PolygonCollider2D>().GetTotalPointCount();
            Assert.That(after, Is.EqualTo(before));
            Restore(user, spline, loss);
        }

        [Test]
        public void BenderKeepsTheLastBendWithoutAUsableSpline([Values] Loss loss)
        {
            var spline = _scene.Create("Spline").AddComponent<SplineContainer>();
            spline.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(1f, 0f, 2f)), new ControlPoint(new float3(0f, 0f, 4f)) });
            spline.RebuildImmediate();
            var root = _scene.Create("Bender");
            var child = GameObject.CreatePrimitive(PrimitiveType.Cube);
            child.transform.SetParent(root.transform, false);
            child.transform.localPosition = new Vector3(0f, 0f, 2f);
            var bender = root.AddComponent<SplineBender>();
            bender.Spline = spline;
            bender.Bend();
            Step();
            var bent = child.transform.position;
            var bends = bender.BendCount;
            Lose(bender, spline, loss);
            Assert.That(child.transform.position, Is.EqualTo(bent));
            Assert.That(bender.IsBending, Is.True);
            if (!Restore(bender, spline, loss)) return;
            Assert.That(bender.BendCount, Is.GreaterThan(bends));
            Assert.DoesNotThrow(() => bender.EnterEditMode());
        }

        [Test]
        public void MorphAppliesAWeightSetWhileTheSplineWasDisabledOnceItIsEnabled()
        {
            var spline = _scene.Create("Morph").AddComponent<SplineContainer>();
            var basis = new ControlPoint[8];
            var raised = new ControlPoint[8];
            for (var i = 0; i < basis.Length; i++)
            {
                basis[i] = new ControlPoint(new float3(i, 0f, 0f));
                raised[i] = new ControlPoint(new float3(i, 2f, 0f));
            }
            spline.SetPoints(basis, SplineSpace.Local);
            var morph = spline.gameObject.AddComponent<SplineBlend>();
            morph.AddChannel("Base");
            spline.SetPoints(raised, SplineSpace.Local);
            morph.AddChannel("Raised");
            spline.SetPoints(basis, SplineSpace.Local);
            spline.enabled = false;
            morph.SetWeight(1, 0.5f);
            Assert.DoesNotThrow(() => Step());
            spline.enabled = true;
            Step();
            Assert.That(spline.GetPointPosition(3, SplineSpace.Local).y, Is.EqualTo(1f).Within(1e-5f));
            morph.SetWeight(1, 1f);
            Step();
            Assert.That(spline.GetPointPosition(3, SplineSpace.Local).y, Is.EqualTo(2f).Within(1e-5f));
            spline.SetPoints(new[] { new ControlPoint(float3.zero) }, SplineSpace.Local);
            Assert.DoesNotThrow(() => Step());
            morph.SetWeight(1, 0f);
            Step();
            Assert.That(spline.PointCount, Is.EqualTo(8));
            Assert.That(spline.GetPointPosition(3, SplineSpace.Local).y, Is.EqualTo(0f).Within(1e-5f));
        }
    }
}
