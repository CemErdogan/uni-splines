using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public enum FirstConnection
    {
        SnapAndAlign,
        SnapNode,
        MovePoint
    }

    public static class NodeConnect
    {
        public static void Connect(SplineNode node, SplineContainer container, int pointIndex, FirstConnection mode)
        {
            if (node == null || container == null || (uint)pointIndex >= (uint)container.PointCount) return;
            var group = SplineUndo.BeginGroup("Connect Spline Node");
            SplineUndo.Record(Involved(node, container), "Connect Spline Node");
            var previous = container.GetNode(pointIndex);
            if (previous != null) Undo.RecordObject(previous, "Connect Spline Node");
            if (node.ConnectionCount == 0 && mode != FirstConnection.MovePoint) PlaceNode(node, container, pointIndex, mode == FirstConnection.SnapAndAlign);
            node.AddConnection(container, pointIndex);
            SplineUndo.Finish(container);
            EditorUtility.SetDirty(node);
            SplineUndo.EndGroup(group);
        }

        public static void SetType(SplineNode node, NodeType type)
        {
            if (node == null || node.Type == type) return;
            SplineUndo.Record(Involved(node, null), "Change Node Type");
            node.Type = type;
            EditorUtility.SetDirty(node);
            for (var i = 0; i < node.ConnectionCount; i++) SplineUndo.Finish(node.GetConnection(i).Spline);
        }

        static Object[] Involved(SplineNode node, SplineContainer container)
        {
            var objects = new Object[node.ConnectionCount + 3];
            objects[0] = node;
            objects[1] = node.transform;
            objects[2] = container;
            for (var i = 0; i < node.ConnectionCount; i++) objects[i + 3] = node.GetConnection(i).Spline;
            return objects;
        }

        public static void Disconnect(SplineNode node, int connection)
        {
            if (node == null || (uint)connection >= (uint)node.ConnectionCount) return;
            var spline = node.GetConnection(connection).Spline;
            SplineUndo.Record(new Object[] { node, spline }, "Disconnect Spline Node");
            node.RemoveConnection(connection);
            EditorUtility.SetDirty(node);
            SplineUndo.MarkSceneDirty(node.gameObject);
        }

        public static void SwapTangents(SplineNode node, int connection)
        {
            if (node == null || (uint)connection >= (uint)node.ConnectionCount) return;
            var serialized = new SerializedObject(node);
            var invert = serialized.FindProperty("_connections").GetArrayElementAtIndex(connection).FindPropertyRelative(nameof(SplineNode.Connection.InvertTangents));
            invert.boolValue = !invert.boolValue;
            serialized.ApplyModifiedProperties();
            SplineUndo.MarkSceneDirty(node.gameObject);
        }

        static void PlaceNode(SplineNode node, SplineContainer container, int pointIndex, bool align)
        {
            var nodeTransform = node.transform;
            var point = container.GetPoint(pointIndex);
            var rotation = nodeTransform.rotation;
            if (align)
            {
                var sample = container.EvaluateAtPoint(pointIndex);
                if (((Vector3)sample.Forward).sqrMagnitude > 1e-12f) rotation = Quaternion.LookRotation(sample.Forward, sample.Up);
            }
            var restart = node.isActiveAndEnabled && align;
            if (restart) node.enabled = false;
            nodeTransform.SetPositionAndRotation(point.Position, rotation);
            if (restart) node.enabled = true;
        }
    }
}
