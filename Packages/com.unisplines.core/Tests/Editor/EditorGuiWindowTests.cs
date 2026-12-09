using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UniSplines.Editor;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorGuiWindowTests : EditorGuiFixture
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        static T Find<T>() where T : EditorWindow
        {
            var windows = Resources.FindObjectsOfTypeAll<T>();
            return windows.Length > 0 ? windows[0] : null;
        }

        static void SetPage(SplineToolsWindow window, int page)
        {
            var field = typeof(SplineToolsWindow).GetField("_page", Any);
            field.SetValue(window, Enum.ToObject(field.FieldType, page));
        }

        [UnityTest]
        public IEnumerator ToolsWindowEveryPageWithAndWithoutSelection()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(40f, 10f, 40f) };
            var terrain = Terrain.CreateTerrainGameObject(data);
            terrain.transform.position = new Vector3(-10f, -1f, -10f);
            SplineToolsWindow.Open();
            var window = Find<SplineToolsWindow>();
            Assert.That(window, Is.Not.Null);
            window.position = new Rect(40f, 60f, 420f, 760f);
            var pages = Enum.GetValues(typeof(SplineToolsWindow).GetField("_page", Any).FieldType).Length;
            try
            {
                for (var selected = 0; selected < 2; selected++)
                {
                    if (selected == 1) yield return Show(spline.gameObject);
                    else Selection.objects = new Object[0];
                    for (var page = 0; page < pages; page++)
                    {
                        SetPage(window, page);
                        window.Repaint();
                        yield return Gui.Frames();
                        if (selected == 1 && page == 4) Gui.Shot(window, "63_tools_spawn_page");
                    }
                }
                SetPage(window, 0);
                window.GetType().GetMethod("Level", Any).Invoke(window, null);
                yield return Gui.Frames();
                Gui.Shot(window, "65_tools_terrain_levelled_previews");
                window.GetType().GetMethod("RevertLevel", Any).Invoke(window, null);
                Object.DestroyImmediate(terrain);
                SetPage(window, 3);
                SplineEditState.SelectionFor(spline).Set(1);
                SplineEditState.Selection.Add(2);
                SplineEditState.Selection.Add(3);
                SplineEditState.Selection.Add(4);
                window.GetType().GetMethod("PreviewCatenary", Any).Invoke(window, new object[] { spline });
                yield return Frame(new Vector3(5f, 0f, 0.75f), 7f);
                Gui.Shot(Gui.Scene, "66_scene_catenary_preview");
                window.GetType().GetMethod("DisableCatenary", Any).Invoke(window, null);
                yield return Gui.Frames();
            }
            finally
            {
                window.Close();
                Object.DestroyImmediate(data);
            }
        }

        [UnityTest]
        public IEnumerator BakeWindowsInEveryMode()
        {
            var spline = CreateSpline("Spline", 6, Vector3.zero);
            var tube = new GameObject("Tube").AddComponent<SplineTube>();
            tube.Spline = spline;
            var line = new GameObject("Line").AddComponent<SplineLine>();
            line.Spline = spline;
            yield return Show(tube.gameObject);
            MassBakeWindow.Open();
            var mass = Find<MassBakeWindow>();
            mass.position = new Rect(40f, 60f, 420f, 560f);
            try
            {
                var chosen = (List<SplineMeshGenerator>)mass.GetType().GetField("_chosen", Any).GetValue(mass);
                var modes = (BakeSelection[])Enum.GetValues(typeof(BakeSelection));
                var formats = (BakeFormat[])Enum.GetValues(typeof(BakeFormat));
                for (var m = 0; m < modes.Length; m++)
                {
                    mass.GetType().GetField("_mode", Any).SetValue(mass, modes[m]);
                    chosen.Clear();
                    if (modes[m] != BakeSelection.All) chosen.Add(tube);
                    for (var f = 0; f < formats.Length; f++)
                    {
                        var options = BakeOptions.Default;
                        options.Format = formats[f];
                        mass.GetType().GetField("_options", Any).SetValue(mass, options);
                        mass.Repaint();
                        yield return Gui.Frames(2);
                    }
                    if (modes[m] == BakeSelection.Selected) Gui.Shot(mass, "68_mass_bake_selected_lists");
                }
            }
            finally
            {
                mass.Close();
            }
            MeshBakeWindow.Open(new Object[] { tube });
            var single = Find<MeshBakeWindow>();
            Assert.That(single, Is.Not.Null);
            try
            {
                yield return Gui.Frames();
            }
            finally
            {
                single.Close();
            }
        }

        [UnityTest]
        public IEnumerator PreferencesPageDraws()
        {
            var window = SettingsService.OpenUserPreferences("Preferences/UniSplines");
            Assert.That(window, Is.Not.Null);
            try
            {
                window.position = new Rect(40f, 60f, 760f, 620f);
                yield return Gui.Frames(6);
                Gui.Shot(window, "70_preferences_page");
            }
            finally
            {
                window.Close();
            }
        }
    }
}
