using UnityEngine;

namespace UniSplines
{
    struct BendMeshLink
    {
        public Transform Transform;
        public Mesh Source;
        public Mesh Instance;
        public MeshCollider Collider;
        public bool HasNormals;
        public bool HasTangents;
    }
}
