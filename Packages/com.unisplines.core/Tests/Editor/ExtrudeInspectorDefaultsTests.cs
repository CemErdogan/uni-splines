using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UniSplines.Tests
{
    public class ExtrudeInspectorDefaultsTests
    {
        GameObject _gameObject;

        [TearDown]
        public void TearDown()
        {
            if (_gameObject != null) Object.DestroyImmediate(_gameObject);
        }

        [Test]
        public void ChannelAndMeshAddedInInspectorGetDefaults()
        {
            _gameObject = new GameObject("Extrude");
            var extrude = _gameObject.AddComponent<SplineExtrude>();
            var serialized = new SerializedObject(extrude);
            var channels = serialized.FindProperty("_channels");
            channels.arraySize = 1;
            channels.GetArrayElementAtIndex(0).FindPropertyRelative("_meshes").arraySize = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var channel = extrude.GetChannel(0);
            Assert.That(channel.ClipTo, Is.EqualTo(1.0));
            Assert.That(channel.Count, Is.EqualTo(1));
            Assert.That(channel.MaterialId, Is.EqualTo(-1));
            Assert.That(math.all(channel.MinScale == new float3(1f)), Is.True);
            Assert.That(math.all(channel.MaxScale == new float3(1f)), Is.True);
            Assert.That(math.all(channel.CustomNormal == new float3(0f, 1f, 0f)), Is.True);

            var mesh = channel.GetMesh(0);
            Assert.That(math.all(mesh.Scale == new float3(1f)), Is.True);
            Assert.That(mesh.VertexGroupingMargin, Is.EqualTo(0.001f));
        }

        [Test]
        public void ChannelSetInCodeKeepsItsValuesAfterValidate()
        {
            _gameObject = new GameObject("Extrude");
            var extrude = _gameObject.AddComponent<SplineExtrude>();
            var channel = extrude.AddChannel();
            channel.SetClipRange(0.2, 0.6);
            channel.AddMesh(null).Scale = new float3(2f);

            var serialized = new SerializedObject(extrude);
            serialized.FindProperty("_channels").GetArrayElementAtIndex(0).FindPropertyRelative("_spacing").floatValue = 0.5f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            channel = extrude.GetChannel(0);
            Assert.That(channel.ClipTo, Is.EqualTo(0.6).Within(1e-9));
            Assert.That(channel.Spacing, Is.EqualTo(0.5f));
            Assert.That(math.all(channel.GetMesh(0).Scale == new float3(2f)), Is.True);
        }
    }
}
