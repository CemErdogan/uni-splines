using UnityEditor;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineCapsuleColliders))]
    [CanEditMultipleObjects]
    public sealed class SplineCapsuleCollidersEditor : SplineColliderChainEditor
    {
        internal const string RadiusField = "_radius";

        internal static readonly string[] Fields = { RadiusField };

        protected override void DrawSize()
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty(RadiusField));
        }

        protected override int ColliderCount()
        {
            return ((SplineCapsuleColliders)target).ColliderCount;
        }
    }
}
