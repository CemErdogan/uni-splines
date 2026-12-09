using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class TextSplinePlayModeTests
    {
        readonly List<Object> _objects = new List<Object>();
        Type _textType;
        Type _splineTextType;
        FieldInfo _settingsField;
        ScriptableObject _settings;

        [SetUp]
        public void SetUp()
        {
            _textType = Type.GetType("TMPro.TextMeshPro, Unity.TextMeshPro");
            _splineTextType = Type.GetType("UniSplines.SplineText, UniSplines.TextMeshPro");
            if (_textType == null || _splineTextType == null) Assert.Ignore("TextMeshPro or UniSplines.TextMeshPro is not compiled");
            LogAssert.ignoreFailingMessages = true;
            var settingsType = Type.GetType("TMPro.TMP_Settings, Unity.TextMeshPro");
            _settingsField = settingsType.GetField("s_Instance", BindingFlags.NonPublic | BindingFlags.Static);
            if (_settingsField == null || _settingsField.GetValue(null) as Object != null) return;
            _settings = ScriptableObject.CreateInstance(settingsType);
            var version = settingsType.GetField("s_CurrentAssetVersion", BindingFlags.NonPublic | BindingFlags.Static);
            var assetVersion = settingsType.GetField("assetVersion", BindingFlags.NonPublic | BindingFlags.Instance);
            if (version != null && assetVersion != null) assetVersion.SetValue(_settings, version.GetValue(null));
            _settingsField.SetValue(null, _settings);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            LogAssert.ignoreFailingMessages = false;
            if (_settings == null) return;
            _settingsField.SetValue(null, null);
            Object.DestroyImmediate(_settings);
            _settings = null;
        }

        static void Set(object target, string property, object value)
        {
            var info = target.GetType().GetProperty(property, BindingFlags.Public | BindingFlags.Instance);
            if (info != null && info.CanWrite) info.SetValue(target, value);
        }

        static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
            return property != null ? property.GetValue(target) : type.GetField(member, BindingFlags.Public | BindingFlags.Instance).GetValue(target);
        }

        Component CreateText(string content)
        {
            var gameObject = new GameObject("Text");
            _objects.Add(gameObject);
            var text = gameObject.AddComponent(_textType);
            var fontAssetType = Type.GetType("TMPro.TMP_FontAsset, Unity.TextMeshPro");
            var create = fontAssetType.GetMethod("CreateFontAsset", new[] { typeof(string), typeof(string), typeof(int) });
            Object asset = null;
            var families = new[] { "Arial", "Helvetica", "Helvetica Neue", "Liberation Sans", "DejaVu Sans", "Segoe UI" };
            try
            {
                for (var i = 0; i < families.Length && asset == null; i++) asset = (Object)create.Invoke(null, new object[] { families[i], "Regular", 90 });
            }
            catch (TargetInvocationException exception)
            {
                Assert.Ignore($"TextMeshPro cannot create a font asset in this project (TMP Essential Resources missing?): {exception.InnerException?.Message}");
            }
            if (asset == null) Assert.Ignore("no system font available for a TextMeshPro font asset");
            _objects.Add(asset);
            Set(text, "font", asset);
            Set(text, "fontSize", 2f);
            Set(text, "enableWordWrapping", false);
            Set(text, "text", content);
            _textType.GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) }).Invoke(text, new object[] { true, false });
            return text;
        }

        SplineContainer CreateSpline()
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

        float[] Baselines(Component text)
        {
            var info = Get(text, "textInfo");
            var characters = (Array)Get(info, "characterInfo");
            var count = (int)Get(info, "characterCount");
            var baselines = new float[count];
            for (var i = 0; i < count; i++) baselines[i] = (float)Get(characters.GetValue(i), "baseLine");
            return baselines;
        }

        [Test]
        public void SplineTextRunsWithoutGlyphs()
        {
            var gameObject = new GameObject("Empty Text");
            _objects.Add(gameObject);
            gameObject.AddComponent(_textType);
            LogAssert.ignoreFailingMessages = false;
            var user = (SplineConsumer)gameObject.AddComponent(_splineTextType);
            user.Spline = CreateSpline();
            user.RebuildImmediate();
            Assert.That((int)Get(user, "GlyphCount"), Is.EqualTo(0));
            Set(user, "Scale", 2f);
            Set(user, "Alignment", Enum.Parse(typeof(SplineTextAlignment), "Center"));
            user.RebuildImmediate();
            user.enabled = false;
            user.enabled = true;
            user.RebuildImmediate();
            Object.DestroyImmediate(user);
        }

        [Test]
        public void GlyphsSitOnTheSplineAndStraightenWhenDisabled()
        {
            var text = CreateText("AAAAAA");
            var mesh = ((Mesh)Get(text, "mesh"));
            var straight = mesh.vertices;
            var baselines = Baselines(text);
            Assert.That(baselines.Length, Is.EqualTo(6));
            var spline = CreateSpline();
            var user = (SplineConsumer)text.gameObject.AddComponent(_splineTextType);
            Set(user, "StartOffset", 1f);
            user.Spline = spline;
            user.RebuildImmediate();
            Assert.That((int)Get(user, "GlyphCount"), Is.EqualTo(6));
            var bent = mesh.vertices;
            var transform = text.transform;
            var previous = 0.0;
            for (var g = 0; g < 6; g++)
            {
                var bottomLeft = (float3)transform.TransformPoint(bent[g * 4]);
                var bottomRight = (float3)transform.TransformPoint(bent[g * 4 + 3]);
                var topLeft = (float3)transform.TransformPoint(bent[g * 4 + 1]);
                var up = math.normalize(topLeft - bottomLeft);
                var baseline = (bottomLeft + bottomRight) * 0.5f + up * (baselines[g] - straight[g * 4].y);
                var nearest = spline.Project(baseline);
                Assert.That(math.distance(nearest.Position, baseline), Is.LessThan(2e-3f), $"glyph {g}");
                var distance = spline.GetDistance(nearest.Percent);
                var center = (straight[g * 4].x + straight[g * 4 + 3].x) * 0.5;
                if (g == 0) Assert.That(distance, Is.EqualTo(1.0 + center - straight[0].x).Within(5e-3));
                else
                {
                    var advance = center - (straight[g * 4 - 4].x + straight[g * 4 - 1].x) * 0.5;
                    Assert.That(distance - previous, Is.EqualTo(advance).Within(5e-3), $"spacing {g}");
                }
                previous = distance;
            }
            user.enabled = false;
            var restored = mesh.vertices;
            for (var i = 0; i < straight.Length; i++) Assert.That(Vector3.Distance(straight[i], restored[i]), Is.LessThan(1e-5f));
        }

        [Test]
        public void TextChangesAreBentAgain()
        {
            var text = CreateText("AB");
            var spline = CreateSpline();
            var user = (SplineConsumer)text.gameObject.AddComponent(_splineTextType);
            user.Spline = spline;
            user.RebuildImmediate();
            Set(text, "text", "ABCD");
            _textType.GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) }).Invoke(text, new object[] { true, false });
            Assert.That((int)Get(Get(text, "textInfo"), "characterCount"), Is.EqualTo(4));
            Assert.That((int)Get(user, "GlyphCount"), Is.EqualTo(4));
            var bent = ((Mesh)Get(text, "mesh")).vertices;
            var last = (float3)text.transform.TransformPoint(bent[15]);
            Assert.That(math.distance(spline.Project(last).Position, last), Is.LessThan(2f));
            Assert.That(math.abs(bent[0].z) + math.abs(bent[15].y - bent[0].y), Is.GreaterThan(1e-3f));
        }
    }
}
