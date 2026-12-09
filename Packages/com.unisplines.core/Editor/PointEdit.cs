using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UniSplines.Editor
{
    public enum NormalOperation
    {
        Flip,
        LookAtCamera,
        AlignWithCamera,
        Calculate,
        Left,
        Right,
        Up,
        Down,
        Forward,
        Back,
        LookAtSelectionCenter,
        Perpendicular,
        Rotate
    }

    public static class PointEdit
    {
        const double SplitEndTolerance = 1e-4;

        static ControlPoint[] _buffer = Array.Empty<ControlPoint>();

        public static Span<ControlPoint> Read(SplineContainer container, SplineSpace space)
        {
            var count = container.PointCount;
            if (_buffer.Length < count) _buffer = new ControlPoint[math.max(count, _buffer.Length * 2)];
            var span = new Span<ControlPoint>(_buffer, 0, count);
            container.GetPoints(span, space);
            return span;
        }

        public static void Write(SplineContainer container, ReadOnlySpan<ControlPoint> points, ReadOnlySpan<int> selection, SplineSpace space)
        {
            var count = math.min(points.Length, container.PointCount);
            if (selection.IsEmpty)
            {
                for (var i = 0; i < count; i++) container.SetPoint(i, points[i], space);
                return;
            }
            for (var k = 0; k < selection.Length; k++)
            {
                var index = selection[k];
                if ((uint)index < (uint)count) container.SetPoint(index, points[index], space);
            }
        }

        public static void Modify(SplineContainer container, ReadOnlySpan<ControlPoint> points, ReadOnlySpan<int> selection, SplineSpace space, string name)
        {
            SplineUndo.Record(container, name);
            Write(container, points, selection, space);
            SplineUndo.Finish(container);
        }

        public static void Delete(SplineContainer container, PointSelection selection)
        {
            if (selection.Count == 0) return;
            SplineUndo.Record(container, "Delete Spline Points");
            for (var k = selection.Count - 1; k >= 0; k--) container.RemovePoint(selection[k]);
            selection.Clear();
            SplineUndo.Finish(container);
        }

        public static int Add(SplineContainer container, bool atEnd, in ControlPoint worldPoint, NewPointNormal normalMode, bool createNode)
        {
            var group = SplineUndo.BeginGroup("Add Spline Point");
            SplineUndo.Record(container, "Add Spline Point");
            var index = atEnd ? container.PointCount : 0;
            container.InsertPoint(index, worldPoint, SplineSpace.World);
            if (container.Type == SplineType.Bezier) AutoTangentsAround(container, index);
            if (normalMode == NewPointNormal.Calculate && container.PointCount > 1)
            {
                var neighbour = atEnd ? index - 1 : 1;
                var points = Read(container, container.Space);
                Span<int> selection = stackalloc int[2];
                selection[0] = neighbour;
                selection[1] = index;
                SplineOps.CalculateNormals(points, selection, container.Native);
                Write(container, points, selection, container.Space);
            }
            if (createNode) CreateNode(container, index);
            SplineUndo.Finish(container);
            SplineUndo.EndGroup(group);
            return index;
        }

        public static int InsertOnSpline(SplineContainer container, int segment, float u)
        {
            var count = container.PointCount;
            if (count < 2) return -1;
            var source = Read(container, container.Space);
            var output = new NativeList<ControlPoint>(count + 1, Allocator.Temp);
            var index = SplineOps.Insert(source, container.Type, container.Closed, container.KnotParameterization, segment, u, output);
            if (index < 0)
            {
                output.Dispose();
                return -1;
            }
            SplineUndo.Record(container, "Insert Spline Point");
            var space = container.Space;
            container.InsertPoint(index, output[index], space);
            var before = index - 1;
            var after = index + 1 < output.Length ? index + 1 : 0;
            container.SetPoint(before, output[before], space);
            container.SetPoint(after, output[after], space);
            output.Dispose();
            SplineUndo.Finish(container);
            return index;
        }

        public static bool Merge(SplineContainer container, SplineContainer other, SplineOps.Endpoint end, SplineOps.Endpoint otherEnd, bool weld, bool destroyOther)
        {
            if (container == null || other == null || ReferenceEquals(container, other) || other.PointCount == 0) return false;
            var group = SplineUndo.BeginGroup("Merge Splines");
            SplineUndo.Record(container, "Merge Splines");
            container.Merge(other, end, otherEnd, weld);
            SplineUndo.Finish(container);
            if (destroyOther)
            {
                SplineUndo.DetachNodes(other, "Merge Splines");
                Undo.DestroyObjectImmediate(other.gameObject);
            }
            SplineUndo.EndGroup(group);
            return true;
        }

        public static SplineContainer Split(SplineContainer container, double percent)
        {
            if (container == null || container.PointCount < 2) return null;
            if (!container.Closed && SplitsAtEnd(container, percent)) return null;
            var group = SplineUndo.BeginGroup("Split Spline");
            SplineContainer destination = null;
            if (!container.Closed)
            {
                var gameObject = new GameObject(container.name + " Split");
                Undo.RegisterCreatedObjectUndo(gameObject, "Split Spline");
                var source = container.transform;
                if (source.parent == null) SceneManager.MoveGameObjectToScene(gameObject, container.gameObject.scene);
                gameObject.transform.SetParent(source.parent, false);
                gameObject.transform.SetPositionAndRotation(source.position, source.rotation);
                gameObject.transform.localScale = source.localScale;
                destination = gameObject.AddComponent<SplineContainer>();
                destination.Space = container.Space;
                destination.SampleMode = container.SampleMode;
                destination.SampleRate = container.SampleRate;
                destination.AdaptiveAngle = container.AdaptiveAngle;
                destination.LinearAverageDirection = container.LinearAverageDirection;
                destination.RefineArcLength = container.RefineArcLength;
                destination.BakeSamples = container.BakeSamples;
                destination.ValueEase = Copy(container.ValueEase);
                destination.NormalEase = Copy(container.NormalEase);
                destination.DrawThickness = container.DrawThickness;
                destination.Color = container.Color;
                destination.Is2D = container.Is2D;
                destination.AlwaysDraw = container.AlwaysDraw;
                destination.FrameMode = container.FrameMode;
                destination.UpdateMode = container.UpdateMode;
            }
            SplineUndo.Record(container, "Split Spline");
            container.Split(percent, destination);
            SplineUndo.Finish(container);
            SplineUndo.EndGroup(group);
            return destination;
        }

        static bool SplitsAtEnd(SplineContainer container, double percent)
        {
            var native = container.Native;
            if (!native.IsCreated || native.SegmentCount == 0) return true;
            var segments = native.SegmentCount;
            percent = math.clamp(percent, 0.0, 1.0);
            var total = native.SegmentDistances[segments];
            if (container.SampleMode != SampleMode.Uniform || total <= 0.0) return percent * segments <= SplitEndTolerance || (1.0 - percent) * segments <= SplitEndTolerance;
            var arcs = native.Arcs;
            return percent * total <= SplitEndTolerance * arcs[0].Length || (1.0 - percent) * total <= SplitEndTolerance * arcs[segments - 1].Length;
        }

        static AnimationCurve Copy(AnimationCurve curve)
        {
            return curve == null ? null : new AnimationCurve(curve.keys);
        }

        public static void CreateNode(SplineContainer container, int index)
        {
            var gameObject = new GameObject("Node " + index);
            Undo.RegisterCreatedObjectUndo(gameObject, "Create Spline Node");
            Undo.SetTransformParent(gameObject.transform, container.transform, "Create Spline Node");
            var point = container.GetPoint(index);
            gameObject.transform.position = point.Position;
            var node = Undo.AddComponent<SplineNode>(gameObject);
            node.AddConnection(container, index);
        }

        public static void Flatten(SplineContainer container, ReadOnlySpan<int> selection, SplineOps.Axis axis, SplineOps.FlattenTarget target)
        {
            var points = Read(container, SplineSpace.World);
            SplineOps.Flatten(points, selection, axis, target);
            Modify(container, points, selection, SplineSpace.World, "Flatten Spline Points");
        }

        public static void Mirror(SplineContainer container, ReadOnlySpan<int> selection, SplineOps.Axis axis)
        {
            var points = Read(container, SplineSpace.World);
            SplineOps.Mirror(points, selection, axis);
            Modify(container, points, selection, SplineSpace.World, "Mirror Spline Points");
        }

        public static void DistributeEvenly(SplineContainer container, ReadOnlySpan<int> selection)
        {
            var points = Read(container, container.Space);
            SplineOps.DistributeEvenly(points, selection, container.Native);
            Modify(container, points, ReadOnlySpan<int>.Empty, container.Space, "Distribute Spline Points");
        }

        public static void AutoTangents(SplineContainer container, ReadOnlySpan<int> selection)
        {
            var points = Read(container, container.Space);
            SplineOps.SetCatmullRomTangents(points, selection, container.Closed, container.KnotParameterization);
            Modify(container, points, selection, container.Space, "Auto Tangents");
        }

        public static void CenterToTransform(SplineContainer container, ReadOnlySpan<int> selection)
        {
            var points = Read(container, SplineSpace.World);
            SplineOps.MoveCenterTo(points, selection, container.transform.position);
            Modify(container, points, selection, SplineSpace.World, "Center Points To Transform");
        }

        public static void MoveTransformToSelection(SplineContainer container, ReadOnlySpan<int> selection)
        {
            var points = Read(container, SplineSpace.World);
            var transform = container.transform;
            SetTransformKeepPoints(container, SplineOps.Center(points, selection), transform.rotation, transform.localScale, "Move Transform To Points");
        }

        public static void SetTransformKeepPoints(SplineContainer container, Vector3 position, Quaternion rotation, Vector3 localScale, string name)
        {
            var transform = container.transform;
            var points = Read(container, SplineSpace.World);
            var copy = points.ToArray();
            SplineUndo.Record(new UnityEngine.Object[] { container, transform }, name);
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = localScale;
            container.SetPoints(copy, SplineSpace.World);
            SplineUndo.Finish(container);
        }

        public static void ApplyNormals(SplineContainer container, ReadOnlySpan<int> selection, NormalOperation operation, float3 cameraPosition, float3 cameraForward, float degrees)
        {
            var space = container.Space;
            var transform = container.transform;
            var local = space == SplineSpace.Local;
            var points = Read(container, space);
            switch (operation)
            {
                case NormalOperation.Flip:
                    SplineOps.FlipNormals(points, selection);
                    break;
                case NormalOperation.LookAtCamera:
                    SplineOps.LookAtNormals(points, selection, local ? (float3)transform.InverseTransformPoint(cameraPosition) : cameraPosition);
                    break;
                case NormalOperation.AlignWithCamera:
                    SplineOps.AlignNormals(points, selection, Direction(transform, local, -cameraForward), container.Native);
                    break;
                case NormalOperation.Calculate:
                    SplineOps.CalculateNormals(points, selection, container.Native);
                    break;
                case NormalOperation.LookAtSelectionCenter:
                    SplineOps.LookAtNormals(points, selection, SplineOps.Center(points, selection));
                    break;
                case NormalOperation.Perpendicular:
                    SplineOps.MakeNormalsPerpendicular(points, selection, container.Native);
                    break;
                case NormalOperation.Rotate:
                    SplineOps.RotateNormals(points, selection, degrees, container.Native);
                    break;
                default:
                    SplineOps.SetNormals(points, selection, Direction(transform, local, AxisDirection(operation)));
                    break;
            }
            Modify(container, points, selection, space, "Set Spline Normals");
        }

        public static float3 AxisDirection(NormalOperation operation)
        {
            switch (operation)
            {
                case NormalOperation.Left:
                    return new float3(-1f, 0f, 0f);
                case NormalOperation.Right:
                    return new float3(1f, 0f, 0f);
                case NormalOperation.Down:
                    return new float3(0f, -1f, 0f);
                case NormalOperation.Forward:
                    return new float3(0f, 0f, 1f);
                case NormalOperation.Back:
                    return new float3(0f, 0f, -1f);
                default:
                    return new float3(0f, 1f, 0f);
            }
        }

        static float3 Direction(Transform transform, bool local, float3 world)
        {
            return local ? (float3)transform.InverseTransformDirection(world) : world;
        }

        static void AutoTangentsAround(SplineContainer container, int index)
        {
            var points = Read(container, container.Space);
            Span<int> selection = stackalloc int[1];
            selection[0] = index;
            SplineOps.SetCatmullRomTangents(points, selection, container.Closed, container.KnotParameterization);
            Write(container, points, selection, container.Space);
        }
    }
}
