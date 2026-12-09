using UnityEditor;
using UnityEngine;

namespace UniSplines.Editor
{
    static class SplinePreferencesProvider
    {
        [SettingsProvider]
        static SettingsProvider Create()
        {
            return new SettingsProvider("Preferences/UniSplines", SettingsScope.User, new[] { "spline", "UniSplines", "point", "handle" })
            {
                guiHandler = Draw
            };
        }

        static void Draw(string search)
        {
            EditorGUILayout.LabelField("New splines", EditorStyles.boldLabel);
            SplinePreferences.Type = (SplineType)EditorGUILayout.EnumPopup("Type", SplinePreferences.Type);
            SplinePreferences.Space = (SplineSpace)EditorGUILayout.EnumPopup("Space", SplinePreferences.Space);
            SplinePreferences.SampleRate = EditorGUILayout.IntField("Sample Rate", SplinePreferences.SampleRate);
            SplinePreferences.SplineColor = EditorGUILayout.ColorField("Color", SplinePreferences.SplineColor);
            SplinePreferences.Is2D = EditorGUILayout.Toggle("2D", SplinePreferences.Is2D);
            SplinePreferences.AlwaysDraw = EditorGUILayout.Toggle("Always Draw", SplinePreferences.AlwaysDraw);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("New points", EditorStyles.boldLabel);
            SplinePreferences.PointSize = EditorGUILayout.FloatField("Size", SplinePreferences.PointSize);
            SplinePreferences.PointColor = EditorGUILayout.ColorField("Color", SplinePreferences.PointColor);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editor", EditorStyles.boldLabel);
            SplinePreferences.HandleSize = EditorGUILayout.Slider("Point Handle Size", SplinePreferences.HandleSize, 0.01f, 0.5f);
            SplinePreferences.HandleColor = EditorGUILayout.ColorField("Point Color", SplinePreferences.HandleColor);
            SplinePreferences.SelectionColor = EditorGUILayout.ColorField("Selection Color", SplinePreferences.SelectionColor);
            SplinePreferences.TangentColor = EditorGUILayout.ColorField("Tangent Color", SplinePreferences.TangentColor);
            SplinePreferences.NormalColor = EditorGUILayout.ColorField("Normal Color", SplinePreferences.NormalColor);
            SplinePreferences.LineThickness = EditorGUILayout.Slider("Line Thickness", SplinePreferences.LineThickness, 0f, 10f);
            SplinePreferences.StartInCreateMode = EditorGUILayout.Toggle("Start In Create Mode", SplinePreferences.StartInCreateMode);
            SplinePreferences.PresetFolder = EditorGUILayout.DelayedTextField("Preset Folder", SplinePreferences.PresetFolder);
            EditorGUILayout.Space();
            if (GUILayout.Button("Reset To Defaults", GUILayout.Width(160f))) SplinePreferences.ResetToDefaults();
        }
    }
}
