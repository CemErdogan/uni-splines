using System;
using System.Collections.Generic;
using UnityEditor;

namespace UniSplines.Editor
{
    public struct ExplorerRow
    {
        public SplineContainer Container;
        public string Name;
        public SplineType Type;
        public int Points;
        public float Length;
        public int Users;
    }

    public static class SplineExplorer
    {
        public static void Build(List<SplineContainer> containers, string filter, List<ExplorerRow> rows)
        {
            rows.Clear();
            var filtered = !string.IsNullOrEmpty(filter);
            for (var i = 0; i < containers.Count; i++)
            {
                var container = containers[i];
                if (container == null) continue;
                var name = container.name;
                if (filtered && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                rows.Add(new ExplorerRow
                {
                    Container = container,
                    Name = name,
                    Type = container.Type,
                    Points = container.PointCount,
                    Length = container.Length,
                    Users = container.SubscriberCount
                });
            }
        }

        public static void SetAlwaysDraw(List<SplineContainer> containers, bool alwaysDraw)
        {
            var changed = new List<UnityEngine.Object>();
            for (var i = 0; i < containers.Count; i++)
            {
                if (containers[i] != null && containers[i].AlwaysDraw != alwaysDraw) changed.Add(containers[i]);
            }
            if (changed.Count == 0) return;
            Undo.RecordObjects(changed.ToArray(), alwaysDraw ? "Always Draw All Splines" : "Always Draw No Splines");
            for (var i = 0; i < changed.Count; i++)
            {
                var container = (SplineContainer)changed[i];
                container.AlwaysDraw = alwaysDraw;
                EditorUtility.SetDirty(container);
            }
            SceneView.RepaintAll();
        }
    }
}
