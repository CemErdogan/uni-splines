using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    public static class SplineImporter
    {
        public static GameObject Create(string name, List<ImportedSpline> splines, bool alwaysDraw)
        {
            if (splines.Count == 0) return null;
            var root = new GameObject(string.IsNullOrEmpty(name) ? "Imported Splines" : name);
            for (var i = 0; i < splines.Count; i++)
            {
                var spline = splines[i];
                var child = new GameObject(string.IsNullOrEmpty(spline.Name) ? "Spline " + i : spline.Name);
                child.transform.SetParent(root.transform, false);
                var container = child.AddComponent<SplineContainer>();
                SplinePreferences.ApplyDefaults(container);
                container.Type = spline.Type;
                container.AlwaysDraw = alwaysDraw;
                container.SetPoints(spline.Points.ToArray(), SplineSpace.Local);
                container.Closed = spline.Closed;
            }
            Undo.RegisterCreatedObjectUndo(root, "Import Splines");
            SplineUndo.MarkSceneDirty(root);
            return root;
        }
    }
}
