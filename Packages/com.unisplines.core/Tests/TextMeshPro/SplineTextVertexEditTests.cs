using NUnit.Framework;
using TMPro;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Tests
{
    public unsafe class SplineTextVertexEditTests
    {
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

        static void AssertHidden(TMP_Text text)
        {
            var visible = 0;
            for (var c = 0; c < text.textInfo.characterCount; c++)
            {
                if (!text.textInfo.characterInfo[c].isVisible) continue;
                visible++;
                var quad = TextFixture.Quad(text, c);
                for (var v = 1; v < 4; v++) Assert.That(quad[v], Is.EqualTo(quad[0]), $"character {c} vertex {v}");
            }
            Assert.That(visible, Is.GreaterThan(0));
        }

        SplineText Bend(TMP_Text text)
        {
            var user = text.gameObject.AddComponent<SplineText>();
            user.KeepVertexEdits = true;
            user.StartOffset = 0.5f;
            user.Spline = _fixture.Spline();
            return user;
        }

        [Test]
        public void CharactersHiddenBeforeTheFirstBuildStayHidden()
        {
            var text = _fixture.Text("WIN!");
            var user = Bend(text);
            var animator = new VertexAnimator(text, false);
            animator.SetAll(0f);
            TextFixture.Step(3);
            Assert.That(user.GlyphCount, Is.EqualTo(4));
            AssertHidden(text);
        }

        [Test]
        public void CharactersHiddenAfterTheCaptureStayHiddenWhenTheSettingsChange()
        {
            var text = _fixture.Text("WIN!");
            var user = Bend(text);
            user.RebuildImmediate();
            var animator = new VertexAnimator(text, false);
            animator.SetAll(0f);
            user.StartOffset = 1f;
            TextFixture.Step(3);
            AssertHidden(text);
        }

        [Test]
        public void AnimatorThatForcesAMeshUpdateHidesAndRevealsOverTheBend()
        {
            var text = _fixture.Text("WIN!");
            var straight = TextFixture.Quad(text, 1);
            var user = Bend(text);
            var animator = new VertexAnimator(text, true);
            var bent = TextFixture.Quad(text, 1);
            Assert.That(Vector3.Distance(bent[0], straight[0]), Is.GreaterThan(1e-2f));
            animator.SetAll(0f);
            TextFixture.Step(3);
            AssertHidden(text);
            user.Scale = 1.01f;
            user.Scale = 1f;
            TextFixture.Step(3);
            AssertHidden(text);
            animator.SetAll(1f);
            TextFixture.Step(3);
            var revealed = TextFixture.Quad(text, 1);
            for (var v = 0; v < 4; v++) Assert.That(Vector3.Distance(revealed[v], bent[v]), Is.LessThan(1e-4f));
        }

        [Test]
        public void ReactivatedTitleWithItsSplineHidesAndRevealsOverTheBend()
        {
            var text = _fixture.Text("WIN!");
            var spline = _fixture.Spline();
            spline.transform.SetParent(text.transform, false);
            var user = Bend(text, spline);
            TextFixture.Step(3);
            var bent = TextFixture.Quad(text, 1);
            text.gameObject.SetActive(false);
            TextFixture.Step(1);
            text.gameObject.SetActive(true);
            var animator = new VertexAnimator(text, true);
            Assert.That(Vector3.Distance(TextFixture.Quad(text, 1)[0], bent[0]), Is.LessThan(1e-4f));
            animator.SetAll(0f);
            TextFixture.Step(3);
            AssertHidden(text);
            user.StartOffset = 0.6f;
            user.StartOffset = 0.5f;
            TextFixture.Step(3);
            AssertHidden(text);
            animator.SetAll(1f);
            TextFixture.Step(3);
            var revealed = TextFixture.Quad(text, 1);
            for (var v = 0; v < 4; v++) Assert.That(Vector3.Distance(revealed[v], bent[v]), Is.LessThan(1e-4f));
        }

        const int Hidden = 0;
        const int Moved = 2;
        static readonly Vector3 Offset = new Vector3(0.1f, 0.15f, 0f);
        const float Degrees = 15f;

        SplineText Bend(TMP_Text text, SplineContainer spline)
        {
            var user = text.gameObject.AddComponent<SplineText>();
            user.KeepVertexEdits = true;
            user.StartOffset = 0.5f;
            user.Spline = spline;
            return user;
        }

        static float3[] Relative(TMP_Text edited, TMP_Text twin, int character)
        {
            var quad = TextFixture.Quad(edited, character);
            var reference = TextFixture.Quad(twin, character);
            var forward = math.normalize((float3)(reference[3] - reference[0]));
            var up = math.normalize((float3)(reference[1] - reference[0]));
            var normal = math.cross(forward, up);
            var relative = new float3[4];
            for (var v = 0; v < 4; v++)
            {
                var delta = (float3)(quad[v] - reference[0]);
                relative[v] = new float3(math.dot(delta, forward), math.dot(delta, up), math.dot(delta, normal));
            }
            return relative;
        }

        static void AssertDegenerate(TMP_Text text, int character)
        {
            var quad = TextFixture.Quad(text, character);
            for (var v = 1; v < 4; v++) Assert.That(quad[v], Is.EqualTo(quad[0]), $"vertex {v}");
        }

        static void AssertSame(float3[] actual, float3[] expected, float tolerance, string label)
        {
            for (var v = 0; v < 4; v++) Assert.That(math.distance(actual[v], expected[v]), Is.LessThan(tolerance), $"{label} vertex {v}");
        }

        [Test]
        public void EditsKeepTheirPlaceOnTheCurveOverFiveHundredSplineMoves([Values] bool beforeTheFirstBuild)
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            var user = Bend(text, spline);
            Bend(twin, spline);
            if (!beforeTheFirstBuild) TextFixture.Step(1);
            var animator = new VertexAnimator(text, false);
            animator.Set(Hidden, 0f, Vector3.zero, 0f);
            animator.Set(Moved, 1f, Offset, Degrees);
            animator.Commit();
            TextFixture.Step(1);
            AssertDegenerate(text, Hidden);
            var first = Relative(text, twin, Moved);
            if (beforeTheFirstBuild)
            {
                var straight = Relative(twin, twin, Moved);
                var center = (first[0] + first[2] - straight[0] - straight[2]) * 0.5f;
                Assert.That(math.distance(center, (float3)Offset), Is.LessThan(1e-3f));
                var edge = math.normalize(first[3] - first[0]);
                Assert.That(math.degrees(math.atan2(edge.y, edge.x)), Is.EqualTo(Degrees).Within(0.05f));
            }
            for (var i = 1; i <= 500; i++)
            {
                TextFixture.Wave(spline, 2f + math.sin(i * 0.05f) * 1.5f);
                TextFixture.Step(1);
                AssertDegenerate(text, Hidden);
            }
            Assert.That(user.GlyphCount, Is.EqualTo(6));
            AssertSame(Relative(text, twin, Moved), first, 1e-4f, "after 500 moves");
            AssertSame(Relative(text, twin, 4), Relative(twin, twin, 4), 1e-6f, "unedited glyph");
        }

        [Test]
        public void EditsKeepTheirPlaceWhereTheStraightAndBentGlyphsOverlap([Values(1f, -1f)] float direction)
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            ref var first = ref text.textInfo.characterInfo[0];
            var shift = -new Vector3(first.bottomLeft.x, first.baseLine, 0f);
            text.transform.position = twin.transform.position = shift;
            var user = Bend(text, spline);
            var twinUser = Bend(twin, spline);
            user.StartOffset = twinUser.StartOffset = 0f;
            TextFixture.Step(1);
            var straight = Relative(twin, twin, 0);
            var animator = new VertexAnimator(text, false);
            animator.Set(0, 0.8f, Offset * direction, Degrees * direction);
            animator.Set(Hidden + 1, 0f, Vector3.zero, 0f);
            animator.Commit();
            TextFixture.Step(1);
            var edited = Relative(text, twin, 0);
            for (var i = 1; i <= 50; i++)
            {
                TextFixture.Wave(spline, 2f + math.sin(i * 0.1f) * 1.5f);
                TextFixture.Step(1);
                AssertDegenerate(text, Hidden + 1);
            }
            AssertSame(Relative(text, twin, 0), edited, 1e-4f, "overlapping glyph");
            Assert.That(math.distance(edited[0], straight[0]), Is.GreaterThan(1e-2f));
        }

        [Test]
        public void EditsFollowStartOffsetAndScaleChanges()
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("SPLINE");
            var user = Bend(text, spline);
            var twinUser = Bend(twin, spline);
            user.RebuildImmediate();
            twinUser.RebuildImmediate();
            var animator = new VertexAnimator(text, false);
            animator.Set(Hidden, 0f, Vector3.zero, 0f);
            animator.Set(Moved, 1f, Offset, Degrees);
            animator.Commit();
            TextFixture.Step(1);
            var first = Relative(text, twin, Moved);
            user.StartOffset = twinUser.StartOffset = 2f;
            TextFixture.Step(1);
            AssertDegenerate(text, Hidden);
            AssertSame(Relative(text, twin, Moved), first, 1e-4f, "start offset");
            user.Scale = twinUser.Scale = 1.5f;
            TextFixture.Step(1);
            AssertDegenerate(text, Hidden);
            var scaled = Relative(text, twin, Moved);
            for (var v = 0; v < 4; v++) scaled[v] /= 1.5f;
            AssertSame(scaled, first, 1e-4f, "scale");
        }

        [Test]
        public void TextChangesDropEditsAndRecapture()
        {
            var spline = _fixture.Spline();
            var text = _fixture.Text("SPLINE");
            var twin = _fixture.Text("CURVES!");
            var user = Bend(text, spline);
            Bend(twin, spline);
            TextFixture.Step(1);
            var animator = new VertexAnimator(text, false);
            animator.SetAll(0f);
            TextFixture.Step(1);
            text.text = "CURVES!";
            text.ForceMeshUpdate(true);
            TextFixture.Step(1);
            Assert.That(user.GlyphCount, Is.EqualTo(7));
            for (var c = 0; c < 7; c++) AssertSame(Relative(text, twin, c), Relative(twin, twin, c), 1e-6f, $"character {c}");
        }

        [Test]
        public void DisablingRestoresTheCapturedStraightText()
        {
            var text = _fixture.Text("SPLINE");
            var straight = (Vector3[])text.textInfo.meshInfo[0].vertices.Clone();
            var user = Bend(text);
            TextFixture.Step(1);
            user.StartOffset = 1f;
            TextFixture.Step(1);
            user.enabled = false;
            var restored = text.textInfo.meshInfo[0].vertices;
            for (var i = 0; i < text.textInfo.meshInfo[0].vertexCount; i++) Assert.That(restored[i], Is.EqualTo(straight[i]));
        }

        [Test]
        public void UneditedOutputEqualsTheLayoutKernelBitForBit([Values] bool keepVertexEdits)
        {
            var text = _fixture.Text("Bit, identical!");
            text.transform.SetPositionAndRotation(new Vector3(0.3f, -1f, 0.5f), Quaternion.Euler(5f, 15f, 0f));
            text.transform.localScale = Vector3.one * 1.25f;
            var info = text.textInfo;
            var straight = new NativeArray<float3>(info.meshInfo[0].vertexCount, Allocator.Temp);
            for (var i = 0; i < straight.Length; i++) straight[i] = info.meshInfo[0].vertices[i];
            var glyphs = new NativeList<int>(Allocator.Temp);
            var centers = new NativeList<float>(Allocator.Temp);
            float left = float.MaxValue, right = float.MinValue, baseline = 0f;
            for (var c = 0; c < info.characterCount; c++)
            {
                ref var character = ref info.characterInfo[c];
                if (!character.isVisible) continue;
                if (glyphs.Length == 0) baseline = character.baseLine;
                glyphs.Add(character.vertexIndex);
                centers.Add((straight[character.vertexIndex].x + straight[character.vertexIndex + 3].x) * 0.5f);
                left = math.min(left, character.bottomLeft.x);
                right = math.max(right, character.bottomRight.x);
            }
            var user = Bend(text);
            user.KeepVertexEdits = keepVertexEdits;
            user.Scale = 0.8f;
            user.VerticalOffset = 0.2f;
            user.Alignment = SplineTextAlignment.Center;
            for (var step = 0; step < 3; step++)
            {
                TextFixture.Wave(user.Spline, 1f + step);
                TextFixture.Step(1);
                var samples = new NativeArray<CurveSample>(user.SampleCount, Allocator.Temp);
                for (var i = 0; i < samples.Length; i++)
                {
                    user.GetSample(i, out var sample);
                    samples[i] = sample;
                }
                var keys = new NativeArray<float>(samples.Length, Allocator.Temp);
                var total = BendKernel.BuildKeys((CurveSample*)samples.GetUnsafePtr(), samples.Length, 1, (float*)keys.GetUnsafePtr());
                var scale = user.Scale * text.transform.lossyScale.x;
                var placement = new TextPlacement { WorldToLocal = text.transform.worldToLocalMatrix, Scale = scale, Baseline = baseline, VerticalOffset = user.VerticalOffset };
                TextLayout.Anchor(user.Alignment, left, right, total, user.StartOffset, ref placement);
                var expected = new NativeArray<float3>(straight, Allocator.Temp);
                var frames = new NativeArray<float3x4>(glyphs.Length, Allocator.Temp);
                TextLayout.Place((CurveSample*)samples.GetUnsafePtr(), (float*)keys.GetUnsafePtr(), samples.Length, placement, glyphs.GetUnsafePtr(), centers.GetUnsafePtr(), glyphs.Length, (float3*)straight.GetUnsafePtr(), (float3*)expected.GetUnsafePtr(), (float3x4*)frames.GetUnsafePtr());
                var live = info.meshInfo[0].vertices;
                for (var i = 0; i < expected.Length; i++) Assert.That(math.asuint((float3)live[i]), Is.EqualTo(math.asuint(expected[i])), $"step {step} vertex {i}");
            }
        }

        [Test]
        public void RebuildsDoNotAllocateWithOrWithoutEdits([Values] bool keepVertexEdits)
        {
            var text = _fixture.Text("No garbage here");
            var user = Bend(text);
            user.KeepVertexEdits = keepVertexEdits;
            user.RebuildImmediate();
            var vertices = text.textInfo.meshInfo[0].vertices;
            var nudge = new Vector3(0f, 1e-3f, 0f);
            TestDelegate unedited = () => user.RebuildImmediate();
            TestDelegate edited = () =>
            {
                vertices[4] += nudge;
                user.RebuildImmediate();
            };
            unedited();
            edited();
            NoAllocation.Assert(unedited);
            NoAllocation.Assert(edited);
        }
    }
}
