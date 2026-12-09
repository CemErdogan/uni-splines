using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineParticles))]
    [CanEditMultipleObjects]
    public sealed class SplineParticlesEditor : SplineConsumerEditor
    {
        internal const string EmitPointField = "_emitPoint";
        internal const string MotionTypeField = "_motionType";
        internal const string ApplySizeField = "_applySampleSize";
        internal const string ApplyColorField = "_applySampleColor";
        internal const string CustomDataField = "_customDataStream";

        internal static readonly string[] Fields = { EmitPointField, MotionTypeField, ApplySizeField, ApplyColorField, CustomDataField };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            EditorGUILayout.LabelField("Particles", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            DrawSystemWarning();
            EditorGUILayout.PropertyField(serializedObject.FindProperty(EmitPointField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(MotionTypeField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(ApplySizeField), new GUIContent("Apply Size"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(ApplyColorField), new GUIContent("Apply Color"));
            var stream = serializedObject.FindProperty(CustomDataField);
            EditorGUILayout.PropertyField(stream, new GUIContent("Data Stream", "Custom Data stream that stores each particle's place on the spline."));
            if (!stream.hasMultipleDifferentValues) DrawStreamWarning((ParticleSystemCustomData)stream.enumValueIndex);
            EditorGUI.indentLevel--;
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
        }

        void DrawSystemWarning()
        {
            for (var i = 0; i < targets.Length; i++)
            {
                if (!(targets[i] is Component component) || component.TryGetComponent<ParticleSystem>(out _)) continue;
                EditorGUILayout.HelpBox(component.name + " has no ParticleSystem.", MessageType.Warning);
                return;
            }
        }

        void DrawStreamWarning(ParticleSystemCustomData stream)
        {
            for (var i = 0; i < targets.Length; i++)
            {
                if (!(targets[i] is Component component) || !component.TryGetComponent<ParticleSystem>(out var system)) continue;
                if (!InspectorRules.CustomDataConflict(system, stream)) continue;
                EditorGUILayout.HelpBox("The Custom Data module already drives " + stream + " on " + component.name + ". The spline does nothing until you disable that stream there or pick the other one here.", MessageType.Warning);
                return;
            }
        }
    }
}
