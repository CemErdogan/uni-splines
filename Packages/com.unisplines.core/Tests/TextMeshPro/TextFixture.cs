using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    sealed class TextFixture
    {
        static readonly string[] Families = { "Arial", "Helvetica", "Helvetica Neue", "Liberation Sans", "DejaVu Sans", "Segoe UI" };
        static TMP_FontAsset _font;

        readonly List<Object> _objects = new List<Object>();
        FieldInfo _settingsField;
        TMP_Settings _settings;

        public void SetUp()
        {
            _settingsField = typeof(TMP_Settings).GetField("s_Instance", BindingFlags.NonPublic | BindingFlags.Static);
            if (_settingsField == null || _settingsField.GetValue(null) as Object != null) return;
            _settings = ScriptableObject.CreateInstance<TMP_Settings>();
            var version = typeof(TMP_Settings).GetField("s_CurrentAssetVersion", BindingFlags.NonPublic | BindingFlags.Static);
            var assetVersion = typeof(TMP_Settings).GetField("assetVersion", BindingFlags.NonPublic | BindingFlags.Instance);
            if (version != null && assetVersion != null) assetVersion.SetValue(_settings, version.GetValue(null));
            _settingsField.SetValue(null, _settings);
        }

        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            if (_settings == null) return;
            _settingsField.SetValue(null, null);
            Object.DestroyImmediate(_settings);
            _settings = null;
        }

        static TMP_FontAsset Font()
        {
            if (_font != null) return _font;
            if (TMP_Settings.instance != null && TMP_Settings.defaultFontAsset != null) return _font = TMP_Settings.defaultFontAsset;
            var shader = typeof(ShaderUtilities).GetField("k_ShaderRef_MobileSDF", BindingFlags.NonPublic | BindingFlags.Static);
            if (shader != null && shader.GetValue(null) as Shader == null) shader.SetValue(null, Shader.Find("Unlit/Texture"));
            for (var i = 0; i < Families.Length && _font == null; i++) _font = TMP_FontAsset.CreateFontAsset(Families[i], "Regular", 90);
            if (_font == null) Assert.Ignore("no font available for a TextMeshPro font asset");
            _font.hideFlags = HideFlags.DontSave;
            return _font;
        }

        public TextMeshPro Text(string content)
        {
            var gameObject = new GameObject("Text");
            _objects.Add(gameObject);
            var text = gameObject.AddComponent<TextMeshPro>();
            text.font = Font();
            text.fontSize = 2f;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.text = content;
            text.ForceMeshUpdate(true);
            return text;
        }

        public SplineContainer Spline()
        {
            var spline = new GameObject("Spline").AddComponent<SplineContainer>();
            _objects.Add(spline.gameObject);
            spline.SampleRate = 40;
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 4f, math.sin(i * 0.8f) * 2f, 0f)) { Normal = new float3(0f, 0f, -1f) };
            spline.SetPoints(points);
            spline.RebuildImmediate();
            return spline;
        }

        public static Vector3[] Quad(TMP_Text text, int character)
        {
            ref var info = ref text.textInfo.characterInfo[character];
            var vertices = text.textInfo.meshInfo[info.materialReferenceIndex].vertices;
            return new[] { vertices[info.vertexIndex], vertices[info.vertexIndex + 1], vertices[info.vertexIndex + 2], vertices[info.vertexIndex + 3] };
        }

        public static void Wave(SplineContainer spline, float amplitude)
        {
            var points = new ControlPoint[5];
            for (var i = 0; i < points.Length; i++) points[i] = new ControlPoint(new float3(i * 4f, math.sin(i * 0.8f) * amplitude, 0f)) { Normal = new float3(0f, 0f, -1f) };
            spline.SetPoints(points);
        }

        public static void Step(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                SplineSystem.Step(UpdateMode.Update);
                SplineSystem.Step(UpdateMode.LateUpdate);
            }
        }
    }
}
