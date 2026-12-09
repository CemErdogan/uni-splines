using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    [CustomEditor(typeof(SplineNode))]
    public sealed class SplineNodeEditor : UnityEditor.Editor
    {
        static FirstConnection _firstConnection = FirstConnection.SnapAndAlign;
        static readonly List<SplineContainer> Candidates = new List<SplineContainer>();

        static SplineNode _pickingNode;

        SplineContainer _pendingSpline;
        int _pendingPoint;

        SplineNode Node => target as SplineNode;

        void OnDisable()
        {
            _pickingNode = null;
        }

        public override void OnInspectorGUI()
        {
            if (Node == null) return;
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            var type = (NodeType)EditorGUILayout.EnumPopup("Type", Node.Type);
            if (EditorGUI.EndChangeCheck()) NodeConnect.SetType(Node, type);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_transformNormals"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_transformSize"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("_transformTangents"));
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Connections", EditorStyles.boldLabel);
            var node = Node;
            for (var i = 0; i < node.ConnectionCount; i++)
            {
                if (DrawConnection(node, i)) break;
            }
            EditorGUILayout.Space();
            DrawAdd(node);
        }

        bool DrawConnection(SplineNode node, int index)
        {
            var connection = node.GetConnection(index);
            EditorGUILayout.BeginHorizontal();
            var label = connection.Spline != null ? connection.Spline.name + " : " + connection.PointIndex : "Missing spline";
            if (connection.InvertTangents) label += " (swapped)";
            GUILayout.Label(label, GUILayout.MinWidth(40f));
            using (new EditorGUI.DisabledScope(connection.Spline == null))
            {
                if (GUILayout.Button("Select", GUILayout.Width(52f))) Selection.activeObject = connection.Spline.gameObject;
                if (connection.Spline != null && connection.Spline.Type == SplineType.Bezier && GUILayout.Button("Swap", GUILayout.Width(48f)))
                {
                    NodeConnect.SwapTangents(node, index);
                    EditorGUILayout.EndHorizontal();
                    return true;
                }
            }
            if (GUILayout.Button("Remove", GUILayout.Width(60f)))
            {
                NodeConnect.Disconnect(node, index);
                EditorGUILayout.EndHorizontal();
                return true;
            }
            EditorGUILayout.EndHorizontal();
            return false;
        }

        void DrawAdd(SplineNode node)
        {
            EditorGUILayout.LabelField("Add Connection", EditorStyles.boldLabel);
            if (node.ConnectionCount == 0) _firstConnection = (FirstConnection)EditorGUILayout.EnumPopup("On Connect", _firstConnection);
            _pendingSpline = (SplineContainer)EditorGUILayout.ObjectField("Spline", _pendingSpline, typeof(SplineContainer), true);
            if (_pendingSpline != null)
            {
                var count = _pendingSpline.PointCount;
                _pendingPoint = EditorGUILayout.IntSlider("Point", Mathf.Clamp(_pendingPoint, 0, Mathf.Max(0, count - 1)), 0, Mathf.Max(0, count - 1));
                using (new EditorGUI.DisabledScope(count == 0))
                {
                    if (GUILayout.Button("Connect")) Connect(node, _pendingSpline, _pendingPoint);
                }
            }
            var wasPicking = ReferenceEquals(_pickingNode, node);
            var picking = GUILayout.Toggle(wasPicking, "Pick Point In Scene", "Button");
            if (picking != wasPicking)
            {
                _pickingNode = picking ? node : null;
                if (picking) RefreshCandidates();
                SceneView.RepaintAll();
            }
        }

        void Connect(SplineNode node, SplineContainer spline, int point)
        {
            NodeConnect.Connect(node, spline, point, _firstConnection);
            serializedObject.Update();
            SceneView.RepaintAll();
        }

        static void RefreshCandidates()
        {
            Candidates.Clear();
            var all = Object.FindObjectsByType<SplineContainer>(FindObjectsSortMode.None);
            for (var i = 0; i < all.Length; i++) Candidates.Add(all[i]);
        }

        void OnSceneGUI()
        {
            var node = Node;
            if (node == null) return;
            Vector3 origin = node.transform.position;
            Handles.color = SplinePreferences.TangentColor;
            for (var i = 0; i < node.ConnectionCount; i++)
            {
                var connection = node.GetConnection(i);
                if (connection.Spline == null) continue;
                if (Event.current.type == EventType.Repaint) SplineDrawing.Draw(connection.Spline, connection.Spline.Color, SplinePreferences.LineThickness, false);
            }
            if (!ReferenceEquals(_pickingNode, node)) return;
            for (var c = 0; c < Candidates.Count; c++)
            {
                var spline = Candidates[c];
                if (spline == null) continue;
                if (Event.current.type == EventType.Repaint) SplineDrawing.Draw(spline, spline.Color, SplinePreferences.LineThickness, false);
                var count = spline.PointCount;
                for (var p = 0; p < count; p++)
                {
                    if (node.HasConnection(spline, p)) continue;
                    Vector3 position = spline.GetPoint(p).Position;
                    var size = HandleUtility.GetHandleSize(position) * SplinePreferences.HandleSize * 1.5f;
                    Handles.color = SplinePreferences.SelectionColor;
                    if (!Handles.Button(position, Quaternion.identity, size, size, Handles.SphereHandleCap)) continue;
                    Connect(node, spline, p);
                    _pickingNode = null;
                    Repaint();
                    return;
                }
            }
            Handles.DrawWireDisc(origin, Vector3.up, HandleUtility.GetHandleSize(origin) * 0.5f);
        }
    }
}
