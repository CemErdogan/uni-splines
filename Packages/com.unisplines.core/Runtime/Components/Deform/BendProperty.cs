using UnityEngine;

namespace UniSplines
{
    public struct BendProperty
    {
        public Transform Target;
        public bool Enabled;
        public bool ApplyRotation;
        public bool ApplyScale;
        public bool BendMesh;
        public bool BendCollider;
        public bool BendSpline;
    }
}
