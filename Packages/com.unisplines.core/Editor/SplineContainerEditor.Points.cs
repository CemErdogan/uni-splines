using System;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineContainerEditor
    {
        enum PointOperation
        {
            CenterToTransform,
            MoveTransformToSelection,
            FlattenX,
            FlattenY,
            FlattenZ,
            MirrorX,
            MirrorY,
            MirrorZ,
            DistributeEvenly,
            AutoBezierTangents
        }

        const int MaxListedPoints = 500;

        static bool _pointsOpen = true;
        static PointOperation _operation;
        static SplineOps.FlattenTarget _flattenTarget = SplineOps.FlattenTarget.Both;
        static string[] _pointLabels = Array.Empty<string>();

        void DrawPointsSection()
        {
            _pointsOpen = EditorGUILayout.Foldout(_pointsOpen, "Points", true);
            if (!_pointsOpen) return;
            var container = Container;
            var selection = SplineEditState.SelectionFor(container);
            EditorGUI.indentLevel++;
            DrawPointPicker(container, selection);
            if (selection.Count > 0) DrawSelectedPoints(container, selection);
            DrawOperations(container, selection);
            EditorGUI.indentLevel--;
        }

        void DrawPointPicker(SplineContainer container, PointSelection selection)
        {
            var count = container.PointCount;
            EditorGUILayout.BeginHorizontal();
            if (count <= MaxListedPoints)
            {
                if (_pointLabels.Length != count + 1)
                {
                    _pointLabels = new string[count + 1];
                    _pointLabels[0] = "None";
                    for (var i = 0; i < count; i++) _pointLabels[i + 1] = "Point " + i;
                }
                var current = selection.Count == 1 ? selection.First + 1 : 0;
                var picked = EditorGUILayout.Popup("Selected", current, _pointLabels);
                if (picked != current) SelectPoint(selection, picked - 1);
            }
            else
            {
                var current = selection.Count > 0 ? selection.First : -1;
                var picked = EditorGUILayout.DelayedIntField("Selected", current);
                if (picked != current) SelectPoint(selection, math.clamp(picked, -1, count - 1));
            }
            if (GUILayout.Button("All", GUILayout.Width(40f))) SelectAllPoints(selection, count);
            if (GUILayout.Button("None", GUILayout.Width(48f))) SelectPoint(selection, -1);
            EditorGUILayout.EndHorizontal();
            if (selection.Count > 1) EditorGUILayout.LabelField(selection.Count + " points selected");
        }

        static void SelectPoint(PointSelection selection, int index)
        {
            selection.Set(index);
            SceneView.RepaintAll();
        }

        static void SelectAllPoints(PointSelection selection, int count)
        {
            selection.SelectAll(count);
            SceneView.RepaintAll();
        }

        void DrawSelectedPoints(SplineContainer container, PointSelection selection)
        {
            var points = PointEdit.Read(container, SplineSpace.World);
            var first = points[selection.First];
            var bezier = container.Type == SplineType.Bezier;
            var mixedPosition = false;
            var mixedIn = false;
            var mixedOut = false;
            var mixedNormal = false;
            var mixedSize = false;
            var mixedColor = false;
            var mixedMode = false;
            for (var k = 1; k < selection.Count; k++)
            {
                var point = points[selection[k]];
                mixedPosition |= math.any(point.Position != first.Position);
                mixedIn |= math.any(point.TangentIn != first.TangentIn);
                mixedOut |= math.any(point.TangentOut != first.TangentOut);
                mixedNormal |= math.any(point.Normal != first.Normal);
                mixedSize |= point.Size != first.Size;
                mixedColor |= point.Color != first.Color;
                mixedMode |= point.Mode != first.Mode;
            }
            EditorGUI.BeginChangeCheck();
            var position = Vector3Field("Position", first.Position, mixedPosition, out var positionChanged);
            var inChanged = false;
            var outChanged = false;
            var tangentIn = first.TangentIn;
            var tangentOut = first.TangentOut;
            if (bezier)
            {
                tangentIn = Vector3Field("Tangent In", first.TangentIn, mixedIn, out inChanged);
                tangentOut = Vector3Field("Tangent Out", first.TangentOut, mixedOut, out outChanged);
            }
            var normal = Vector3Field("Normal", math.normalizesafe(first.Normal), mixedNormal, out var normalChanged);
            EditorGUI.showMixedValue = mixedSize;
            EditorGUI.BeginChangeCheck();
            var size = EditorGUILayout.FloatField("Size", first.Size);
            var sizeChanged = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = mixedColor;
            EditorGUI.BeginChangeCheck();
            var color = EditorGUILayout.ColorField("Color", first.Color);
            var colorChanged = EditorGUI.EndChangeCheck();
            var modeChanged = false;
            var mode = first.Mode;
            if (bezier)
            {
                EditorGUI.showMixedValue = mixedMode;
                EditorGUI.BeginChangeCheck();
                mode = (TangentMode)EditorGUILayout.EnumPopup("Tangent Mode", first.Mode);
                modeChanged = EditorGUI.EndChangeCheck();
            }
            EditorGUI.showMixedValue = false;
            if (!EditorGUI.EndChangeCheck()) return;
            for (var k = 0; k < selection.Count; k++)
            {
                ref var point = ref points[selection[k]];
                if (positionChanged) point.Position = position;
                if (modeChanged) point.Mode = mode;
                if (inChanged) point.SetTangentIn(tangentIn);
                if (outChanged) point.SetTangentOut(tangentOut);
                if (normalChanged) point.Normal = normal;
                if (sizeChanged) point.Size = size;
                if (colorChanged) point.Color = color;
            }
            PointEdit.Modify(container, points, selection.AsSpan(), SplineSpace.World, "Edit Spline Points");
            SceneView.RepaintAll();
        }

        static float3 Vector3Field(string label, float3 value, bool mixed, out bool changed)
        {
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            Vector3 result = EditorGUILayout.Vector3Field(label, value);
            changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            return result;
        }

        void DrawOperations(SplineContainer container, PointSelection selection)
        {
            EditorGUILayout.BeginHorizontal();
            _operation = (PointOperation)EditorGUILayout.EnumPopup("Operation", _operation);
            if (GUILayout.Button("Apply", GUILayout.Width(60f))) ApplyOperation(container, selection.Count > 0 ? selection.AsSpan() : ReadOnlySpan<int>.Empty);
            EditorGUILayout.EndHorizontal();
            if (_operation >= PointOperation.FlattenX && _operation <= PointOperation.FlattenZ) _flattenTarget = (SplineOps.FlattenTarget)EditorGUILayout.EnumPopup("Flatten", _flattenTarget);
            if (selection.Count == 0) EditorGUILayout.HelpBox("No points selected: operations apply to all points.", MessageType.None);
        }

        void ApplyOperation(SplineContainer container, ReadOnlySpan<int> selection)
        {
            switch (_operation)
            {
                case PointOperation.CenterToTransform:
                    PointEdit.CenterToTransform(container, selection);
                    break;
                case PointOperation.MoveTransformToSelection:
                    PointEdit.MoveTransformToSelection(container, selection);
                    break;
                case PointOperation.FlattenX:
                case PointOperation.FlattenY:
                case PointOperation.FlattenZ:
                    PointEdit.Flatten(container, selection, (SplineOps.Axis)(_operation - PointOperation.FlattenX), _flattenTarget);
                    break;
                case PointOperation.MirrorX:
                case PointOperation.MirrorY:
                case PointOperation.MirrorZ:
                    PointEdit.Mirror(container, selection, (SplineOps.Axis)(_operation - PointOperation.MirrorX));
                    break;
                case PointOperation.DistributeEvenly:
                    PointEdit.DistributeEvenly(container, selection);
                    break;
                case PointOperation.AutoBezierTangents:
                    PointEdit.AutoTangents(container, selection);
                    break;
            }
            serializedObject.Update();
            SceneView.RepaintAll();
        }
    }
}
