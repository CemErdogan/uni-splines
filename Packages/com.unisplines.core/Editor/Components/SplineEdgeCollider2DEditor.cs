using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineEdgeCollider2D))]
    [CanEditMultipleObjects]
    public sealed class SplineEdgeCollider2DEditor : SplineConsumerEditor
    {
        internal const string OffsetField = "_offset";
        internal const string UpdateIntervalField = "_updateInterval";

        internal static readonly string[] Fields = { OffsetField, UpdateIntervalField };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Edge Collider", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty(OffsetField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(UpdateIntervalField), new GUIContent("Update Interval", "Seconds between collider rebuilds while the spline changes. 0 rebuilds every change."));
            EditorGUI.indentLevel--;
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }
    }
}
