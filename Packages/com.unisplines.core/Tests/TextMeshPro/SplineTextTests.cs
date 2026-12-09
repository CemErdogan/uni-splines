using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineTextTests
    {
        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
        }

        TextMeshPro CreateText(string content)
        {
            if (TMP_Settings.instance == null || TMP_Settings.defaultFontAsset == null) Assert.Ignore("TMP Essential Resources are not imported");
            var gameObject = new GameObject("Text");
            _objects.Add(gameObject);
            var text = gameObject.AddComponent<TextMeshPro>();
            text.fontSize = 2f;
            text.text = content;
            text.ForceMeshUpdate(true);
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

        double[] BaselineDistances(TextMeshPro text, SplineContainer spline, Vector3[] straight, Vector3[] bent)
        {
            var info = text.textInfo;
            var distances = new double[info.characterCount];
            for (var g = 0; g < info.characterCount; g++)
            {
                var bottomLeft = (float3)text.transform.TransformPoint(bent[g * 4]);
                var bottomRight = (float3)text.transform.TransformPoint(bent[g * 4 + 3]);
                var topLeft = (float3)text.transform.TransformPoint(bent[g * 4 + 1]);
                var up = math.normalize(topLeft - bottomLeft);
                var baseline = (bottomLeft + bottomRight) * 0.5f + up * (info.characterInfo[g].baseLine - straight[g * 4].y);
                var nearest = spline.Project(baseline);
                Assert.That(math.distance(nearest.Position, baseline), Is.LessThan(2e-3f), $"glyph {g}");
                distances[g] = spline.GetDistance(nearest.Percent);
            }
            return distances;
        }

        [Test]
        public void GlyphsSitOnTheSplineSpacedByAdvanceTimesScale([Values(1f, 0.5f)] float scale)
        {
            var text = CreateText("AAAAAA");
            var straight = text.mesh.vertices;
            var spline = CreateSpline();
            var user = text.gameObject.AddComponent<SplineText>();
            user.Scale = scale;
            user.StartOffset = 1f;
            user.Spline = spline;
            user.RebuildImmediate();
            Assert.That(user.GlyphCount, Is.EqualTo(6));
            var distances = BaselineDistances(text, spline, straight, text.mesh.vertices);
            var first = (straight[0].x + straight[3].x) * 0.5 - straight[0].x;
            Assert.That(distances[0], Is.EqualTo(1.0 + first * scale).Within(5e-3));
            for (var g = 1; g < distances.Length; g++)
            {
                var advance = (straight[g * 4].x + straight[g * 4 + 3].x - straight[g * 4 - 4].x - straight[g * 4 - 1].x) * 0.5;
                Assert.That(distances[g] - distances[g - 1], Is.EqualTo(advance * scale).Within(5e-3));
            }
        }

        [Test]
        public void CenterAlignmentCentresTheTextOnTheClipRange()
        {
            var text = CreateText("AAAAAA");
            var straight = text.mesh.vertices;
            var spline = CreateSpline();
            var user = text.gameObject.AddComponent<SplineText>();
            user.Alignment = SplineTextAlignment.Center;
            user.Spline = spline;
            user.RebuildImmediate();
            var distances = BaselineDistances(text, spline, straight, text.mesh.vertices);
            Assert.That((distances[0] + distances[5]) * 0.5, Is.EqualTo(spline.Length * 0.5).Within(0.1));
        }

        [Test]
        public void DisablingRestoresStraightTextAndTextChangesAreBentAgain()
        {
            var text = CreateText("AB");
            var spline = CreateSpline();
            var user = text.gameObject.AddComponent<SplineText>();
            user.Spline = spline;
            user.RebuildImmediate();
            text.text = "ABCD";
            text.ForceMeshUpdate(true);
            Assert.That(user.GlyphCount, Is.EqualTo(4));
            user.enabled = false;
            var restored = text.mesh.vertices;
            text.ForceMeshUpdate(true);
            var straight = text.mesh.vertices;
            for (var i = 0; i < straight.Length; i++) Assert.That(Vector3.Distance(straight[i], restored[i]), Is.LessThan(1e-5f));
        }

        [Test]
        public void RemovingTheSplineStraightensTheText()
        {
            var text = CreateText("ABCD");
            var straight = text.mesh.vertices;
            var user = text.gameObject.AddComponent<SplineText>();
            user.Spline = CreateSpline();
            user.RebuildImmediate();
            Assert.That(Vector3.Distance(straight[0], text.mesh.vertices[0]), Is.GreaterThan(1e-3f));
            user.Spline = null;
            user.RebuildImmediate();
            var restored = text.mesh.vertices;
            for (var i = 0; i < straight.Length; i++) Assert.That(Vector3.Distance(straight[i], restored[i]), Is.LessThan(1e-5f));
        }
    }
}
