using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineContainerEditor
    {
        enum TriggerAction
        {
            None,
            AddGroup,
            RemoveGroup,
            AddTrigger,
            RemoveTrigger
        }

        static readonly List<int> ExpandedGroups = new List<int>();
        static SplineContainer _expandedOwner;

        TriggerAction _triggerAction;
        int _actionGroup;
        int _actionTrigger;

        void DrawTriggers()
        {
            serializedObject.Update();
            var groups = serializedObject.FindProperty("_triggerGroups");
            _expandedOwner = Container;
            ExpandedGroups.Clear();
            EditorGUI.indentLevel++;
            for (var g = 0; g < groups.arraySize; g++) DrawMarkerGroup(groups.GetArrayElementAtIndex(g), g);
            EditorGUI.indentLevel--;
            if (GUILayout.Button("Add Marker Group")) Queue(TriggerAction.AddGroup, 0, 0);
            serializedObject.ApplyModifiedProperties();
            RunTriggerAction();
        }

        void DrawMarkerGroup(SerializedProperty group, int g)
        {
            EditorGUILayout.BeginHorizontal();
            group.isExpanded = EditorGUILayout.Foldout(group.isExpanded, group.FindPropertyRelative("_name").stringValue, true);
            if (GUILayout.Button("Remove", GUILayout.Width(64f))) Queue(TriggerAction.RemoveGroup, g, 0);
            EditorGUILayout.EndHorizontal();
            if (!group.isExpanded) return;
            ExpandedGroups.Add(g);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(group.FindPropertyRelative("_name"));
            EditorGUILayout.PropertyField(group.FindPropertyRelative("_enabled"));
            EditorGUILayout.PropertyField(group.FindPropertyRelative("_color"));
            var triggers = group.FindPropertyRelative("_triggers");
            for (var t = 0; t < triggers.arraySize; t++) DrawTrigger(triggers.GetArrayElementAtIndex(t), g, t);
            if (GUILayout.Button("Add Trigger")) Queue(TriggerAction.AddTrigger, g, 0);
            EditorGUI.indentLevel--;
        }

        void DrawTrigger(SerializedProperty trigger, int g, int t)
        {
            EditorGUILayout.BeginHorizontal();
            trigger.isExpanded = EditorGUILayout.Foldout(trigger.isExpanded, trigger.FindPropertyRelative("_name").stringValue, true);
            if (GUILayout.Button("Remove", GUILayout.Width(64f))) Queue(TriggerAction.RemoveTrigger, g, t);
            EditorGUILayout.EndHorizontal();
            if (!trigger.isExpanded) return;
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_name"));
            var position = trigger.FindPropertyRelative("_position");
            EditorGUI.BeginChangeCheck();
            var percent = EditorGUILayout.Slider("Position", (float)position.doubleValue, 0f, 1f);
            if (EditorGUI.EndChangeCheck()) position.doubleValue = percent;
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_type"));
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_workOnce"));
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_enabled"));
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_color"));
            EditorGUILayout.PropertyField(trigger.FindPropertyRelative("_onCross"));
            EditorGUI.indentLevel--;
        }

        void Queue(TriggerAction action, int group, int trigger)
        {
            _triggerAction = action;
            _actionGroup = group;
            _actionTrigger = trigger;
        }

        void RunTriggerAction()
        {
            var action = _triggerAction;
            if (action == TriggerAction.None) return;
            _triggerAction = TriggerAction.None;
            var container = Container;
            Undo.RecordObject(container, "Edit Spline Triggers");
            var group = container.GetMarkerGroup(_actionGroup);
            switch (action)
            {
                case TriggerAction.AddGroup:
                    container.AddMarkerGroup("Group " + container.MarkerGroupCount);
                    break;
                case TriggerAction.RemoveGroup:
                    container.RemoveMarkerGroup(_actionGroup);
                    break;
                case TriggerAction.AddTrigger:
                    if (group != null) group.AddTrigger(0.5, TriggerType.Both, "Trigger " + group.TriggerCount, group.Color);
                    break;
                case TriggerAction.RemoveTrigger:
                    if (group != null) group.RemoveTrigger(_actionTrigger);
                    break;
            }
            SplineUndo.Finish(container);
            serializedObject.Update();
            SceneView.RepaintAll();
        }

        static bool PicksPoints(SplineTool tool)
        {
            return tool != SplineTool.None && tool != SplineTool.Mirror && tool != SplineTool.Primitives && tool != SplineTool.Merge
                && tool != SplineTool.TransformMove && tool != SplineTool.TransformRotate && tool != SplineTool.TransformScale;
        }

        void DrawTriggerHandles(SplineContainer container, bool draggable)
        {
            if (!_triggersOpen || !ReferenceEquals(_expandedOwner, container) || container.PointCount < 2) return;
            if (!draggable && Event.current.type != EventType.Repaint) return;
            for (var k = 0; k < ExpandedGroups.Count; k++)
            {
                var group = container.GetMarkerGroup(ExpandedGroups[k]);
                if (group == null) continue;
                for (var t = 0; t < group.TriggerCount; t++)
                {
                    var trigger = group.GetTrigger(t);
                    Vector3 position = container.EvaluatePosition(trigger.Position);
                    var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * 1.5f;
                    Handles.color = trigger.Enabled && group.Enabled ? trigger.Color : Color.gray;
                    Handles.Label(position + Vector3.up * size * 2f, trigger.Name);
                    if (!draggable)
                    {
                        Handles.SphereHandleCap(0, position, Quaternion.identity, size, EventType.Repaint);
                        continue;
                    }
                    EditorGUI.BeginChangeCheck();
                    Handles.FreeMoveHandle(position, size, Vector3.zero, Handles.SphereHandleCap);
                    if (!EditorGUI.EndChangeCheck()) continue;
                    var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
                    if (!SplineRayHit.ProjectRay(container, ray, 16, out var percent, out _)) continue;
                    Undo.RecordObject(container, "Move Spline Trigger");
                    trigger.Position = percent;
                    SplineUndo.Finish(container);
                    Repaint();
                }
            }
        }
    }
}
