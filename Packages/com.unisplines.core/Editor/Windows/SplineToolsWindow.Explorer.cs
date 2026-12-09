using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public sealed partial class SplineToolsWindow
    {
        [SerializeField] string _explorerFilter = string.Empty;

        readonly List<SplineContainer> _explorerContainers = new List<SplineContainer>();
        readonly List<ExplorerRow> _explorerRows = new List<ExplorerRow>();

        void RefreshExplorer()
        {
            SceneSplines.Collect(_explorerContainers);
            SplineExplorer.Build(_explorerContainers, _explorerFilter, _explorerRows);
        }

        void DrawExplorer()
        {
            EditorGUI.BeginChangeCheck();
            _explorerFilter = EditorGUILayout.TextField(_explorerFilter, EditorStyles.toolbarSearchField);
            if (EditorGUI.EndChangeCheck()) SplineExplorer.Build(_explorerContainers, _explorerFilter, _explorerRows);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Always Draw All")) SplineExplorer.SetAlwaysDraw(_explorerContainers, true);
            if (GUILayout.Button("Always Draw None")) SplineExplorer.SetAlwaysDraw(_explorerContainers, false);
            if (GUILayout.Button("Refresh")) RefreshExplorer();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("Name", EditorStyles.boldLabel, GUILayout.MinWidth(120f));
            GUILayout.Label("Type", EditorStyles.boldLabel, GUILayout.Width(80f));
            GUILayout.Label("Points", EditorStyles.boldLabel, GUILayout.Width(50f));
            GUILayout.Label("Length", EditorStyles.boldLabel, GUILayout.Width(70f));
            GUILayout.Label("Consumers", EditorStyles.boldLabel, GUILayout.Width(70f));
            EditorGUILayout.EndHorizontal();
            for (var i = 0; i < _explorerRows.Count; i++)
            {
                var row = _explorerRows[i];
                if (row.Container == null) continue;
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(row.Name, EditorStyles.label, GUILayout.MinWidth(120f))) FrameSpline(row.Container);
                GUILayout.Label(row.Type.ToString(), GUILayout.Width(80f));
                GUILayout.Label(row.Points.ToString(), GUILayout.Width(50f));
                GUILayout.Label(row.Length.ToString("0.##"), GUILayout.Width(70f));
                GUILayout.Label(row.Users.ToString(), GUILayout.Width(70f));
                EditorGUILayout.EndHorizontal();
            }
            if (_explorerRows.Count == 0) EditorGUILayout.HelpBox(_explorerContainers.Count == 0 ? "No splines in the open scenes." : "No spline matches the search.", MessageType.None);
        }

        static void FrameSpline(SplineContainer container)
        {
            Selection.activeGameObject = container.gameObject;
            SceneView.FrameLastActiveSceneView();
        }
    }
}
