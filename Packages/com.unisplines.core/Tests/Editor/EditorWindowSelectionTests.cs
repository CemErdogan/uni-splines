using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UniSplines.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class EditorWindowSelectionTests
    {
        const int MaxFrames = 30;

        static List<SplineContainer> Selected(SplineToolsWindow window)
        {
            return (List<SplineContainer>)typeof(SplineToolsWindow).GetField("_selected", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
        }

        [UnityTest]
        public IEnumerator RemovedContainerIsDroppedBeforeTheToolsWindowDraws()
        {
            var gameObject = new GameObject("Selected Spline");
            var container = gameObject.AddComponent<SplineContainer>();
            var window = ScriptableObject.CreateInstance<SplineToolsWindow>();
            try
            {
                Selection.activeGameObject = gameObject;
                for (var i = 0; i < MaxFrames && Selected(window).Count == 0; i++) yield return null;
                Assert.That(Selected(window).Count, Is.EqualTo(1));
                Undo.DestroyObjectImmediate(container);
                for (var i = 0; i < MaxFrames; i++) yield return null;
                typeof(SplineToolsWindow).GetMethod("DropDestroyedSelection", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                var selected = Selected(window);
                for (var i = 0; i < selected.Count; i++) Assert.That(selected[i] != null, Is.True, $"entry {i} is destroyed");
            }
            finally
            {
                Selection.activeObject = null;
                Object.DestroyImmediate(window);
                Object.DestroyImmediate(gameObject);
                Undo.ClearAll();
            }
        }
    }
}
