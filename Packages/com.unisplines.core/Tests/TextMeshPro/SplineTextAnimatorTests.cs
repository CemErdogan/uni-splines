using System;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class SplineTextAnimatorTests
    {
        const int TweenFrames = 10;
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

        static SplineText Bend(TMP_Text text, SplineContainer spline, bool keepVertexEdits)
        {
            var user = text.gameObject.AddComponent<SplineText>();
            user.KeepVertexEdits = keepVertexEdits;
            user.StartOffset = 0.5f;
            user.Spline = spline;
            return user;
        }

        static readonly Vector3 Offset = new Vector3(0.3f, 0.4f, 0f);

        static void Tween(VertexAnimator animator, SplineContainer spline, bool moving)
        {
            for (var i = 0; i < TweenFrames; i++)
            {
                var rest = i / (float)TweenFrames;
                for (var c = 0; c < animator.CharacterCount; c++) animator.Set(c, 0.5f + 0.5f * rest, moving ? Offset * (1f - rest) : Vector3.zero, moving ? 20f * (1f - rest) : 0f);
                animator.Commit();
                TextFixture.Wave(spline, 2f + 0.1f * i);
                TextFixture.Step(1);
            }
            animator.SetAll(1f);
            TextFixture.Step(1);
        }

        static float Distance(TMP_Text text, TMP_Text twin)
        {
            var largest = 0f;
            for (var c = 0; c < text.textInfo.characterCount; c++)
            {
                if (!text.textInfo.characterInfo[c].isVisible) continue;
                var quad = TextFixture.Quad(text, c);
                var reference = TextFixture.Quad(twin, c);
                for (var v = 0; v < 4; v++) largest = Mathf.Max(largest, Vector3.Distance(quad[v], reference[v]));
            }
            return largest;
        }

        [Test]
        public void AnimatorCachingTheStraightTextSnapsBackToTheBendAfterItsTween([Values] bool keepVertexEdits, [Values] bool moving)
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            Bend(text, spline, keepVertexEdits);
            Bend(twin, spline, false);
            var animator = new VertexAnimator(text, false);
            TextFixture.Step(1);
            Tween(animator, spline, moving);
            TextFixture.Wave(spline, 3f);
            TextFixture.Step(1);
            Assert.That(Distance(text, twin), Is.LessThan(1e-5f));
        }

        [Test]
        public void AnimatorCachingAnOlderBendSnapsBackOrNeedsAMeshUpdate([Values] bool keepVertexEdits)
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            Bend(text, spline, keepVertexEdits);
            Bend(twin, spline, false);
            TextFixture.Step(1);
            var animator = new VertexAnimator(text, false);
            Tween(animator, spline, true);
            TextFixture.Wave(spline, 3f);
            TextFixture.Step(1);
            if (!keepVertexEdits)
            {
                Assert.That(Distance(text, twin), Is.LessThan(1e-5f));
                return;
            }
            Assert.That(Distance(text, twin), Is.GreaterThan(1e-3f));
            text.ForceMeshUpdate();
            TextFixture.Step(1);
            Assert.That(Distance(text, twin), Is.LessThan(1e-5f));
        }

        [Test]
        public void DisablingRestoresPristineTextOrTheKeptEdits([Values] bool keepVertexEdits)
        {
            var text = _fixture.Text("SPLINE");
            var straight = (Vector3[])text.textInfo.meshInfo[0].vertices.Clone();
            var user = Bend(text, _fixture.Spline(), keepVertexEdits);
            TextFixture.Step(1);
            var animator = new VertexAnimator(text, false);
            animator.Set(1, 0f, Vector3.zero, 0f);
            animator.Commit();
            user.enabled = false;
            var restored = text.textInfo.meshInfo[0].vertices;
            ref var hidden = ref text.textInfo.characterInfo[1];
            for (var i = 0; i < text.textInfo.meshInfo[0].vertexCount; i++)
            {
                if (!keepVertexEdits || i < hidden.vertexIndex || i >= hidden.vertexIndex + 4)
                {
                    Assert.That(restored[i], Is.EqualTo(straight[i]), $"vertex {i}");
                    continue;
                }
                var center = (straight[hidden.vertexIndex] + straight[hidden.vertexIndex + 2]) * 0.5f;
                Assert.That(Vector3.Distance(restored[i], center), Is.LessThan(1e-4f), $"vertex {i}");
                Assert.That(restored[i], Is.EqualTo(restored[hidden.vertexIndex]), $"vertex {i}");
            }
        }

        [Test]
        public void TextChangesKeepTheFrozenSamplesWhenAutoRebuildIsOff()
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("AB");
            var user = Bend(text, spline, false);
            user.AutoRebuild = false;
            TextFixture.Step(1);
            var frozen = TextFixture.Quad(text, 0);
            TextFixture.Wave(spline, 4f);
            TextFixture.Step(1);
            text.text = "AC";
            text.ForceMeshUpdate(true);
            TextFixture.Step(1);
            Assert.That(user.GlyphCount, Is.EqualTo(2));
            var quad = TextFixture.Quad(text, 0);
            for (var v = 0; v < 4; v++) Assert.That(quad[v], Is.EqualTo(frozen[v]), $"vertex {v}");
        }

        [Test]
        public void FirstBuildTellsOtherListenersTheTextChanged()
        {
            var text = _fixture.Text("SPLINE");
            var changes = 0;
            Action<Object> listener = changed =>
            {
                if (changed == text) changes++;
            };
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(listener);
            try
            {
                Bend(text, _fixture.Spline(), false);
                TextFixture.Step(1);
            }
            finally
            {
                TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(listener);
            }
            Assert.That(changes, Is.GreaterThan(0));
        }
    
        [Test]
        public void SwitchingTheOptionAtRuntimeRecapturesTheText()
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            var user = Bend(text, spline, true);
            Bend(twin, spline, false);
            TextFixture.Step(1);
            var animator = new VertexAnimator(text, false);
            animator.Set(1, 0f, Vector3.zero, 0f);
            animator.Commit();
            TextFixture.Step(1);
            user.KeepVertexEdits = false;
            TextFixture.Step(1);
            Assert.That(Distance(text, twin), Is.LessThan(1e-5f));
            user.KeepVertexEdits = true;
            TextFixture.Step(1);
            animator.Refresh();
            animator.Set(1, 0f, Vector3.zero, 0f);
            animator.Commit();
            TextFixture.Wave(spline, 3f);
            TextFixture.Step(1);
            var quad = TextFixture.Quad(text, 1);
            for (var v = 1; v < 4; v++) Assert.That(quad[v], Is.EqualTo(quad[0]), $"vertex {v}");
            Assert.That(Vector3.Distance(TextFixture.Quad(text, 2)[0], TextFixture.Quad(twin, 2)[0]), Is.LessThan(1e-5f));
        }
    }
}
