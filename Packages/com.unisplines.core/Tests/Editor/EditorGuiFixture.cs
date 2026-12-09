using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UniSplines.Editor;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public abstract class EditorGuiFixture
    {
        const string PreferencePrefix = "UniSplines.GuiTests.";
        const int MaxWaitFrames = 60;

        protected EditorGuiHarness Gui;
        readonly HashSet<GameObject> _existing = new HashSet<GameObject>();
        string _savedPrefix;

        [SetUp]
        public void OpenWindows()
        {
            if (Application.isBatchMode) Assert.Ignore("Needs a windowed editor.");
            _savedPrefix = SplinePreferences.KeyPrefix;
            SplinePreferences.KeyPrefix = PreferencePrefix;
            SplinePreferences.ResetToDefaults();
            _existing.Clear();
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++) _existing.Add(roots[i]);
            ResetEditorState();
            Gui = new EditorGuiHarness();
            Gui.Open();
        }

        [TearDown]
        public void CloseWindows()
        {
            if (Gui == null) return;
            SplineContainerEditor.Preview.Revert();
            ResetEditorState();
            Selection.objects = new Object[0];
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (var i = 0; i < roots.Length; i++)
            {
                if (!_existing.Contains(roots[i])) Object.DestroyImmediate(roots[i]);
            }
            Gui.Close();
            Gui = null;
            SplinePreferences.ResetToDefaults();
            SplinePreferences.KeyPrefix = _savedPrefix;
            SplinePreferences.Reload();
        }

        static void ResetEditorState()
        {
            SplineEditState.Tool = SplineTool.None;
            SplineEditState.Selection.Clear();
            SplineEditState.SelectionOwner = null;
            SplineEditState.Placement = PlacementMode.PlaneY;
            SplineEditState.PlaneOffset = 0f;
            SplineEditState.CreateNormal = NewPointNormal.Default;
            SplineEditState.AppendToEnd = true;
            SplineEditState.CreateNodes = false;
            SplineEditState.Orientation = HandleOrientation.World;
            SplineEditState.MoveOnSurface = false;
            SplineEditState.GridSnap = false;
            SplineEditState.FreeNormals = false;
            SplineEditState.ShowThickness = false;
            SplineEditState.MergeEnd = SplineOps.Endpoint.End;
            SplineEditState.MergeWeld = true;
            SplineEditState.MergeDestroysOther = true;
            SplineEditState.Primitive.Kind = PrimitiveKind.Ellipse;
            SplineEditState.Mirror.Axis = SplineOps.Axis.X;
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_settingsOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_drawingOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_infoOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_triggersOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineContainerEditor), "_pointsOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_userOpen", true);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_modifiersOpen", false);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedUser", null);
            EditorGuiHarness.SetStatic(typeof(SplineConsumerEditor), "_selectedKey", -1);
            var drawAll = (bool[])EditorGuiHarness.GetStatic(typeof(SplineConsumerEditor), "DrawAll");
            for (var i = 0; i < drawAll.Length; i++) drawAll[i] = false;
        }

        protected static SplineContainer CreateSpline(string name, int count, Vector3 origin, SplineType type = SplineType.CatmullRom)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.position = origin;
            var spline = gameObject.AddComponent<SplineContainer>();
            spline.Type = type;
            var points = new ControlPoint[count];
            for (var i = 0; i < count; i++) points[i] = new ControlPoint((float3)origin + new float3(i * 2f, 0f, (i % 2) * 1.5f));
            spline.SetPoints(points);
            return spline;
        }

        protected IEnumerator Show(params Object[] objects)
        {
            Selection.objects = objects;
            var target = objects.Length > 0 ? objects[0] as GameObject : null;
            for (var frame = 0; frame < MaxWaitFrames && target != null && !Tracked(target); frame++) yield return null;
            if (target != null) Assert.That(Tracked(target), Is.True, "No inspector editor appeared for " + target.name);
            yield return Gui.Frames();
        }

        protected IEnumerator Reselect(params Object[] objects)
        {
            Selection.objects = new Object[0];
            yield return Gui.Frames(2);
            yield return Show(objects);
        }

        static bool Tracked(GameObject gameObject)
        {
            var editors = ActiveEditorTracker.sharedTracker.activeEditors;
            for (var i = 0; i < editors.Length; i++)
            {
                if (editors[i] != null && editors[i].target is Component component && component != null && component.gameObject == gameObject) return true;
            }
            return false;
        }

        protected T LiveEditor<T>() where T : UnityEditor.Editor
        {
            var editors = ActiveEditorTracker.sharedTracker.activeEditors;
            for (var i = 0; i < editors.Length; i++)
            {
                if (editors[i] is T editor) return editor;
            }
            return null;
        }

        protected IEnumerator Frame(Vector3 center, float size)
        {
            Gui.LookAt(center, size);
            yield return Gui.Frames();
        }

        protected IEnumerator LeavePreviewTool()
        {
            SplineContainerEditor.Preview.Revert();
            SplineEditState.Tool = SplineTool.None;
            Assert.That(SplineContainerEditor.Preview.Active, Is.False);
            yield return Gui.Frames(2);
        }
    }
}
