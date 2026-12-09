using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public abstract class SplineColliderChainEditor : SplineConsumerEditor
    {
        internal const string SpacingField = "_spacing";
        internal const string TriggerField = "_isTrigger";
        internal const string MaterialField = "_material";
        internal const string LayerField = "_layer";

        internal static readonly string[] ChainFields = { SpacingField, TriggerField, MaterialField, LayerField };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Colliders", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            EditorGUILayout.PropertyField(serializedObject.FindProperty(SpacingField), new GUIContent("Spacing", "Samples per collider."));
            DrawSize();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(TriggerField), new GUIContent("Is Trigger"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(MaterialField));
            var layer = serializedObject.FindProperty(LayerField);
            EditorGUI.showMixedValue = layer.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var value = EditorGUILayout.LayerField("Layer", layer.intValue);
            if (EditorGUI.EndChangeCheck()) layer.intValue = value;
            EditorGUI.showMixedValue = false;
            if (targets.Length == 1) EditorGUILayout.LabelField("Colliders", ColliderCount().ToString());
            EditorGUI.indentLevel--;
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        protected abstract void DrawSize();

        protected abstract int ColliderCount();
    }
}
