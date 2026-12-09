using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineContainerEditor
    {
        static readonly List<SplineContainer> MergeTargets = new List<SplineContainer>();
        Vector3 _scaleValue = Vector3.one;
        Quaternion _rotateValue = Quaternion.identity;
        Quaternion[] _normalHandles = Array.Empty<Quaternion>();

        static Camera SceneCamera
        {
            get
            {
                var view = SceneView.currentDrawingSceneView != null ? SceneView.currentDrawingSceneView : SceneView.lastActiveSceneView;
                return view != null ? view.camera : Camera.current;
            }
        }

        void CreateTool(SplineContainer container, PointSelection selection, int id, Event e)
        {
            var type = e.GetTypeForControl(id);
            if (type == EventType.MouseMove) HandleUtility.Repaint();
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var onSpline = HitSpline(container, ray, out var hit);
            var inserting = SplineEditState.Placement == PlacementMode.InsertOnSpline;
            var placed = inserting && onSpline && hit.Angle <= SplineHitAngle;
            if (!inserting && onSpline)
            {
                var overPoint = ScreenPicking.Nearest(GuiPoints, e.mousePosition, PickRadius) >= 0;
                inserting = placed = PlacementMath.InsertsOnCurve(HandleUtility.WorldToGUIPointWithDepth(hit.Position), e.mousePosition, PickRadius, overPoint, e.shift);
            }
            var position = hit.Position;
            var normal = new float3(0f, 1f, 0f);
            if (!inserting) placed = Place(ray, out position, out normal);
            if (type == EventType.Repaint && placed) DrawGhost(position, inserting);
            if (type != EventType.MouseDown || e.button != 0 || e.alt || HandleUtility.nearestControl != id) return;
            e.Use();
            var count = container.PointCount;
            if (count >= 3 && !container.Closed)
            {
                var opposite = SplineEditState.AppendToEnd ? 0 : count - 1;
                if (PlacementMath.OffersClose(_gui[opposite], e.mousePosition, PickRadius, count, container.Closed))
                {
                    if (EditorUtility.DisplayDialog("Close spline", "Close the spline at this point?", "Close", "Cancel"))
                    {
                        SplineUndo.Record(container, "Close Spline");
                        container.Close();
                        SplineUndo.Finish(container);
                    }
                    return;
                }
            }
            if (!placed) return;
            int index;
            if (inserting)
            {
                index = PointEdit.InsertOnSpline(container, hit.Segment, hit.U);
            }
            else
            {
                var camera = SceneCamera;
                var cameraPosition = camera != null ? (float3)camera.transform.position : float3.zero;
                var cameraForward = camera != null ? (float3)camera.transform.forward : new float3(0f, 0f, 1f);
                var mode = SplineEditState.CreateNormal;
                var pointNormal = PlacementMath.Normal(mode == NewPointNormal.Calculate ? NewPointNormal.Default : mode, normal, position, cameraPosition, cameraForward);
                index = PointEdit.Add(container, SplineEditState.AppendToEnd, SplinePreferences.NewPoint(position, pointNormal), mode, SplineEditState.CreateNodes);
            }
            if (index < 0) return;
            selection.Set(index);
            Repaint();
        }

        static bool HitSpline(SplineContainer container, Ray ray, out SplineRayHit hit)
        {
            hit = default;
            return container.PointCount >= 2 && container.Native.IsCreated && SplineRayHit.Closest(container.Native.Segments, ray, 12, out hit);
        }

        static bool Place(Ray ray, out float3 position, out float3 normal)
        {
            normal = new float3(0f, 1f, 0f);
            switch (SplineEditState.Placement)
            {
                case PlacementMode.CameraPlane:
                    var camera = SceneCamera;
                    var forward = camera != null ? (float3)camera.transform.forward : (float3)ray.direction;
                    position = PlacementMath.OnCameraPlane(ray, forward, SplineEditState.CameraDistance);
                    normal = -forward;
                    return true;
                case PlacementMode.Surface:
                    if (Physics.Raycast(ray, out var surface, float.PositiveInfinity, SplineEditState.SurfaceLayers, QueryTriggerInteraction.Ignore))
                    {
                        position = PlacementMath.OnSurface(surface.point, surface.normal, SplineEditState.SurfaceOffset);
                        normal = surface.normal;
                        return true;
                    }
                    position = float3.zero;
                    return false;
                default:
                    normal = PlacementMath.AxisNormal(SplineEditState.Placement);
                    if (!PlacementMath.OnAxisPlane(ray, SplineEditState.Placement, SplineEditState.PlaneOffset, out position)) return false;
                    if (SplineEditState.GridSnap) position = PlacementMath.Snap(position, SplineEditState.GridSize);
                    return true;
            }
        }

        void DrawGhost(float3 position, bool inserting)
        {
            Vector3 point = position;
            var size = HandleUtility.GetHandleSize(point) * SplinePreferences.HandleSize;
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DotHandleCap(0, point, Quaternion.identity, size, EventType.Repaint);
            if (inserting || _count == 0) return;
            var end = SplineEditState.AppendToEnd ? _count - 1 : 0;
            Handles.DrawDottedLine(_world[end].Position, point, 4f);
        }

        void DeleteTool(SplineContainer container, PointSelection selection, int id, Event e)
        {
            var type = e.GetTypeForControl(id);
            if (type == EventType.MouseMove) HandleUtility.Repaint();
            if (type == EventType.Repaint) DrawBrush(e.mousePosition);
            var erase = (type == EventType.MouseDown && e.button == 0 && !e.alt && HandleUtility.nearestControl == id) || (type == EventType.MouseDrag && GUIUtility.hotControl == id);
            if (type == EventType.MouseDown && erase) GUIUtility.hotControl = id;
            if (type == EventType.MouseUp && GUIUtility.hotControl == id)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
            if (!erase) return;
            e.Use();
            ScreenPicking.InCircle(GuiPoints, e.mousePosition, SplineEditState.BrushRadius, _picked);
            if (_picked.Count == 0) return;
            _brush.SetRange(_picked, false);
            for (var k = _brush.Count - 1; k >= 0; k--) selection.PointRemoved(_brush[k]);
            PointEdit.Delete(container, _brush);
            Gather(container);
        }

        void DrawBrush(Vector2 mouse)
        {
            var center = HandleUtility.GUIPointToWorldRay(mouse);
            var edge = HandleUtility.GUIPointToWorldRay(mouse + new Vector2(SplineEditState.BrushRadius, 0f));
            const float depth = 10f;
            var origin = center.GetPoint(depth);
            var radius = Vector3.Distance(origin, edge.GetPoint(depth));
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DrawWireDisc(origin, center.direction, radius);
        }

        Vector3 SelectionPivot(PointSelection selection, out quaternion rotation, SplineContainer container)
        {
            var span = selection.AsSpan();
            var pivot = SplineOps.Center(WorldPoints, span);
            var sample = container.EvaluateAtPoint(selection.First);
            rotation = PointTransforms.Orientation(SplineEditState.Orientation, container.transform.rotation, sample.Forward, sample.Up);
            return pivot;
        }

        void MoveTool(SplineContainer container, PointSelection selection)
        {
            if (selection.Count == 0) return;
            var pivot = SelectionPivot(selection, out var rotation, container);
            EditorGUI.BeginChangeCheck();
            Vector3 moved;
            if (SplineEditState.MoveOnSurface)
            {
                var size = HandleUtility.GetHandleSize(pivot) * SplinePreferences.HandleSize * 1.5f;
                Handles.color = SplinePreferences.SelectionColor;
                moved = Handles.FreeMoveHandle(pivot, size, Vector3.zero, Handles.CircleHandleCap);
            }
            else
            {
                moved = Handles.PositionHandle(pivot, rotation);
            }
            if (!EditorGUI.EndChangeCheck()) return;
            float3 target = moved;
            if (SplineEditState.MoveOnSurface)
            {
                var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
                if (!Physics.Raycast(ray, out var surface, float.PositiveInfinity, SplineEditState.SurfaceLayers, QueryTriggerInteraction.Ignore)) return;
                target = PlacementMath.OnSurface(surface.point, surface.normal, SplineEditState.SurfaceOffset);
            }
            else if (SplineEditState.GridSnap)
            {
                var origin = SplineEditState.Orientation == HandleOrientation.World ? float3.zero : (float3)container.transform.position;
                target = PlacementMath.Snap(target, origin, rotation, SplineEditState.GridSize);
            }
            var points = WorldPoints;
            PointTransforms.Translate(points, selection.AsSpan(), target - (float3)pivot);
            PointEdit.Modify(container, points, selection.AsSpan(), SplineSpace.World, "Move Spline Points");
        }

        void RotateTool(SplineContainer container, PointSelection selection)
        {
            if (selection.Count == 0) return;
            var pivot = SelectionPivot(selection, out var rotation, container);
            if (GUIUtility.hotControl == 0) _rotateValue = rotation;
            EditorGUI.BeginChangeCheck();
            var rotated = Handles.RotationHandle(_rotateValue, pivot);
            if (!EditorGUI.EndChangeCheck()) return;
            var delta = math.mul((quaternion)rotated, math.inverse((quaternion)_rotateValue));
            _rotateValue = rotated;
            var points = WorldPoints;
            PointTransforms.Rotate(points, selection.AsSpan(), pivot, delta, SplineEditState.RotateTangents, SplineEditState.RotateNormals);
            PointEdit.Modify(container, points, selection.AsSpan(), SplineSpace.World, "Rotate Spline Points");
        }

        void ScaleTool(SplineContainer container, PointSelection selection)
        {
            if (selection.Count == 0) return;
            if (GUIUtility.hotControl == 0) _scaleValue = Vector3.one;
            var pivot = SelectionPivot(selection, out var rotation, container);
            EditorGUI.BeginChangeCheck();
            var scaled = Handles.ScaleHandle(_scaleValue, pivot, rotation, HandleUtility.GetHandleSize(pivot));
            if (!EditorGUI.EndChangeCheck()) return;
            var ratio = new float3(Ratio(scaled.x, _scaleValue.x), Ratio(scaled.y, _scaleValue.y), Ratio(scaled.z, _scaleValue.z));
            _scaleValue = scaled;
            var points = WorldPoints;
            PointTransforms.Scale(points, selection.AsSpan(), pivot, rotation, ratio, SplineEditState.ScaleTangents, SplineEditState.ScaleSizes);
            PointEdit.Modify(container, points, selection.AsSpan(), SplineSpace.World, "Scale Spline Points");
        }

        static float Ratio(float next, float previous)
        {
            return math.abs(previous) < 1e-6f ? 1f : next / previous;
        }

        void NormalTool(SplineContainer container, PointSelection selection)
        {
            if (_normalHandles.Length < _count) _normalHandles = new Quaternion[_world.Length];
            var idle = GUIUtility.hotControl == 0;
            for (var k = 0; k < selection.Count; k++)
            {
                var index = selection[k];
                var point = _world[index];
                Vector3 position = point.Position;
                var up = math.normalizesafe(point.Normal, new float3(0f, 1f, 0f));
                var forward = math.normalizesafe(container.EvaluateAtPoint(index).Forward, new float3(0f, 0f, 1f));
                if (!SplineEditState.FreeNormals) up = math.normalizesafe(up - forward * math.dot(up, forward), up);
                if (idle) _normalHandles[index] = SplineEditState.FreeNormals ? Quaternion.FromToRotation(Vector3.up, up) : Quaternion.LookRotation(forward, up);
                var handle = _normalHandles[index];
                EditorGUI.BeginChangeCheck();
                Quaternion rotated;
                if (SplineEditState.FreeNormals)
                {
                    rotated = Handles.RotationHandle(handle, position);
                }
                else
                {
                    Handles.color = SplinePreferences.NormalColor;
                    rotated = Handles.Disc(handle, position, forward, HandleUtility.GetHandleSize(position) * 0.5f, false, 0f);
                }
                if (!EditorGUI.EndChangeCheck()) continue;
                _normalHandles[index] = rotated;
                point.Normal = (float3)(rotated * Quaternion.Inverse(handle) * (Vector3)up);
                WritePoint(container, index, point, "Rotate Spline Normal");
            }
        }

        void MirrorScene(SplineContainer container)
        {
            var mirror = SplineEditState.Mirror;
            EditorGUI.BeginChangeCheck();
            var center = Handles.PositionHandle(mirror.Center, Quaternion.identity);
            if (EditorGUI.EndChangeCheck() || !PreviewShows(container))
            {
                mirror.Center = center;
                ShowPreview(container, mirror);
                Repaint();
            }
            if (Event.current.type != EventType.Repaint) return;
            var axis = Vector3.zero;
            axis[(int)mirror.Axis] = 1f;
            if (container.Space == SplineSpace.Local) axis = container.transform.TransformDirection(axis);
            Handles.color = SplinePreferences.SelectionColor;
            Handles.DrawWireDisc(center, axis, HandleUtility.GetHandleSize(center) * 2f);
            PreviewScene(container);
        }

        void RefreshMergeTargets()
        {
            MergeTargets.Clear();
            var all = UnityEngine.Object.FindObjectsByType<SplineContainer>(FindObjectsSortMode.None);
            for (var i = 0; i < all.Length; i++)
            {
                if (all[i] != Container && !all[i].Closed && all[i].PointCount > 0) MergeTargets.Add(all[i]);
            }
        }

        void MergeTool(SplineContainer container)
        {
            for (var i = 0; i < MergeTargets.Count; i++)
            {
                var other = MergeTargets[i];
                if (other == null || ReferenceEquals(other, container)) continue;
                var count = other.PointCount;
                if (count == 0) continue;
                if (Event.current.type == EventType.Repaint) SplineDrawing.Draw(other, other.Color, SplinePreferences.LineThickness, false);
                for (var end = 0; end < 2; end++)
                {
                    Vector3 position = other.GetPoint(end == 0 ? 0 : count - 1).Position;
                    var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * 2f;
                    Handles.color = end == 0 ? Color.green : Color.red;
                    if (!Handles.Button(position, Quaternion.identity, size, size, Handles.SphereHandleCap)) continue;
                    Merge(container, other, end == 0 ? SplineOps.Endpoint.Start : SplineOps.Endpoint.End);
                    return;
                }
            }
        }

        void Merge(SplineContainer container, SplineContainer other, SplineOps.Endpoint otherEnd)
        {
            if (!PointEdit.Merge(container, other, SplineEditState.MergeEnd, otherEnd, SplineEditState.MergeWeld, SplineEditState.MergeDestroysOther)) return;
            SplineEditState.SelectionFor(container).Clear();
            RefreshMergeTargets();
            Repaint();
        }

        void SplitTool(SplineContainer container, int id, Event e)
        {
            var type = e.GetTypeForControl(id);
            if (type == EventType.MouseMove) HandleUtility.Repaint();
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (container.PointCount < 2 || !container.Native.IsCreated || !SplineRayHit.Closest(container.Native.Segments, ray, 12, out var hit) || hit.Angle > SplineHitAngle) return;
            if (type == EventType.Repaint)
            {
                Vector3 position = hit.Position;
                Handles.color = Color.red;
                Handles.DotHandleCap(0, position, Quaternion.identity, HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize, EventType.Repaint);
            }
            if (type != EventType.MouseDown || e.button != 0 || e.alt || HandleUtility.nearestControl != id) return;
            e.Use();
            PointEdit.Split(container, container.Project(hit.Position).Percent);
            SplineEditState.SelectionFor(container).Clear();
            Repaint();
        }

        void TransformTool(SplineContainer container, SplineTool tool)
        {
            var transform = container.transform;
            var position = transform.position;
            var rotation = transform.rotation;
            var scale = transform.localScale;
            EditorGUI.BeginChangeCheck();
            switch (tool)
            {
                case SplineTool.TransformMove:
                    position = Handles.PositionHandle(position, Tools.pivotRotation == PivotRotation.Local ? rotation : Quaternion.identity);
                    break;
                case SplineTool.TransformRotate:
                    rotation = Handles.RotationHandle(rotation, position);
                    break;
                default:
                    scale = Handles.ScaleHandle(scale, position, rotation, HandleUtility.GetHandleSize(position));
                    break;
            }
            if (!EditorGUI.EndChangeCheck()) return;
            PointEdit.SetTransformKeepPoints(container, position, rotation, scale, "Move Spline Pivot");
        }
    }
}
