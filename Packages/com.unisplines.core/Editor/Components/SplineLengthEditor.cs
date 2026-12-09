using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineLength))]
    [CanEditMultipleObjects]
    public sealed class SplineLengthEditor : SplineConsumerEditor
    {
        internal const string EventsField = "_events";

        internal static readonly string[] Fields = { EventsField };

        internal static readonly string[] EventFields = { "_targetLength", "_mode", "_onCross" };

        ReorderableList _events;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Length", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            if (targets.Length == 1) EditorGUILayout.LabelField("Current Length", ((SplineLength)target).Length.ToString("0.###"));
            EditorGUI.indentLevel--;
            if (serializedObject.isEditingMultipleObjects) EditorGUILayout.HelpBox("Length events are edited one object at a time.", MessageType.None);
            else EventList().DoLayoutList();
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        internal ReorderableList EventList()
        {
            if (_events != null && _events.serializedProperty.serializedObject == serializedObject) return _events;
            var list = new ReorderableList(serializedObject, serializedObject.FindProperty(EventsField), true, true, true, true);
            list.drawHeaderCallback = rect => EditorGUI.LabelField(rect, "Events");
            list.drawElementCallback = (rect, index, active, focused) =>
            {
                var element = list.serializedProperty.GetArrayElementAtIndex(index);
                var line = EditorGUIUtility.singleLineHeight;
                var spacing = EditorGUIUtility.standardVerticalSpacing;
                var row = new Rect(rect.x, rect.y + spacing, rect.width, line);
                EditorGUI.PropertyField(row, element.FindPropertyRelative(EventFields[0]), new GUIContent("Target Length"));
                row.y += line + spacing;
                EditorGUI.PropertyField(row, element.FindPropertyRelative(EventFields[1]));
                row.y += line + spacing;
                var onCross = element.FindPropertyRelative(EventFields[2]);
                row.height = EditorGUI.GetPropertyHeight(onCross);
                EditorGUI.PropertyField(row, onCross);
            };
            list.elementHeightCallback = index =>
            {
                var element = list.serializedProperty.GetArrayElementAtIndex(index);
                var line = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
                return 2f * line + EditorGUI.GetPropertyHeight(element.FindPropertyRelative(EventFields[2])) + 3f * EditorGUIUtility.standardVerticalSpacing;
            };
            list.onAddCallback = added =>
            {
                var array = added.serializedProperty;
                var first = array.arraySize == 0;
                array.arraySize++;
                added.index = array.arraySize - 1;
                if (first) array.GetArrayElementAtIndex(0).FindPropertyRelative(EventFields[1]).enumValueIndex = (int)LengthEventMode.Both;
            };
            _events = list;
            return list;
        }
    }
}
