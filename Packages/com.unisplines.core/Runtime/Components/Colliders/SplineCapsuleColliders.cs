using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Capsule Colliders")]
    public sealed class SplineCapsuleColliders : SplineColliderChain<CapsuleCollider>
    {
        const int AlongZ = 2;

        [SerializeField] float _radius = 0.5f;

        public float Radius
        {
            get => _radius;
            set
            {
                value = math.max(0f, value);
                if (_radius == value) return;
                _radius = value;
                Rebuild();
            }
        }

        protected override void OnValidate()
        {
            _radius = math.max(0f, _radius);
            base.OnValidate();
        }

        protected override void Shape(CapsuleCollider collider, float length, float size)
        {
            var radius = _radius * size;
            collider.direction = AlongZ;
            collider.radius = radius;
            collider.height = length + 2f * radius;
        }
    }
}
