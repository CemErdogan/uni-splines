using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace UniSplines.Tests
{
    public class MeshTubeRevolveTests : MeshFixture
    {
        [Test]
        public void TubeRevolveOfZeroClearsTheMesh()
        {
            var tube = CreateGenerator<SplineTube>(CreateSpline(MeshTestUtility.Wave(5)));
            var collider = tube.gameObject.AddComponent<MeshCollider>();
            tube.ColliderUpdateInterval = 0f;
            tube.RebuildImmediate();
            Assert.That(tube.Mesh.vertexCount, Is.GreaterThan(0));
            tube.Revolve = 0f;
            Assert.That(tube.Revolve, Is.EqualTo(0f));
            tube.RebuildImmediate();
            Assert.That(tube.Mesh.vertexCount, Is.EqualTo(0));
            Assert.That(tube.Mesh.subMeshCount == 0 || tube.Mesh.GetIndexCount(0) == 0, Is.True);
            Assert.That(collider.sharedMesh == null || collider.sharedMesh.vertexCount == 0, Is.True);
            tube.Revolve = -5f;
            Assert.That(tube.Revolve, Is.EqualTo(0f));
            tube.Revolve = 180f;
            tube.RebuildImmediate();
            Assert.That(tube.Mesh.vertexCount, Is.GreaterThan(0));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
