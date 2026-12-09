using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class SplineUndo
    {
        static readonly List<Object> Recorded = new List<Object>();

        public static void Record(SplineContainer container, string name)
        {
            if (container == null) return;
            Recorded.Clear();
            Collect(container);
            Undo.RecordObjects(Recorded.ToArray(), name);
            Recorded.Clear();
        }

        public static void Record(Object[] objects, string name)
        {
            Recorded.Clear();
            for (var i = 0; i < objects.Length; i++)
            {
                if (objects[i] is SplineContainer container) Collect(container);
                else if (objects[i] != null && !Recorded.Contains(objects[i])) Recorded.Add(objects[i]);
            }
            Undo.RecordObjects(Recorded.ToArray(), name);
            Recorded.Clear();
        }

        public static void DetachNodes(SplineContainer container, string name)
        {
            if (container == null) return;
            Record(container, name);
            for (var i = container.PointCount - 1; i >= 0; i--)
            {
                var node = container.GetNode(i);
                if (node != null) node.RemoveConnection(container, i);
            }
        }

        public static void Finish(SplineContainer container)
        {
            if (container == null) return;
            EditorUtility.SetDirty(container);
            var count = container.PointCount;
            for (var i = 0; i < count; i++)
            {
                var node = container.GetNode(i);
                if (node != null) EditorUtility.SetDirty(node);
            }
            MarkSceneDirty(container.gameObject);
        }

        public static void MarkSceneDirty(GameObject gameObject)
        {
            if (Application.isPlaying || gameObject == null) return;
            var scene = gameObject.scene;
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
        }

        public static int BeginGroup(string name)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(name);
            return Undo.GetCurrentGroup();
        }

        public static void EndGroup(int group)
        {
            Undo.CollapseUndoOperations(group);
        }

        static void Collect(SplineContainer container)
        {
            if (Recorded.Contains(container)) return;
            Recorded.Add(container);
            var count = container.PointCount;
            for (var i = 0; i < count; i++)
            {
                var node = container.GetNode(i);
                if (node == null || Recorded.Contains(node)) continue;
                Recorded.Add(node);
                Recorded.Add(node.transform);
                for (var k = 0; k < node.ConnectionCount; k++)
                {
                    var other = node.GetConnection(k).Spline;
                    if (other != null) Collect(other);
                }
            }
        }
    }
}
