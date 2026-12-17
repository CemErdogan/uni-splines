using System;
using System.Diagnostics;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace UniSplines.Tests
{
    public class SplineTextBenchmarks
    {
        const int Rebuilds = 100;
        readonly TextFixture _fixture = new TextFixture();

        [SetUp]
        public void SetUp()
        {
            _fixture.SetUp();
        }

        [TearDown]
        public void TearDown()
        {
            _fixture.TearDown();
        }

        static double Median(Action action)
        {
            var times = new double[15];
            action();
            action();
            for (var i = 0; i < times.Length; i++)
            {
                var start = Stopwatch.GetTimestamp();
                action();
                times[i] = (Stopwatch.GetTimestamp() - start) * 1000000.0 / Stopwatch.Frequency / Rebuilds;
            }
            Array.Sort(times);
            return times[times.Length / 2];
        }

        [Test]
        public void RebuildTime([Values] bool keepVertexEdits)
        {
            var text = _fixture.Text("The quick brown fox jumps over the lazy dog 0123456789 The quick brown fox jumps over the lazy dog");
            var user = text.gameObject.AddComponent<SplineText>();
            user.KeepVertexEdits = keepVertexEdits;
            user.Spline = _fixture.Spline();
            user.RebuildImmediate();
            var glyphs = user.GlyphCount;
            var option = keepVertexEdits ? "keep_edits" : "default";
            UnityEngine.Debug.Log($"[perf] spline_text_rebuild_{option}_unedited_{glyphs}_glyphs {Median(() => Rebuild(user, null)):F2} us");
            UnityEngine.Debug.Log($"[perf] spline_text_rebuild_{option}_one_glyph_edited_{glyphs}_glyphs {Median(() => Rebuild(user, text)):F2} us");
            Assert.That(glyphs, Is.GreaterThan(0));
        }

        static void Rebuild(SplineText user, TMP_Text edited)
        {
            for (var i = 0; i < Rebuilds; i++)
            {
                if (edited != null)
                {
                    edited.textInfo.meshInfo[0].vertices[4] += new Vector3(0f, 1e-3f, 0f);
                    edited.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
                }
                user.RebuildImmediate();
            }
        }
    }
}
