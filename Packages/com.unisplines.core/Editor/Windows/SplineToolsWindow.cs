using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow : EditorWindow
    {
        enum ToolPage
        {
            LevelTerrain,
            Import,
            Export,
            Catenary,
            Spawn,
            UpdateAll,
            Explorer
        }

        const float WideModeWidth = 330f;

        static readonly string[] PageNames = { "Terrain", "Import", "Export", "Catenary", "Spawn", "Update", "Explorer" };

        [SerializeField] ToolPage _page;

        readonly List<SplineContainer> _selected = new List<SplineContainer>();
        Vector2 _scroll;
        string _status;

        [MenuItem("Window/UniSplines/Tools")]
        public static void Open()
        {
            GetWindow<SplineToolsWindow>("UniSplines Tools");
        }

        void OnEnable()
        {
            Selection.selectionChanged += SelectionChanged;
            EditorApplication.hierarchyChanged += HierarchyChanged;
            SceneView.duringSceneGui += SceneGUI;
            RefreshSelection();
            RefreshExplorer();
        }

        void OnDisable()
        {
            Selection.selectionChanged -= SelectionChanged;
            EditorApplication.hierarchyChanged -= HierarchyChanged;
            SceneView.duringSceneGui -= SceneGUI;
            DisableTerrain();
            DisableCatenary();
        }

        void SelectionChanged()
        {
            RefreshSelection();
            SelectionChangedCatenary();
            Repaint();
        }

        void HierarchyChanged()
        {
            RefreshExplorer();
            Repaint();
        }

        void RefreshSelection()
        {
            _selected.Clear();
            var gameObjects = Selection.gameObjects;
            for (var i = 0; i < gameObjects.Length; i++)
            {
                var container = gameObjects[i].GetComponent<SplineContainer>();
                if (container != null) _selected.Add(container);
            }
        }

        void DropDestroyedSelection()
        {
            for (var i = _selected.Count - 1; i >= 0; i--)
            {
                if (_selected[i] == null) _selected.RemoveAt(i);
            }
        }

        void OnGUI()
        {
            DropDestroyedSelection();
            EditorGUIUtility.wideMode = position.width > WideModeWidth;
            EditorGUI.BeginChangeCheck();
            var page = (ToolPage)GUILayout.Toolbar((int)_page, PageNames);
            if (EditorGUI.EndChangeCheck())
            {
                if (_page == ToolPage.Catenary) DisableCatenary();
                _page = page;
                _status = null;
                if (_page == ToolPage.Explorer) RefreshExplorer();
            }
            EditorGUILayout.Space();
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            switch (_page)
            {
                case ToolPage.LevelTerrain:
                    DrawTerrain();
                    break;
                case ToolPage.Import:
                    DrawImport();
                    break;
                case ToolPage.Export:
                    DrawExport();
                    break;
                case ToolPage.Catenary:
                    DrawCatenary();
                    break;
                case ToolPage.Spawn:
                    DrawSpawn();
                    break;
                case ToolPage.UpdateAll:
                    DrawUpdateAll();
                    break;
                default:
                    DrawExplorer();
                    break;
            }
            EditorGUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(_status)) EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        bool RequireSplines(bool single)
        {
            if (_selected.Count == 0)
            {
                EditorGUILayout.HelpBox(single ? "Select a spline in the scene to use this tool." : "Select one or more splines in the scene to use this tool.", MessageType.Info);
                return false;
            }
            if (single && _selected.Count > 1) EditorGUILayout.HelpBox("Several splines are selected. This tool uses " + _selected[0].name + ".", MessageType.None);
            return true;
        }

        void DrawUpdateAll()
        {
            EditorGUILayout.LabelField("Rebuild every spline and spline consumer in the open scenes now.", EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("Update All")) _status = "Rebuilt " + SceneSplines.UpdateAll() + " splines and consumers.";
        }

        void SceneGUI(SceneView view)
        {
            SceneGUICatenary();
        }
    }
}
