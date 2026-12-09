using UnityEditor;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineBoxColliders))]
    [CanEditMultipleObjects]
    public sealed class SplineBoxCollidersEditor : SplineColliderChainEditor
    {
        internal const string WidthField = "_width";
        internal const string HeightField = "_height";

        internal static readonly string[] Fields = { WidthField, HeightField };

        protected override void DrawSize()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(WidthField));
            EditorGUILayout.PropertyField(serializedObject.FindProperty(HeightField));
        }

        protected override int ColliderCount()
        {
            return ((SplineBoxColliders)target).ColliderCount;
        }
    }
}
