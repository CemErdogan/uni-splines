using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class BenderPlayModeTests
    {
        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        GameObject Create(string name, Transform parent = null)
        {
            var gameObject = new GameObject(name);
            if (parent != null) gameObject.transform.SetParent(parent, false);
            else _objects.Add(gameObject);
            return gameObject;
        }

        Mesh Beam(int rings, float length, float halfWidth)
        {
            var mesh = new Mesh { name = "Beam" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var vertices = new Vector3[rings * 4];
            var uvs = new Vector2[rings * 4];
            var triangles = new int[(rings - 1) * 24];
            var corners = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            for (var r = 0; r < rings; r++)
            {
                var z = length * r / (rings - 1);
                for (var c = 0; c < 4; c++)
                {
                    vertices[r * 4 + c] = new Vector3(corners[c].x * halfWidth, corners[c].y * halfWidth, z);
                    uvs[r * 4 + c] = new Vector2(c * 0.25f, z);
                }
            }
            var t = 0;
            for (var r = 0; r < rings - 1; r++)
            {
                for (var c = 0; c < 4; c++)
                {
                    var a = r * 4 + c;
                    var b = r * 4 + (c + 1) % 4;
                    var a2 = a + 4;
                    var b2 = b + 4;
                    triangles[t++] = a;
                    triangles[t++] = a2;
                    triangles[t++] = b;
                    triangles[t++] = b;
                    triangles[t++] = a2;
                    triangles[t++] = b2;
                }
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            _objects.Add(mesh);
            return mesh;
        }

        SplineContainer CreateSpline(ControlPoint[] points, SplineType type = SplineType.CatmullRom, int sampleRate = 40)
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Type = type;
            spline.SampleRate = sampleRate;
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        static ControlPoint[] StraightPoints(float length)
        {
            return new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(0f, 0f, length)) };
        }

        static ControlPoint[] WavePoints()
        {
            var points = new ControlPoint[6];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(math.sin(i * 0.9f) * 1.5f, i * 0.3f, i * 1.4f));
            return points;
        }

        SplineBender CreateBender(out MeshFilter beam, int rings = 41, float length = 4f)
        {
            var root = Create("Bender");
            var bender = root.AddComponent<SplineBender>();
            var beamObject = Create("Beam", root.transform);
            beam = beamObject.AddComponent<MeshFilter>();
            beam.sharedMesh = Beam(rings, length, 0.5f);
            beamObject.AddComponent<MeshRenderer>();
            return bender;
        }

        int IndexOf(SplineBender bender, Transform target)
        {
            for (var i = 0; i < bender.ObjectCount; i++)
            {
                if (bender.GetProperty(i).Target == target) return i;
            }
            return -1;
        }

        static void AssertClose(Vector3 expected, Vector3 actual, float tolerance, string label = "")
        {
            Assert.That(Vector3.Distance(expected, actual), Is.LessThan(tolerance), $"{label} expected {expected} actual {actual}");
        }

        [Test]
        public void NewBenderStartsInEditModeAndListsTheHierarchy()
        {
            var bender = CreateBender(out var beam);
            Create("Marker", bender.transform);
            bender.RefreshObjects();
            Assert.That(bender.IsBending, Is.False);
            Assert.That(bender.ObjectCount, Is.EqualTo(3));
            Assert.That(bender.GetProperty(0).Target, Is.SameAs(bender.transform));
            Assert.That(IndexOf(bender, beam.transform), Is.GreaterThan(0));
            var property = bender.GetProperty(1);
            Assert.That(property.Enabled && property.ApplyRotation && property.ApplyScale && property.BendMesh && property.BendCollider && property.BendSpline, Is.True);
        }

        [Test]
        public void StraightSplineAlongTheAxisLeavesEverythingInPlace()
        {
            var bender = CreateBender(out var beam);
            var marker = Create("Marker", bender.transform).transform;
            marker.SetLocalPositionAndRotation(new Vector3(0.3f, 0.2f, 2f), Quaternion.Euler(10f, 20f, 30f));
            var markerPosition = marker.position;
            var markerRotation = marker.rotation;
            var source = beam.sharedMesh;
            bender.Spline = CreateSpline(StraightPoints(4f), SplineType.Linear);
            bender.Bend();
            Assert.That(bender.IsBending, Is.True);
            Assert.That(bender.AxisLength, Is.EqualTo(4f).Within(1e-5f));
            var bent = beam.sharedMesh;
            Assert.That(bent, Is.Not.SameAs(source));
            var vertices = source.vertices;
            var normals = source.normals;
            var tangents = source.tangents;
            var bentVertices = bent.vertices;
            var bentNormals = bent.normals;
            var bentTangents = bent.tangents;
            for (var i = 0; i < vertices.Length; i++)
            {
                AssertClose(vertices[i], bentVertices[i], 1e-4f, "vertex");
                AssertClose(normals[i], bentNormals[i], 1e-4f, "normal");
                AssertClose(tangents[i], bentTangents[i], 1e-4f, "tangent");
            }
            AssertClose(markerPosition, marker.position, 1e-4f, "marker");
            Assert.That(Quaternion.Angle(markerRotation, marker.rotation), Is.LessThan(0.05f));
        }

        [Test]
        public void ChildrenFollowTheSplineFrame()
        {
            var bender = CreateBender(out _);
            var start = Create("Start", bender.transform).transform;
            var middle = Create("Middle", bender.transform).transform;
            var end = Create("End", bender.transform).transform;
            var offset = Create("Offset", bender.transform).transform;
            middle.localPosition = new Vector3(0f, 0f, 2f);
            end.localPosition = new Vector3(0f, 0f, 4f);
            offset.localPosition = new Vector3(0.3f, 0.2f, 2f);
            var spline = CreateSpline(WavePoints());
            bender.Spline = spline;
            bender.Bend();
            var first = spline.Evaluate(0.0);
            var last = spline.Evaluate(1.0);
            AssertClose(first.Position, start.position, 1e-3f, "start");
            AssertClose(last.Position, end.position, 1e-3f, "end");
            Assert.That(Vector3.Angle(first.Forward, start.forward), Is.LessThan(1f));
            Assert.That(Vector3.Angle(first.Up, start.up), Is.LessThan(1f));
            Assert.That(Vector3.Angle(last.Forward, end.forward), Is.LessThan(1f));
            var half = spline.Evaluate(spline.Travel(0.0, spline.Length * 0.5f));
            AssertClose(half.Position, middle.position, 2e-2f, "middle");
            Assert.That(Vector3.Angle(half.Forward, middle.forward), Is.LessThan(2f));
            AssertClose((Vector3)(half.Position + 0.3f * half.Right + 0.2f * half.Up), offset.position, 3e-2f, "offset");
        }

        [Test]
        public void PerObjectTogglesAreRespected()
        {
            var bender = CreateBender(out var beam);
            var still = Create("Still", bender.transform).transform;
            var unrotated = Create("Unrotated", bender.transform).transform;
            still.localPosition = new Vector3(0f, 0f, 3f);
            unrotated.SetLocalPositionAndRotation(new Vector3(0f, 0f, 1f), Quaternion.Euler(0f, 30f, 0f));
            var unrotatedRotation = unrotated.rotation;
            bender.RefreshObjects();
            var source = beam.sharedMesh;
            var stillIndex = IndexOf(bender, still);
            var property = bender.GetProperty(stillIndex);
            property.Enabled = false;
            bender.SetProperty(stillIndex, property);
            var unrotatedIndex = IndexOf(bender, unrotated);
            property = bender.GetProperty(unrotatedIndex);
            property.ApplyRotation = false;
            bender.SetProperty(unrotatedIndex, property);
            var beamIndex = IndexOf(bender, beam.transform);
            property = bender.GetProperty(beamIndex);
            property.BendMesh = false;
            bender.SetProperty(beamIndex, property);
            bender.Spline = CreateSpline(WavePoints());
            bender.Bend();
            AssertClose(new Vector3(0f, 0f, 3f), still.position, 1e-6f, "disabled object");
            Assert.That(Quaternion.Angle(unrotatedRotation, unrotated.rotation), Is.LessThan(0.01f));
            Assert.That(Vector3.Distance(unrotated.position, new Vector3(0f, 0f, 1f)), Is.GreaterThan(0.1f));
            Assert.That(beam.sharedMesh, Is.SameAs(source));
            property = bender.GetProperty(beamIndex);
            property.BendMesh = true;
            bender.SetProperty(beamIndex, property);
            Assert.That(beam.sharedMesh, Is.Not.SameAs(source));
        }

        [Test]
        public void ScaleColliderAndSplineTogglesAreRespected()
        {
            var bender = CreateBender(out var beam);
            var scaled = Create("Scaled", bender.transform).transform;
            var unscaled = Create("Unscaled", bender.transform).transform;
            scaled.localPosition = new Vector3(0f, 0f, 2f);
            unscaled.localPosition = new Vector3(0f, 0f, 2f);
            var collider = beam.gameObject.AddComponent<MeshCollider>();
            var source = beam.sharedMesh;
            collider.sharedMesh = source;
            var nested = Create("Nested", bender.transform).AddComponent<SplineContainer>();
            nested.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(0f, 0f, 4f)) }, SplineSpace.Local);
            var nestedPoints = new ControlPoint[2];
            nested.GetPoints(nestedPoints, nested.Space);
            bender.RefreshObjects();
            var index = IndexOf(bender, unscaled);
            var property = bender.GetProperty(index);
            property.ApplyScale = false;
            bender.SetProperty(index, property);
            index = IndexOf(bender, beam.transform);
            property = bender.GetProperty(index);
            property.BendCollider = false;
            bender.SetProperty(index, property);
            index = IndexOf(bender, nested.transform);
            property = bender.GetProperty(index);
            property.BendSpline = false;
            bender.SetProperty(index, property);
            var points = StraightPoints(4f);
            points[0].Size = 2f;
            points[1].Size = 2f;
            bender.Spline = CreateSpline(points, SplineType.Linear);
            bender.Bend();
            AssertClose(new Vector3(2f, 2f, 2f), scaled.localScale, 1e-4f, "scaled");
            AssertClose(Vector3.one, unscaled.localScale, 1e-6f, "unscaled");
            Assert.That(beam.sharedMesh, Is.Not.SameAs(source));
            Assert.That(collider.sharedMesh, Is.SameAs(source));
            var current = new ControlPoint[2];
            nested.GetPoints(current, nested.Space);
            Assert.That(current[0].Equals(nestedPoints[0]) && current[1].Equals(nestedPoints[1]), Is.True);
        }

        [Test]
        public void ClonedBenderRebendsAndRestoresItsOwnRestState()
        {
            var bender = CreateBender(out var beam);
            var marker = Create("Marker", bender.transform).transform;
            marker.localPosition = new Vector3(0.2f, 0f, 3f);
            var source = beam.sharedMesh;
            bender.Spline = CreateSpline(WavePoints());
            bender.Bend();
            var clone = Object.Instantiate(bender.gameObject).GetComponent<SplineBender>();
            _objects.Add(clone.gameObject);
            Assert.That(clone.IsBending, Is.True);
            var cloneMarker = clone.transform.Find("Marker");
            var cloneBeam = clone.transform.Find("Beam").GetComponent<MeshFilter>();
            AssertClose(marker.position, cloneMarker.position, 1e-4f, "clone marker");
            Assert.That(cloneBeam.sharedMesh, Is.Not.SameAs(source));
            Assert.That(cloneBeam.sharedMesh, Is.Not.SameAs(beam.sharedMesh));
            clone.EnterEditMode();
            Assert.That(cloneMarker.localPosition == new Vector3(0.2f, 0f, 3f), Is.True);
            Assert.That(cloneBeam.sharedMesh, Is.SameAs(source));
            Assert.That(bender.IsBending, Is.True);
            Assert.That(beam.sharedMesh, Is.Not.SameAs(source));
        }

        [Test]
        public void EnterEditModeRestoresEverythingExactly()
        {
            var bender = CreateBender(out var beam);
            var marker = Create("Marker", bender.transform).transform;
            marker.SetLocalPositionAndRotation(new Vector3(0.1f, -0.2f, 1.7f), Quaternion.Euler(13f, 17f, 19f));
            marker.localScale = new Vector3(0.7f, 1.3f, 0.9f);
            var nested = Create("Nested", marker).AddComponent<SplineContainer>();
            nested.SetPoints(new[] { new ControlPoint(new float3(0.1f, 0.2f, 0.3f)) { TangentOut = new float3(0f, 0f, 0.5f) }, new ControlPoint(new float3(0.2f, 0.1f, 1.1f)), new ControlPoint(new float3(-0.1f, 0f, 2.1f)) { Normal = new float3(0.6f, 0.8f, 0f) } }, SplineSpace.Local);
            var collider = beam.gameObject.AddComponent<MeshCollider>();
            var source = beam.sharedMesh;
            collider.sharedMesh = source;
            var sourceVertices = source.vertices;
            var transforms = bender.GetComponentsInChildren<Transform>();
            var positions = new Vector3[transforms.Length];
            var rotations = new Quaternion[transforms.Length];
            var scales = new Vector3[transforms.Length];
            for (var i = 0; i < transforms.Length; i++)
            {
                positions[i] = transforms[i].localPosition;
                rotations[i] = transforms[i].localRotation;
                scales[i] = transforms[i].localScale;
            }
            var points = new ControlPoint[nested.PointCount];
            nested.GetPoints(points, nested.Space);
            bender.Spline = CreateSpline(WavePoints());
            bender.Bend();
            Assert.That(marker.localPosition, Is.Not.EqualTo(positions[System.Array.IndexOf(transforms, marker)]));
            Assert.That(collider.sharedMesh, Is.Not.SameAs(source));
            bender.EnterEditMode();
            Assert.That(bender.IsBending, Is.False);
            for (var i = 0; i < transforms.Length; i++)
            {
                Assert.That(transforms[i].localPosition == positions[i] && transforms[i].localPosition.x == positions[i].x, Is.True, transforms[i].name);
                Assert.That(transforms[i].localRotation.Equals(rotations[i]), Is.True, transforms[i].name);
                Assert.That(transforms[i].localScale.Equals(scales[i]), Is.True, transforms[i].name);
            }
            Assert.That(beam.sharedMesh, Is.SameAs(source));
            Assert.That(collider.sharedMesh, Is.SameAs(source));
            Assert.That(source.vertices, Is.EqualTo(sourceVertices));
            var restored = new ControlPoint[nested.PointCount];
            nested.GetPoints(restored, nested.Space);
            for (var i = 0; i < points.Length; i++) Assert.That(restored[i].Equals(points[i]), Is.True, $"point {i}");
        }

        [UnityTest]
        public IEnumerator RebendsOnlyWhenTheSplineChanges()
        {
            var bender = CreateBender(out _);
            var spline = CreateSpline(WavePoints());
            bender.Spline = spline;
            bender.Bend();
            yield return null;
            yield return null;
            var idle = bender.BendCount;
            for (var i = 0; i < 4; i++) yield return null;
            Assert.That(bender.BendCount, Is.EqualTo(idle));
            spline.SetPointPosition(2, new float3(2f, 0f, 2.8f));
            yield return null;
            yield return null;
            Assert.That(bender.BendCount, Is.EqualTo(idle + 1));
            var before = bender.BendCount;
            bender.Axis = BendAxis.X;
            Assert.That(bender.BendCount, Is.EqualTo(before + 1));
        }

        [UnityTest]
        public IEnumerator DestroyedChildrenAreDroppedAndTheRestKeepsBending()
        {
            var bender = CreateBender(out var beam);
            var doomedMesh = Create("DoomedMesh", bender.transform);
            doomedMesh.AddComponent<MeshFilter>().sharedMesh = Beam(5, 4f, 0.2f);
            var doomedCollider = Create("DoomedCollider", bender.transform);
            doomedCollider.AddComponent<MeshCollider>().sharedMesh = Beam(5, 4f, 0.2f);
            var doomedSpline = Create("DoomedSpline", bender.transform).AddComponent<SplineContainer>();
            doomedSpline.SetPoints(StraightPoints(4f), SplineSpace.Local);
            var spline = CreateSpline(WavePoints());
            bender.Spline = spline;
            bender.Bend();
            yield return null;
            Object.Destroy(doomedMesh);
            Object.Destroy(doomedCollider);
            Object.Destroy(doomedSpline.gameObject);
            yield return null;
            spline.SetPointPosition(5, new float3(3f, 1f, 7f));
            yield return null;
            yield return null;
            var vertices = beam.sharedMesh.vertices;
            var end = Vector3.zero;
            for (var i = vertices.Length - 4; i < vertices.Length; i++) end += beam.transform.TransformPoint(vertices[i]);
            AssertClose(spline.Evaluate(1.0).Position, end * 0.25f, 1e-2f, "beam end");
        }

        [Test]
        public void NestedSplineIsBent()
        {
            var bender = CreateBender(out _);
            var nested = Create("Nested", bender.transform).AddComponent<SplineContainer>();
            nested.SetPoints(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(0f, 0f, 2f)), new ControlPoint(new float3(0f, 0f, 4f)) }, SplineSpace.Local);
            var spline = CreateSpline(WavePoints());
            bender.Spline = spline;
            bender.Bend();
            AssertClose(spline.Evaluate(0.0).Position, nested.GetPointPosition(0), 1e-3f, "first");
            AssertClose(spline.Evaluate(1.0).Position, nested.GetPointPosition(2), 1e-3f, "last");
            var half = spline.Evaluate(spline.Travel(0.0, spline.Length * 0.5f)).Position;
            AssertClose(half, nested.GetPointPosition(1), 2e-2f, "middle");
        }

        [Test]
        public void MeshColliderUsesTheBentMesh()
        {
            var bender = CreateBender(out var beam);
            var collider = beam.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = beam.sharedMesh;
            var restBounds = collider.bounds;
            var spline = CreateSpline(new[] { new ControlPoint(float3.zero), new ControlPoint(new float3(2f, 0f, 2f)), new ControlPoint(new float3(5f, 0f, 2f)) });
            bender.Spline = spline;
            bender.Bend();
            Assert.That(collider.sharedMesh, Is.SameAs(beam.sharedMesh));
            Assert.That(collider.sharedMesh, Is.SameAs(bender.GetDeformedMesh(0)));
            Physics.SyncTransforms();
            var bounds = collider.bounds;
            Assert.That(bounds.max.x, Is.GreaterThan(restBounds.max.x + 2f));
            var expected = beam.GetComponent<MeshRenderer>().bounds;
            AssertClose(expected.min, bounds.min, 1e-2f, "collider min");
            AssertClose(expected.max, bounds.max, 1e-2f, "collider max");
        }

        [UnityTest]
        public IEnumerator NothingLeaksAfterEditModeOrDestroy()
        {
            var meshes = SplineBender.LiveMeshCount;
            var data = SplineBender.LiveDataCount;
            var bender = CreateBender(out var beam);
            beam.gameObject.AddComponent<MeshCollider>().sharedMesh = Beam(5, 2f, 0.2f);
            bender.Spline = CreateSpline(WavePoints());
            bender.Bend();
            Assert.That(SplineBender.LiveMeshCount, Is.EqualTo(meshes + 2));
            Assert.That(SplineBender.LiveDataCount, Is.EqualTo(data + 1));
            var instance = bender.GetDeformedMesh(0);
            bender.EnterEditMode();
            Assert.That(SplineBender.LiveMeshCount, Is.EqualTo(meshes));
            Assert.That(SplineBender.LiveDataCount, Is.EqualTo(data));
            yield return null;
            Assert.That(instance == null, Is.True);
            bender.Bend();
            bender.enabled = false;
            Assert.That(SplineBender.LiveMeshCount, Is.EqualTo(meshes));
            bender.enabled = true;
            Assert.That(SplineBender.LiveMeshCount, Is.EqualTo(meshes + 2));
            Object.Destroy(bender.gameObject);
            yield return null;
            Assert.That(SplineBender.LiveMeshCount, Is.EqualTo(meshes));
            Assert.That(SplineBender.LiveDataCount, Is.EqualTo(data));
        }

        [UnityTest]
        public IEnumerator RebendingTenThousandVerticesDoesNotAllocate()
        {
            var bender = CreateBender(out var beam, 2500, 20f);
            Assert.That(beam.sharedMesh.vertexCount, Is.EqualTo(10000));
            var points = new ControlPoint[8];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(math.sin(i) * 3f, 0f, i * 3f));
            var spline = CreateSpline(points);
            bender.Spline = spline;
            bender.Multithreaded = true;
            bender.Bend();
            var probe = Create("Probe").AddComponent<PhaseProbe>();
            var window = new FrameAllocationWindow();
            var frame = 0;
            long splineAllocated = 0;
            probe.OnUpdate = () =>
            {
                frame++;
                window.Begin();
                spline.SetPointPosition(3, new float3(frame % 5, frame % 3, 9f));
                spline.RebuildImmediate();
                var splineBlocks = window.Read();
                window.Begin();
                bender.RebuildImmediate();
                window.End();
                SplineSystem.Step(UpdateMode.Update);
                if (window.Measuring) splineAllocated += splineBlocks;
            };
            System.GC.Collect();
            System.GC.WaitForPendingFinalizers();
            for (var i = 0; i < 10; i++) yield return null;
            var before = bender.BendCount;
            yield return window.Measure();
            probe.OnUpdate = null;
            Debug.Log($"[perf] bender-10k-rebend-gc-alloc-count {window.Allocated} allocations/{window.MeasuredFrames} frames (spline edit and rebuild outside the bender: {splineAllocated})");
            Assert.That(window.MeasuredFrames, Is.GreaterThanOrEqualTo(59));
            Assert.That(bender.BendCount - before, Is.GreaterThanOrEqualTo(window.MeasuredFrames));
            window.AssertNoAllocation();
        }
    }
}
