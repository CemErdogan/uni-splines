using System.Collections.Generic;
using NUnit.Framework;
using UniSplines.Editor;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class EditorComponentLogicTests
    {
        const string RuleFolder = "Assets/UniSplinesRuleTest";

        readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = _objects.Count - 1; i >= 0; i--)
            {
                if (_objects[i] != null) Object.DestroyImmediate(_objects[i]);
            }
            _objects.Clear();
            AssetDatabase.DeleteAsset(RuleFolder);
        }

        GameObject Create(string name)
        {
            var gameObject = new GameObject(name);
            _objects.Add(gameObject);
            return gameObject;
        }

        SplineContainer UnevenLine()
        {
            var spline = Create("Spline").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[]
            {
                new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)), new ControlPoint(new float3(2f, 0f, 0f)), new ControlPoint(new float3(10f, 0f, 0f))
            });
            return spline;
        }

        [Test]
        public void FollowerStartDistanceRoundTripsOnClippedNonUniformSpline()
        {
            var spline = UnevenLine();
            Assert.That(spline.Length, Is.EqualTo(10f).Within(1e-3f));
            var clip = new ClipRange(0.2, 0.9);
            var origin = spline.EvaluatePosition(clip.From).x;
            var clipLength = spline.GetDistance(clip.To) - spline.GetDistance(clip.From);
            var naiveMismatch = false;
            for (var i = 0; i <= 8; i++)
            {
                var distance = i * 0.85;
                var percent = FollowerStart.PercentAtDistance(spline, clip, distance);
                Assert.That(spline.EvaluatePosition(clip.Unclip(percent)).x - origin, Is.EqualTo((float)distance).Within(2e-3f), "distance " + distance);
                Assert.That(FollowerStart.DistanceAtPercent(spline, clip, percent), Is.EqualTo(distance).Within(2e-3), "distance " + distance);
                if (math.abs(percent - distance / clipLength) > 0.05) naiveMismatch = true;
            }
            Assert.That(naiveMismatch, Is.True);
            Assert.That(FollowerStart.PercentAtDistance(spline, clip, 1000.0), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(FollowerStart.PercentAtDistance(spline, clip, -5.0), Is.EqualTo(0.0).Within(1e-6));
            Assert.That(FollowerStart.PercentAtDistance(null, clip, 1.0), Is.EqualTo(0.0));
        }

        [Test]
        public void FollowerStartHandlesWrappingClipOnClosedSpline()
        {
            var spline = Create("Loop").AddComponent<SplineContainer>();
            spline.Type = SplineType.Linear;
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(4f, 0f, 0f)), new ControlPoint(new float3(4f, 0f, 4f)), new ControlPoint(new float3(0f, 0f, 4f)) });
            spline.Close();
            var clip = new ClipRange(0.75, 0.25);
            for (var i = 0; i <= 7; i++)
            {
                var distance = i * 1.0;
                var percent = FollowerStart.PercentAtDistance(spline, clip, distance);
                Assert.That(FollowerStart.DistanceAtPercent(spline, clip, percent), Is.EqualTo(distance).Within(2e-3), "distance " + distance);
            }
        }

        [Test]
        public void MarkerGroupPopupListsGroupsWithAllEntry()
        {
            var labels = new List<string>();
            Assert.That(MarkerGroupPopup.Build(null, 2, labels), Is.EqualTo(labels.Count - 1));
            Assert.That(labels[0], Is.EqualTo(MarkerGroupPopup.AllLabel));
            var spline = UnevenLine();
            spline.AddMarkerGroup("Doors");
            spline.AddMarkerGroup("Coins");
            Assert.That(MarkerGroupPopup.Build(spline, -1, labels), Is.EqualTo(0));
            Assert.That(labels.Count, Is.EqualTo(3));
            Assert.That(labels[1], Does.Contain("Doors"));
            Assert.That(labels[2], Does.Contain("Coins"));
            Assert.That(MarkerGroupPopup.Build(spline, 1, labels), Is.EqualTo(2));
            Assert.That(MarkerGroupPopup.Build(spline, 5, labels), Is.EqualTo(3));
            Assert.That(labels.Count, Is.EqualTo(4));
            Assert.That(labels[3], Does.Contain("missing"));
            Assert.That(MarkerGroupPopup.ToGroup(0, 2, 5), Is.EqualTo(-1));
            Assert.That(MarkerGroupPopup.ToGroup(1, 2, 5), Is.EqualTo(0));
            Assert.That(MarkerGroupPopup.ToGroup(2, 2, 5), Is.EqualTo(1));
            Assert.That(MarkerGroupPopup.ToGroup(3, 2, 5), Is.EqualTo(5));
        }

        [Test]
        public void ConditionalFieldRules()
        {
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Transform, false, false), Is.False);
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody, false, true), Is.True);
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody, true, false), Is.False);
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody2D, true, false), Is.True);
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody2D, false, true), Is.False);
            var body = Create("Body");
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody, body.transform), Is.True);
            body.AddComponent<Rigidbody>();
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody, body.transform), Is.False);
            Assert.That(InspectorRules.MissingBody(PhysicsMode.Rigidbody, null), Is.False);
            for (var axis = 0; axis < 3; axis++)
            {
                Assert.That(InspectorRules.ShowsAxis(false, axis, false), Is.True);
                Assert.That(InspectorRules.ShowsAxis(false, axis, true), Is.True);
            }
            Assert.That(InspectorRules.ShowsAxis(true, 0, false), Is.True);
            Assert.That(InspectorRules.ShowsAxis(true, 1, false), Is.True);
            Assert.That(InspectorRules.ShowsAxis(true, 2, false), Is.False);
            Assert.That(InspectorRules.ShowsAxis(true, 0, true), Is.False);
            Assert.That(InspectorRules.ShowsAxis(true, 1, true), Is.False);
            Assert.That(InspectorRules.ShowsAxis(true, 2, true), Is.True);
            Assert.That(InspectorRules.CustomDataConflict(false, ParticleSystemCustomDataMode.Vector), Is.False);
            Assert.That(InspectorRules.CustomDataConflict(true, ParticleSystemCustomDataMode.Disabled), Is.False);
            Assert.That(InspectorRules.CustomDataConflict(true, ParticleSystemCustomDataMode.Color), Is.True);
        }

        [Test]
        public void CustomDataCheckReadsTheRealParticleSystem()
        {
            var system = Create("Particles").AddComponent<ParticleSystem>();
            Assert.That(InspectorRules.CustomDataConflict(system, ParticleSystemCustomData.Custom1), Is.False);
            var module = system.customData;
            module.enabled = true;
            module.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
            Assert.That(InspectorRules.CustomDataConflict(system, ParticleSystemCustomData.Custom1), Is.True);
            Assert.That(InspectorRules.CustomDataConflict(system, ParticleSystemCustomData.Custom2), Is.False);
        }

        [Test]
        public void RuleAssetsAreCreatedInFolder()
        {
            Assert.That(RuleAssets.DefaultFolder("Assets/Scenes/Main.unity"), Is.EqualTo("Assets/Scenes"));
            Assert.That(RuleAssets.DefaultFolder(""), Is.EqualTo("Assets"));
            Assert.That(RuleAssets.DefaultFolder(null), Is.EqualTo("Assets"));
            Assert.That(RuleAssets.ProjectRelative("/p/Assets/Rules", "/p/Assets"), Is.EqualTo("Assets/Rules"));
            Assert.That(RuleAssets.ProjectRelative("/p/Assets/", "/p/Assets"), Is.EqualTo("Assets"));
            Assert.That(RuleAssets.ProjectRelative("C:\\p\\Assets\\A\\B", "C:/p/Assets"), Is.EqualTo("Assets/A/B"));
            Assert.That(RuleAssets.ProjectRelative("/p/AssetsOther", "/p/Assets"), Is.Null);
            Assert.That(RuleAssets.ProjectRelative("/elsewhere", "/p/Assets"), Is.Null);
            Assert.That(RuleAssets.Create<SineRule>(RuleFolder, "SineRule"), Is.Null);
            AssetDatabase.CreateFolder("Assets", "UniSplinesRuleTest");
            var sine = RuleAssets.Create<SineRule>(RuleFolder, "SineRule");
            var again = RuleAssets.Create<SineRule>(RuleFolder, "SineRule");
            var spiral = RuleAssets.Create<SpiralRule>(RuleFolder, "SpiralRule");
            Assert.That(sine, Is.Not.Null);
            Assert.That(again, Is.Not.Null);
            Assert.That(spiral, Is.Not.Null);
            var sinePath = AssetDatabase.GetAssetPath(sine);
            var againPath = AssetDatabase.GetAssetPath(again);
            Assert.That(sinePath, Does.StartWith(RuleFolder + "/"));
            Assert.That(againPath, Is.Not.EqualTo(sinePath));
            Assert.That(AssetDatabase.LoadAssetAtPath<SineRule>(sinePath), Is.SameAs(sine));
            Assert.That(AssetDatabase.LoadAssetAtPath<SpiralRule>(AssetDatabase.GetAssetPath(spiral)), Is.SameAs(spiral));
            var objects = Create("Objects").AddComponent<SplineObjects>();
            var serialized = new SerializedObject(objects);
            serialized.FindProperty(SplinePlacementEditor.OffsetRuleField).objectReferenceValue = spiral;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(objects.OffsetRule, Is.SameAs(spiral));
        }

        [Test]
        public void MorphEditChannelShowsOnlyThatChannel()
        {
            var spline = UnevenLine();
            var morph = spline.gameObject.AddComponent<SplineBlend>();
            morph.AddChannel("Base");
            spline.SetPointPosition(1, new float3(1f, 3f, 0f));
            morph.AddChannel("Up");
            spline.SetPointPosition(1, new float3(1f, -3f, 0f));
            morph.AddChannel("Down");
            morph.SetWeight(1, 0.5f);
            morph.SetWeight(2, 0.25f);
            MorphWeights.ShowOnly(morph, 2);
            Assert.That(morph.GetWeight(1), Is.EqualTo(0f));
            Assert.That(morph.GetWeight(2), Is.EqualTo(1f));
            morph.Apply();
            Assert.That(spline.GetPoint(1, SplineSpace.Local).Position.y, Is.EqualTo(-3f).Within(1e-4f));
            MorphWeights.ShowOnly(morph, 1);
            morph.Apply();
            Assert.That(spline.GetPoint(1, SplineSpace.Local).Position.y, Is.EqualTo(3f).Within(1e-4f));
            MorphWeights.ShowOnly(morph, 0);
            morph.Apply();
            Assert.That(spline.GetPoint(1, SplineSpace.Local).Position.y, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(MorphWeights.Mismatch(morph, 1), Is.False);
            spline.SetPoints(new[] { new ControlPoint(new float3(0f, 0f, 0f)), new ControlPoint(new float3(1f, 0f, 0f)) });
            Assert.That(MorphWeights.Mismatch(morph, 1), Is.True);
        }

        [Test]
        public void BenderBulkToggleAppliesToSelection()
        {
            var bender = Create("Bender").AddComponent<SplineBender>();
            for (var i = 0; i < 3; i++) new GameObject("Child " + i).transform.SetParent(bender.transform, false);
            bender.RefreshObjects();
            Assert.That(bender.ObjectCount, Is.EqualTo(4));
            for (var t = 0; t < BendToggles.Count; t++)
            {
                var toggle = (BendToggle)t;
                var property = bender.GetProperty(1);
                Assert.That(BendToggles.Get(BendToggles.With(property, toggle, false), toggle), Is.False, toggle.ToString());
                Assert.That(BendToggles.Get(BendToggles.With(property, toggle, true), toggle), Is.True, toggle.ToString());
            }
            var selection = new ListSelection();
            selection.Click(1, false, false);
            selection.Click(3, false, true);
            Assert.That(BendToggles.Apply(bender, selection.Indices, BendToggle.BendMesh, false), Is.EqualTo(3));
            Assert.That(bender.GetProperty(0).BendMesh, Is.True);
            Assert.That(bender.GetProperty(1).BendMesh, Is.False);
            Assert.That(bender.GetProperty(2).BendMesh, Is.False);
            Assert.That(bender.GetProperty(3).BendMesh, Is.False);
            Assert.That(bender.GetProperty(2).ApplyRotation, Is.True);
            Assert.That(BendToggles.Apply(bender, selection.Indices, BendToggle.BendMesh, false), Is.EqualTo(0));
            Assert.That(BendToggles.Apply(bender, new[] { 2, 99, -1 }, BendToggle.Enabled, false), Is.EqualTo(1));
            Assert.That(bender.GetProperty(2).Enabled, Is.False);
        }

        [Test]
        public void ListSelectionHandlesClickModifiers()
        {
            var selection = new ListSelection();
            selection.Click(2, false, false);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 2 }));
            selection.Click(4, true, false);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 2, 4 }));
            selection.Click(6, false, true);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 4, 5, 6 }));
            selection.Click(0, true, false);
            selection.Click(2, true, true);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 0, 1, 2, 4, 5, 6 }));
            selection.Click(5, true, false);
            Assert.That(selection.Contains(5), Is.False);
            selection.Trim(3);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 0, 1, 2 }));
            selection.Clear();
            Assert.That(selection.Count, Is.EqualTo(0));
            selection.Click(3, false, true);
            Assert.That(selection.Indices, Is.EqualTo(new[] { 3 }));
        }
    }
}
