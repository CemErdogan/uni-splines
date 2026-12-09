using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineInstances))]
    [CanEditMultipleObjects]
    public sealed class SplineInstancesEditor : SplinePlacementEditor
    {
        internal const string MeshField = "_mesh";
        internal const string MaterialField = "_material";
        internal const string SubMeshField = "_subMesh";
        internal const string ShadowCastingField = "_shadowCasting";
        internal const string ReceiveShadowsField = "_receiveShadows";
        internal const string LayerField = "_layer";

        internal static readonly string[] Fields = { MeshField, MaterialField, SubMeshField, ShadowCastingField, ReceiveShadowsField, LayerField };

        protected override void DrawPlacementComponent()
        {
            EditorGUILayout.LabelField("Instances", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;
            var mesh = Find(MeshField);
            EditorGUILayout.PropertyField(mesh);
            var material = Find(MaterialField);
            EditorGUILayout.PropertyField(material);
            DrawInstancingWarning(material);
            DrawSubMesh(mesh);
            EditorGUILayout.PropertyField(Find(ShadowCastingField));
            EditorGUILayout.PropertyField(Find(ReceiveShadowsField));
            var layer = Find(LayerField);
            EditorGUI.showMixedValue = layer.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            var value = EditorGUILayout.LayerField("Layer", layer.intValue);
            if (EditorGUI.EndChangeCheck()) layer.intValue = value;
            EditorGUI.showMixedValue = false;
            EditorGUI.indentLevel--;
        }

        void DrawSubMesh(SerializedProperty mesh)
        {
            var subMesh = Find(SubMeshField);
            var asset = mesh.hasMultipleDifferentValues ? null : mesh.objectReferenceValue as Mesh;
            if (asset == null || asset.subMeshCount <= 1 || subMesh.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(subMesh);
                return;
            }
            EditorGUI.BeginChangeCheck();
            var value = EditorGUILayout.IntSlider("Sub Mesh", subMesh.intValue, 0, asset.subMeshCount - 1);
            if (EditorGUI.EndChangeCheck()) subMesh.intValue = value;
        }

        static void DrawInstancingWarning(SerializedProperty material)
        {
            if (material.hasMultipleDifferentValues) return;
            var asset = material.objectReferenceValue as Material;
            if (asset == null || asset.enableInstancing) return;
            EditorGUILayout.HelpBox("GPU instancing is off on this material. Instances will not draw with it.", MessageType.Warning);
            if (!GUILayout.Button("Enable Instancing")) return;
            Undo.RecordObject(asset, "Enable GPU Instancing");
            asset.enableInstancing = true;
            EditorUtility.SetDirty(asset);
        }

        protected override void AfterApply()
        {
            if (targets.Length != 1) return;
            EditorGUILayout.LabelField("Instances", ((SplineInstances)target).InstanceCount.ToString());
        }
    }
}
