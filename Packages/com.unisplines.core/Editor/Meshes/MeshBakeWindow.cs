using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed class MeshBakeWindow : EditorWindow
    {
        readonly List<SplineMeshGenerator> _generators = new List<SplineMeshGenerator>();
        BakeOptions _options = BakeOptions.Default;

        public static void Open(Object[] targets)
        {
            var window = GetWindow<MeshBakeWindow>(true, "Bake Spline Mesh");
            window._generators.Clear();
            for (var i = 0; i < targets.Length; i++)
            {
                if (targets[i] is SplineMeshGenerator generator) window._generators.Add(generator);
            }
            window.minSize = new Vector2(320f, 180f);
            window.Show();
        }

        void OnGUI()
        {
            _generators.RemoveAll(IsMissing);
            if (_generators.Count == 0)
            {
                EditorGUILayout.HelpBox("Select a mesh generator and press Bake in its inspector.", MessageType.Info);
                return;
            }
            EditorGUILayout.LabelField(_generators.Count == 1 ? _generators[0].name : _generators.Count + " generators", EditorStyles.boldLabel);
            _options = DrawOptions(_options);
            if (!GUILayout.Button("Bake")) return;
            var paths = new List<string>();
            if (_options.Format != BakeFormat.Scene)
            {
                for (var i = 0; i < _generators.Count; i++)
                {
                    var extension = MeshBaker.Extension(_options.Format);
                    var path = EditorUtility.SaveFilePanelInProject("Save baked mesh", _generators[i].name, extension, "Choose where to save the baked mesh.");
                    if (string.IsNullOrEmpty(path)) return;
                    paths.Add(path);
                }
            }
            MeshBaker.Bake(_generators, _options, paths);
            Close();
        }

        static bool IsMissing(SplineMeshGenerator generator)
        {
            return generator == null;
        }

        internal static BakeOptions DrawOptions(BakeOptions options)
        {
            options.Format = (BakeFormat)EditorGUILayout.EnumPopup("Save Format", options.Format);
            options.GenerateLightmapUVs = EditorGUILayout.Toggle("Generate Lightmap UVs", options.GenerateLightmapUVs);
            options.MakeStatic = EditorGUILayout.Toggle("Make Static", options.MakeStatic);
            options.Permanent = EditorGUILayout.Toggle(new GUIContent("Permanent", "Remove the generator component after baking."), options.Permanent);
            options.RemoveSpline = EditorGUILayout.Toggle(new GUIContent("Remove Spline", "Also remove the spline when nothing else uses it."), options.RemoveSpline);
            return options;
        }
    }
}
