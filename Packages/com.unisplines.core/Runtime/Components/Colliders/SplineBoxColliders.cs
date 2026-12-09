using Unity.Mathematics;
using UnityEngine;

namespace UniSplines
{
    [AddComponentMenu("UniSplines/Spline Box Colliders")]
    public sealed class SplineBoxColliders : SplineColliderChain<BoxCollider>
    {
        [SerializeField] float _width = 1f;
        [SerializeField] float _height = 1f;

        public float Width
        {
            get => _width;
            set
            {
                value = math.max(0f, value);
                if (_width == value) return;
                _width = value;
                Rebuild();
            }
        }

        public float Height
        {
            get => _height;
            set
            {
                value = math.max(0f, value);
                if (_height == value) return;
                _height = value;
                Rebuild();
            }
        }

        protected override void OnValidate()
        {
            _width = math.max(0f, _width);
            _height = math.max(0f, _height);
            base.OnValidate();
        }

        protected override void Shape(BoxCollider collider, float length, float size)
        {
            collider.size = new Vector3(_width * size, _height * size, length);
        }
    }
}
