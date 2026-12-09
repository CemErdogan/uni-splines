using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace UniSplines.Tests
{
    public class SplineNodeTests
    {
        readonly List<GameObject> _objects = new List<GameObject>();
        SplineContainer _first;
        SplineContainer _second;
        SplineNode _node;

        [SetUp]
        public void SetUp()
        {
            _first = CreateSpline("First", new float3(0f, 0f, 0f));
            _second = CreateSpline("Second", new float3(0f, 0f, 6f));
            _second.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            _node = Create("Node").AddComponent<SplineNode>();
            _node.transform.position = new Vector3(4f, 1f, 2f);
        }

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

        SplineContainer CreateSpline(string name, float3 position, int count = 6)
        {
            var spline = Create(name).AddComponent<SplineContainer>();
            spline.transform.position = position;
            var points = new ControlPoint[count];
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = new ControlPoint(new float3(i * 2f, math.sin(i), 0f)) { Mode = TangentMode.Broken, Size = 1f + i };
                points[i].TangentOut = new float3(1f, 0f, 0.2f * i);
                points[i].TangentIn = new float3(-0.5f, 0.1f, 0f);
            }
            spline.Type = SplineType.Bezier;
            spline.SetPoints(points, SplineSpace.Local);
            return spline;
        }

        static void AssertClose(float3 expected, float3 actual, float tolerance = 1e-4f)
        {
            Assert.That(math.distance(expected, actual), Is.LessThan(tolerance), $"expected {expected} actual {actual}");
        }

        [Test]
        public void ConnectingSnapsThePointsToTheNode()
        {
            _node.AddConnection(_first, 2);
            _second.ConnectNode(_node, 3);
            Assert.That(_node.ConnectionCount, Is.EqualTo(2));
            Assert.That(_node.HasConnection(_first, 2), Is.True);
            Assert.That(_node.HasConnection(_first, 3), Is.False);
            Assert.That(_node.GetConnection(1).Spline, Is.SameAs(_second));
            Assert.That(_node.GetConnection(1).PointIndex, Is.EqualTo(3));
            Assert.That(_node.GetConnection(7).Spline, Is.Null);
            AssertClose(_node.transform.position, _first.GetPointPosition(2));
            AssertClose(_node.transform.position, _second.GetPointPosition(3));
            Assert.That(_first.GetNode(2), Is.SameAs(_node));
            Assert.That(_first.GetNode(1), Is.Null);
            _node.AddConnection(_first, 2);
            _node.AddConnection(_first, 40);
            Assert.That(_node.ConnectionCount, Is.EqualTo(2));
            _first.DisconnectNode(2);
            Assert.That(_node.ConnectionCount, Is.EqualTo(1));
            Assert.That(_first.GetNode(2), Is.Null);
            _node.RemoveConnection(0);
            _node.RemoveConnection(5);
            Assert.That(_node.ConnectionCount, Is.EqualTo(0));
        }

        [Test]
        public void APointHasAtMostOneNode()
        {
            var other = Create("Other").AddComponent<SplineNode>();
            _node.AddConnection(_first, 1);
            other.AddConnection(_first, 1);
            Assert.That(_node.ConnectionCount, Is.EqualTo(0));
            Assert.That(other.ConnectionCount, Is.EqualTo(1));
            Assert.That(_first.GetNode(1), Is.SameAs(other));
        }

        [Test]
        public void MovingTheNodeMovesAndRotatesThePoints()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            var before = _first.GetPoint(2);
            var beforeSecond = _second.GetPoint(3);
            var rotation = Quaternion.Euler(0f, 90f, 0f);
            _node.transform.SetPositionAndRotation(new Vector3(-3f, 2f, 1f), rotation);
            _node.transform.localScale = new Vector3(2f, 2f, 2f);
            SplineSystem.Step(UpdateMode.All);
            var after = _first.GetPoint(2);
            AssertClose(new float3(-3f, 2f, 1f), after.Position);
            AssertClose(new float3(-3f, 2f, 1f), _second.GetPointPosition(3));
            AssertClose(math.mul(rotation, before.Normal), after.Normal);
            AssertClose(math.mul(rotation, before.TangentOut), after.TangentOut);
            AssertClose(math.mul(rotation, before.TangentIn), after.TangentIn);
            Assert.That(after.Size, Is.EqualTo(before.Size * 2f).Within(1e-4f));
            Assert.That(_second.GetPoint(3).Size, Is.EqualTo(beforeSecond.Size * 2f).Within(1e-4f));
            AssertClose(new float3(-3f, 2f, 1f), _first.EvaluatePosition(_first.GetPointPercent(2)));
            _node.TransformNormals = false;
            _node.TransformTangents = false;
            _node.TransformSize = false;
            before = _first.GetPoint(2);
            _node.transform.SetPositionAndRotation(new Vector3(0f, 5f, 0f), Quaternion.Euler(30f, 0f, 0f));
            _node.transform.localScale = Vector3.one;
            SplineSystem.Step(UpdateMode.All);
            after = _first.GetPoint(2);
            AssertClose(new float3(0f, 5f, 0f), after.Position);
            AssertClose(before.Normal, after.Normal);
            AssertClose(before.TangentOut, after.TangentOut);
            Assert.That(after.Size, Is.EqualTo(before.Size).Within(1e-4f));
        }

        [Test]
        public void SmoothNodesShareAttributesAndFreeNodesOnlyPosition()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3, true);
            var shared = _first.GetPoint(0);
            Assert.That(_second.GetPoint(3).Size, Is.EqualTo(_first.GetPoint(2).Size).Within(1e-4f));
            var point = _first.GetPoint(2);
            point.Position = new float3(1f, 7f, -2f);
            point.Size = 9f;
            point.Color = Color.cyan;
            point.Normal = math.normalize(new float3(0.3f, 1f, 0f));
            point.TangentOut = new float3(2f, 0f, 1f);
            point.TangentIn = new float3(-1f, 0.5f, 0f);
            _first.SetPoint(2, point);
            AssertClose(point.Position, _node.transform.position);
            var mirrored = _second.GetPoint(3);
            AssertClose(point.Position, mirrored.Position);
            Assert.That(mirrored.Size, Is.EqualTo(9f).Within(1e-4f));
            Assert.That(mirrored.Color, Is.EqualTo(Color.cyan));
            AssertClose(point.Normal, mirrored.Normal);
            AssertClose(point.TangentOut, mirrored.TangentIn);
            AssertClose(point.TangentIn, mirrored.TangentOut);
            _second.SetPointSize(3, 4f);
            Assert.That(_first.GetPoint(2).Size, Is.EqualTo(4f).Within(1e-4f));
            _node.Type = NodeType.Free;
            _first.SetPointSize(2, 6f);
            _first.SetPointPosition(2, new float3(0f, -3f, 0f));
            Assert.That(_second.GetPoint(3).Size, Is.EqualTo(4f).Within(1e-4f));
            AssertClose(new float3(0f, -3f, 0f), _second.GetPointPosition(3));
            AssertClose(new float3(0f, -3f, 0f), _node.transform.position);
            Assert.That(_first.GetPoint(0).Position, Is.EqualTo(shared.Position));
            SplineSystem.Step(UpdateMode.All);
            AssertClose(new float3(0f, -3f, 0f), _second.GetPointPosition(3));
        }

        [Test]
        public void PointEditsThroughSetPointsAndMovedContainersReachTheNode()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            var points = new ControlPoint[_first.PointCount];
            _first.GetPoints(points);
            points[2].Position = new float3(10f, 10f, 10f);
            _first.SetPoints(points);
            AssertClose(new float3(10f, 10f, 10f), _node.transform.position);
            AssertClose(new float3(10f, 10f, 10f), _second.GetPointPosition(3));
            SplineSystem.Step(UpdateMode.All);
            _first.transform.position += new Vector3(0f, 5f, 0f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(new float3(10f, 15f, 10f), _node.transform.position);
            AssertClose(new float3(10f, 15f, 10f), _second.GetPointPosition(3));
        }

        [Test]
        public void ReverseAndBreakRemapTheBindings()
        {
            _node.AddConnection(_first, 1);
            _node.AddConnection(_second, 3);
            _first.Reverse();
            Assert.That(_first.GetNode(4), Is.SameAs(_node));
            Assert.That(_node.GetConnection(0).InvertTangents, Is.True);
            AssertClose(_node.transform.position, _first.GetPointPosition(4));
            _second.Closed = true;
            _second.Break(2);
            Assert.That(_second.GetNode(1), Is.SameAs(_node));
            _second.SetPoints(new ControlPoint[1] { new ControlPoint(float3.zero) });
            Assert.That(_node.ConnectionCount, Is.EqualTo(1));
        }

        [Test]
        public void JunctionQueriesListOtherConnections()
        {
            var third = CreateSpline("Third", new float3(0f, 4f, 0f));
            var other = Create("Other").AddComponent<SplineNode>();
            _node.AddConnection(_first, 4);
            _node.AddConnection(_second, 1);
            _node.AddConnection(third, 5);
            other.AddConnection(_first, 1);
            other.AddConnection(third, 0);
            var connections = new List<SplineNode.Connection>();
            _first.GetJunctions(4, connections);
            Assert.That(connections.Count, Is.EqualTo(2));
            Assert.That(connections[0].Spline, Is.SameAs(_second));
            Assert.That(connections[1].Spline, Is.SameAs(third));
            _first.GetJunctions(3, connections);
            Assert.That(connections.Count, Is.EqualTo(0));
            var junctions = new List<SplineJunction>();
            _first.GetJunctions(1.0, 0.0, junctions);
            Assert.That(junctions.Count, Is.EqualTo(3));
            Assert.That(junctions[0].PointIndex, Is.EqualTo(1));
            Assert.That(junctions[0].Node, Is.SameAs(other));
            Assert.That(junctions[0].Connection.Spline, Is.SameAs(third));
            Assert.That(junctions[0].Percent, Is.EqualTo(_first.GetPointPercent(1)));
            Assert.That(junctions[1].PointIndex, Is.EqualTo(4));
            Assert.That(junctions[2].PointIndex, Is.EqualTo(4));
            _first.GetJunctions(0.5, 1.0, junctions);
            Assert.That(junctions.Count, Is.EqualTo(2));
        }

        [Test]
        public void DestroyingCleansUpConnections()
        {
            var other = Create("Other").AddComponent<SplineNode>();
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            other.AddConnection(_first, 4);
            Object.DestroyImmediate(_node.gameObject);
            Assert.That(_first.GetNode(2), Is.Null);
            Assert.That(_second.GetNode(3), Is.Null);
            Assert.That(_first.GetNode(4), Is.SameAs(other));
            Object.DestroyImmediate(_first.gameObject);
            Assert.That(other.ConnectionCount, Is.EqualTo(0));
            _second.SetPointPosition(3, new float3(1f, 1f, 1f));
            SplineSystem.Step(UpdateMode.All);
        }

        [Test]
        public void NodesReadTheirTransformOncePerPhaseTheirSplinesUse()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            Assert.That(TicksPerFrame(), Is.EqualTo(1));
            _second.UpdateMode = UpdateMode.LateUpdate;
            Assert.That(TicksPerFrame(), Is.EqualTo(2));
            _first.UpdateMode = UpdateMode.FixedUpdate;
            Assert.That(TicksPerFrame(), Is.EqualTo(4));
            _first.UpdateMode = UpdateMode.All;
            _second.UpdateMode = UpdateMode.None;
            Assert.That(TicksPerFrame(), Is.EqualTo(4));
        }

        int TicksPerFrame()
        {
            var start = _node.TickCount;
            SplineSystem.Step(UpdateMode.Update);
            SplineSystem.Step(UpdateMode.FixedUpdate);
            SplineSystem.Step(UpdateMode.FixedUpdate);
            SplineSystem.Step(UpdateMode.LateUpdate);
            return _node.TickCount - start;
        }

        SplineContainer ParentNodeUnder(float3 position, int pointIndex)
        {
            var container = CreateSpline("Parent", position);
            container.transform.rotation = Quaternion.Euler(0f, 25f, 10f);
            _node.transform.SetParent(container.transform, true);
            _node.transform.position = container.GetPointPosition(pointIndex);
            _node.AddConnection(container, pointIndex);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            return container;
        }

        static void AssertSameLocal(in ControlPoint expected, in ControlPoint actual)
        {
            AssertClose(expected.TangentIn, actual.TangentIn, 1e-3f);
            AssertClose(expected.TangentOut, actual.TangentOut, 1e-3f);
            AssertClose(expected.Normal, actual.Normal, 1e-3f);
            Assert.That(actual.Size, Is.EqualTo(expected.Size).Within(1e-3f));
        }

        [Test]
        public void RotatingTheContainerOfAChildNodeDoesNotRotateItsPointTwice()
        {
            var container = ParentNodeUnder(new float3(3f, 0f, 1f), 1);
            var before = container.GetPoint(1, SplineSpace.Local);
            for (var i = 1; i <= 200; i++)
            {
                container.transform.rotation = Quaternion.Euler(i * 0.7f, 25f + i * 1.5f, 10f);
                SplineSystem.Step(UpdateMode.All);
            }
            AssertSameLocal(before, container.GetPoint(1, SplineSpace.Local));
            var world = container.GetPoint(1);
            AssertClose(world.Position, _node.transform.position);
            AssertClose(world.TangentOut, _second.GetPoint(3).TangentOut, 1e-3f);
        }

        [Test]
        public void ScalingTheContainerOfAChildNodeDoesNotScaleItsPointTwice()
        {
            var container = ParentNodeUnder(new float3(3f, 0f, 1f), 1);
            var before = container.GetPoint(1, SplineSpace.Local);
            for (var i = 1; i <= 200; i++)
            {
                container.transform.localScale = Vector3.one * (1f + i * 0.01f);
                SplineSystem.Step(UpdateMode.All);
            }
            AssertSameLocal(before, container.GetPoint(1, SplineSpace.Local));
            Assert.That(_second.GetPoint(3).Size, Is.EqualTo(container.GetPoint(1).Size).Within(1e-3f));
        }

        [Test]
        public void RotatingAChildNodeInsideItsContainerRotatesItsPoint()
        {
            var container = ParentNodeUnder(new float3(3f, 0f, 1f), 1);
            var before = container.GetPoint(1, SplineSpace.Local);
            var turn = Quaternion.Euler(0f, 0f, 90f);
            _node.transform.localRotation = turn * _node.transform.localRotation;
            SplineSystem.Step(UpdateMode.All);
            var after = container.GetPoint(1, SplineSpace.Local);
            AssertClose(math.mul(turn, before.TangentOut), after.TangentOut, 1e-3f);
            AssertClose(math.mul(turn, before.TangentIn), after.TangentIn, 1e-3f);
            AssertClose(math.mul(turn, before.Normal), after.Normal, 1e-3f);
        }

        [Test]
        public void MovingANodeAfterItsContainerTurnedOrChangedSpaceKeepsThePointOrientation()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            _first.transform.rotation = Quaternion.Euler(0f, 60f, 20f);
            SplineSystem.Step(UpdateMode.All);
            var turned = _first.GetPoint(2);
            _node.transform.position += new Vector3(1f, 0f, 0f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(turned.TangentOut, _first.GetPoint(2).TangentOut, 1e-3f);
            AssertClose(turned.Normal, _first.GetPoint(2).Normal, 1e-3f);
            _first.Space = SplineSpace.World;
            _node.transform.position += new Vector3(0f, 1f, 0f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(turned.TangentOut, _first.GetPoint(2).TangentOut, 1e-3f);
            _first.Space = SplineSpace.Local;
            _node.transform.position += new Vector3(0f, 0f, 1f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(turned.TangentOut, _first.GetPoint(2).TangentOut, 1e-3f);
        }

        [Test]
        public void ARotationPendingWhenAPointIsSetIsStillApplied()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            var rotation = Quaternion.Euler(0f, 90f, 0f);
            _node.transform.rotation = rotation;
            var point = _first.GetPoint(2);
            point.Position += new float3(0f, 1f, 0f);
            _first.SetPoint(2, point);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(math.mul(rotation, point.TangentOut), _second.GetPoint(3).TangentOut);
            AssertClose(math.mul(rotation, point.TangentIn), _second.GetPoint(3).TangentIn);
            AssertClose(math.mul(rotation, point.TangentOut), _first.GetPoint(2).TangentOut);
        }

        [Test]
        public void ChangingTheSpaceOfAContainerWithANodeMovesNothing()
        {
            var container = CreateSpline("Moved", new float3(10f, 0f, 0f));
            _node.AddConnection(container, 2);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            var position = (float3)_node.transform.position;
            var other = _second.GetPointPosition(3);
            container.Space = SplineSpace.World;
            AssertClose(position, _node.transform.position);
            AssertClose(other, _second.GetPointPosition(3));
            AssertClose(position, container.GetPointPosition(2));
            container.Space = SplineSpace.Local;
            AssertClose(position, _node.transform.position);
            AssertClose(other, _second.GetPointPosition(3));
            AssertClose(position, container.GetPointPosition(2));
        }

        [Test]
        public void SplittingMidSegmentKeepsTheBindingOnTheSamePoint()
        {
            var spline = CreateSpline("Split", new float3(1f, 0f, 2f), 4);
            _node.transform.position = spline.GetPointPosition(2);
            _node.AddConnection(spline, 2);
            _node.AddConnection(_second, 3);
            var keeper = Create("Keeper").AddComponent<SplineNode>();
            keeper.transform.position = spline.GetPointPosition(1);
            keeper.AddConnection(spline, 1);
            SplineSystem.Step(UpdateMode.All);
            var position = (float3)_node.transform.position;
            var other = _second.GetPointPosition(3);
            var destination = Create("Destination").AddComponent<SplineContainer>();
            spline.Split(0.5, destination);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(position, _node.transform.position);
            AssertClose(other, _second.GetPointPosition(3));
            Assert.That(spline.PointCount, Is.EqualTo(3));
            Assert.That(spline.GetNode(2), Is.Null);
            Assert.That(spline.GetNode(1), Is.SameAs(keeper));
            Assert.That(destination.GetNode(1), Is.SameAs(_node));
            Assert.That(_node.HasConnection(spline, 3), Is.False);
            AssertClose(position, destination.GetPointPosition(1));
            _node.transform.position += new Vector3(0f, 2f, 0f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(_node.transform.position, destination.GetPointPosition(1));
            AssertClose(_node.transform.position, _second.GetPointPosition(3));
        }

        [Test]
        public void ClosingOverAWeldedEndMovesItsNodeToTheFirstPoint()
        {
            _first.SetPointPosition(5, _first.GetPointPosition(0));
            _node.transform.position = _first.GetPointPosition(0);
            _node.AddConnection(_first, 5);
            _node.AddConnection(_second, 3);
            Assert.That(_first.Close(), Is.True);
            Assert.That(_first.PointCount, Is.EqualTo(5));
            Assert.That(_first.GetNode(0), Is.SameAs(_node));
            Assert.That(_node.HasConnection(_first, 0), Is.True);
            _node.transform.position = new Vector3(-2f, 3f, 1f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(new float3(-2f, 3f, 1f), _first.GetPointPosition(0));
            AssertClose(new float3(-2f, 3f, 1f), _second.GetPointPosition(3));
        }

        [Test]
        public void ADuplicatedNodeDoesNotShareTheOriginalsPoints()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            SplineSystem.Step(UpdateMode.All);
            var position = (float3)_node.transform.position;
            var clone = Object.Instantiate(_node.gameObject);
            _objects.Add(clone);
            var cloneNode = clone.GetComponent<SplineNode>();
            Assert.That(cloneNode.ConnectionCount, Is.EqualTo(0));
            clone.transform.position = new Vector3(9f, 9f, 9f);
            SplineSystem.Step(UpdateMode.All);
            AssertClose(position, _first.GetPointPosition(2));
            AssertClose(position, _second.GetPointPosition(3));
            AssertClose(position, _node.transform.position);
            Assert.That(_first.GetNode(2), Is.SameAs(_node));
        }

        [Test]
        public void NodeUpdatesDoNotAllocate()
        {
            _node.AddConnection(_first, 2);
            _node.AddConnection(_second, 3);
            var connections = new List<SplineNode.Connection>(8);
            var junctions = new List<SplineJunction>(8);
            var toggle = 0;
            NUnit.Framework.TestDelegate update = () =>
            {
                toggle ^= 1;
                _node.transform.position = new Vector3(toggle, 2f, 0f);
                SplineSystem.Step(UpdateMode.All);
                _first.SetPointPosition(2, new float3(0f, toggle, 3f));
                _first.GetJunctions(2, connections);
                _first.GetJunctions(0.0, 1.0, junctions);
                _ = _first.GetNode(2);
            };
            update();
            update();
            NoAllocation.Assert(update);
        }
    }
}
