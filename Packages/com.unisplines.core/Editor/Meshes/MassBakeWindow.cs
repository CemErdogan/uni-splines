using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed class MassBakeWindow : EditorWindow
    {
        const string DefaultFolder = "Assets/Baked Spline Meshes";

        readonly List<SplineMeshGenerator> _available = new List<SplineMeshGenerator>();
        readonly List<SplineMeshGenerator> _chosen = new List<SplineMeshGenerator>();
        readonly List<SplineMeshGenerator> _bake = new List<SplineMeshGenerator>();
        BakeSelection _mode = BakeSelection.All;
        BakeOptions _options = BakeOptions.Default;
        string _folder = DefaultFolder;
        Vector2 _availableScroll;
        Vector2 _chosenScroll;

        [MenuItem("Window/UniSplines/Bake Meshes")]
        public static void Open()
        {
            GetWindow<MassBakeWindow>(false, "Bake Meshes").Refresh();
        }

        void OnEnable()
        {
            Refresh();
        }

        void OnHierarchyChange()
        {
            Refresh();
            Repaint();
        }

        void Refresh()
        {
            MeshBaker.FindInOpenScenes(_available);
            _chosen.RemoveAll(IsGone);
        }

        bool IsGone(SplineMeshGenerator generator)
        {
            return generator == null || !_available.Contains(generator);
        }

        void OnGUI()
        {
            _mode = (BakeSelection)EditorGUILayout.EnumPopup("Mode", _mode);
            if (_mode != BakeSelection.All) DrawLists();
            EditorGUILayout.Space();
            _options = MeshBakeWindow.DrawOptions(_options);
            if (_options.Format != BakeFormat.Scene) _folder = EditorGUILayout.TextField("Folder", _folder);
            MeshBaker.Select(_mode, _available, _chosen, _bake);
            using (new EditorGUI.DisabledScope(_bake.Count == 0))
            {
                if (!GUILayout.Button("Bake " + _bake.Count + " Generators")) return;
            }
            var paths = new List<string>();
            if (_options.Format != BakeFormat.Scene) MeshBaker.DefaultPaths(_folder, _bake, _options.Format, paths);
            MeshBaker.Bake(new List<SplineMeshGenerator>(_bake), _options, paths);
            Refresh();
        }

        void DrawLists()
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField("Available", EditorStyles.boldLabel);
            _availableScroll = EditorGUILayout.BeginScrollView(_availableScroll, GUILayout.Height(160f));
            for (var i = 0; i < _available.Count; i++)
            {
                if (_chosen.Contains(_available[i])) continue;
                if (GUILayout.Button(_available[i].name, EditorStyles.miniButton)) _chosen.Add(_available[i]);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(_mode == BakeSelection.Selected ? "Selected" : "Excluded", EditorStyles.boldLabel);
            _chosenScroll = EditorGUILayout.BeginScrollView(_chosenScroll, GUILayout.Height(160f));
            for (var i = 0; i < _chosen.Count; i++)
            {
                if (!GUILayout.Button(_chosen[i].name, EditorStyles.miniButton)) continue;
                _chosen.RemoveAt(i);
                break;
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Add Scene Selection"))
            {
                var selection = Selection.gameObjects;
                for (var i = 0; i < selection.Length; i++)
                {
                    var generators = selection[i].GetComponents<SplineMeshGenerator>();
                    for (var k = 0; k < generators.Length; k++)
                    {
                        if (_available.Contains(generators[k]) && !_chosen.Contains(generators[k])) _chosen.Add(generators[k]);
                    }
                }
            }
        }
    }
}
