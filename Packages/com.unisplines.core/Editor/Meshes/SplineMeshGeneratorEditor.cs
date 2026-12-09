using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineMeshGenerator), true)]
    [CanEditMultipleObjects]
    public class SplineMeshGeneratorEditor : SplineConsumerEditor
    {
        internal static readonly HashSet<string> SurfaceHidden = new HashSet<string> { "_size", "_offset", "_rotation", "_uvMode", "_meshScaleModifier", "_multithreaded" };
        internal static readonly HashSet<string> LoftHidden = new HashSet<string> { "_size", "_offset", "_rotation", "_meshScaleModifier" };
        internal static readonly HashSet<string> WaveformHidden = new HashSet<string> { "_size", "_uvMode", "_meshScaleModifier", "_multithreaded" };
        internal static readonly HashSet<string> LineHidden = new HashSet<string> { "_doubleSided", "_flipFaces", "_normalMethod", "_calculateTangents" };

        protected override HashSet<string> HiddenFields
        {
            get
            {
                if (target is SplineSurface) return SurfaceHidden;
                if (target is SplineLoft) return LoftHidden;
                if (target is SplineWaveform) return WaveformHidden;
                if (target is SplineLine) return LineHidden;
                return base.HiddenFields;
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            DrawUserSection();
            DrawComponentSection();
            DrawModifierSection();
            serializedObject.ApplyModifiedProperties();
            DrawInfo();
        }

        void DrawInfo()
        {
            if (targets.Length != 1)
            {
                if (GUILayout.Button("Bake Selected...")) MeshBakeWindow.Open(targets);
                return;
            }
            var generator = (SplineMeshGenerator)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Info", MeshInfo.Describe(generator.VertexCount, generator.TriangleCount, generator.SubMeshCount, generator.UsedIndexFormat), EditorStyles.wordWrappedMiniLabel);
            if (generator is SplineExtrude extrude)
            {
                var warning = MeshInfo.Unreadable(extrude.UnreadableMeshCount, extrude.FirstUnreadableMesh != null ? extrude.FirstUnreadableMesh.name : "");
                if (warning != null) EditorGUILayout.HelpBox(warning, MessageType.Warning);
            }
            if (GUILayout.Button("Bake...")) MeshBakeWindow.Open(targets);
        }
    }
}
